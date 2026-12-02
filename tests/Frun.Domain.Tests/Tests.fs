module DomainTests

open Xunit
open Frun.Domain

let code lang body = { Lang = Some lang; Body = body }

// ---- Frontmatter ------------------------------------------------------------------------------

[<Fact>]
let ``split returns the yaml and the body`` () =
    let yaml, body = Frontmatter.split "---\nactions:\n  json: [print]\n---\n# Title\ntext"
    Assert.Equal(Some "actions:\n  json: [print]", yaml)
    Assert.Equal("# Title\ntext", body)

[<Fact>]
let ``split without frontmatter returns the whole text`` () =
    let yaml, body = Frontmatter.split "# Title\n---\nnot frontmatter"
    Assert.Equal(None, yaml)
    Assert.Equal("# Title\n---\nnot frontmatter", body)

[<Fact>]
let ``split without a closing fence treats it all as body`` () =
    let yaml, body = Frontmatter.split "---\nactions: x"
    Assert.Equal(None, yaml)
    Assert.Equal("---\nactions: x", body)

[<Fact>]
let ``split handles windows line endings`` () =
    let yaml, body = Frontmatter.split "---\r\na: 1\r\n---\r\nbody"
    Assert.Equal(Some "a: 1", yaml)
    Assert.Equal("body", body)

// ---- Actions ----------------------------------------------------------------------------------

[<Fact>]
let ``parseNames accepts known actions in any case`` () =
    Assert.Equal(Ok [ Copy; Print; Execute ], Actions.parseNames [ "copy"; " Print "; "EXECUTE" ])

[<Fact>]
let ``parseNames rejects an unknown action`` () =
    match Actions.parseNames [ "copy"; "yeet" ] with
    | Error(InvalidRunbook m) -> Assert.Contains("yeet", m)
    | other -> failwithf "unexpected %A" other

let runbookWith actions = { Actions = Map.ofList actions; Root = [] }

[<Fact>]
let ``resolve prefers config over frontmatter over default`` () =
    let runbook = runbookWith [ "json", [ Print ]; "bash", [ Print ] ]

    let settings =
        { Settings.defaults with
            DefaultActions = [ Execute ]
            LangActions = Map.ofList [ "bash", [ Copy ] ] }

    Assert.Equal<Action list>([ Copy ], Actions.resolve settings runbook (Some "bash"))
    Assert.Equal<Action list>([ Print ], Actions.resolve settings runbook (Some "JSON"))
    Assert.Equal<Action list>([ Execute ], Actions.resolve settings runbook (Some "yaml"))
    Assert.Equal<Action list>([ Execute ], Actions.resolve settings runbook None)

[<Fact>]
let ``resolve defaults to copy`` () =
    Assert.Equal<Action list>([ Copy ], Actions.resolve Settings.defaults (runbookWith []) (Some "bash"))

// ---- Overrides --------------------------------------------------------------------------------

[<Fact>]
let ``command line overrides win and absent ones keep config`` () =
    let s = { Settings.defaults with File = "a.md"; AllowExecute = true }
    let applied = Overrides.apply { File = Some "b.md"; AllowExecute = None } s
    Assert.Equal("b.md", applied.File)
    Assert.True applied.AllowExecute
    Assert.False((Overrides.apply { File = None; AllowExecute = Some false } s).AllowExecute)

// ---- Tree -------------------------------------------------------------------------------------

let h l t = FHeading(l, t)
let p t = FPara t
let c l b = FCode(code l b)

let section level title children =
    Sub { Level = level; Title = title; Children = children }

[<Fact>]
let ``build nests headings by level`` () =
    let tree = Tree.build [ h 1 "A"; p "a"; h 2 "B"; p "b"; h 1 "C" ]

    let expected =
        [ section 1 "A" [ Para "a"; section 2 "B" [ Para "b" ] ]
          section 1 "C" [] ]

    Assert.Equal<Node list>(expected, tree)

[<Fact>]
let ``build keeps content before the first heading at the root`` () =
    let tree = Tree.build [ p "intro"; h 1 "A" ]
    Assert.Equal<Node list>([ Para "intro"; section 1 "A" [] ], tree)

[<Fact>]
let ``build nests across skipped levels`` () =
    let tree = Tree.build [ h 1 "A"; h 3 "C" ]
    Assert.Equal<Node list>([ section 1 "A" [ section 3 "C" [] ] ], tree)

[<Fact>]
let ``a shallower heading closes deeper open sections`` () =
    let tree = Tree.build [ h 1 "A"; h 2 "B"; h 3 "C"; h 2 "D" ]

    let expected = [ section 1 "A" [ section 2 "B" [ section 3 "C" [] ]; section 2 "D" [] ] ]
    Assert.Equal<Node list>(expected, tree)

// ---- Steps ------------------------------------------------------------------------------------

let stepsOf flat = flat |> Tree.build |> Steps.build

[<Fact>]
let ``a step runs from the previous stop to the next code block`` () =
    let steps = stepsOf [ h 1 "A"; p "a"; c "bash" "one"; p "more"; c "bash" "two" ]
    Assert.Equal(2, steps.Length)
    Assert.Equal<Item list>([ Item.Heading(1, "A"); Item.Text "a" ], steps.[0].Items)
    Assert.Equal(Some(code "bash" "one"), steps.[0].Code)
    Assert.Equal<Item list>([ Item.Text "more" ], steps.[1].Items)
    Assert.Equal(Some(code "bash" "two"), steps.[1].Code)

[<Fact>]
let ``prose before the first heading is its own prose-only step`` () =
    let steps = stepsOf [ p "intro"; h 1 "A"; c "bash" "x" ]
    Assert.Equal(2, steps.Length)
    Assert.Equal<Item list>([ Item.Text "intro" ], steps.[0].Items)
    Assert.Equal(None, steps.[0].Code)
    Assert.Equal<Item list>([ Item.Heading(1, "A") ], steps.[1].Items)

[<Fact>]
let ``prose after a code block never joins it, it leads up to the next stop`` () =
    let steps = stepsOf [ c "a" "1"; p "now this"; c "b" "2" ]
    Assert.Equal(2, steps.Length)
    Assert.Empty steps.[0].Items
    Assert.Equal<Item list>([ Item.Text "now this" ], steps.[1].Items)

[<Fact>]
let ``a heading is a stopping point: prose with no block before it is its own step`` () =
    let steps = stepsOf [ h 1 "A"; c "a" "1"; p "afterword"; h 1 "B"; p "intro B"; c "b" "2" ]
    Assert.Equal(3, steps.Length)
    Assert.Equal<Item list>([ Item.Text "afterword" ], steps.[1].Items)
    Assert.Equal(None, steps.[1].Code)
    Assert.Equal<Item list>([ Item.Heading(1, "B"); Item.Text "intro B" ], steps.[2].Items)
    Assert.Equal(Some(code "b" "2"), steps.[2].Code)

[<Fact>]
let ``headings with no prose between them stay in one step`` () =
    let steps = stepsOf [ h 1 "A"; c "sh" "x"; h 1 "B"; h 2 "B1"; p "t"; c "sh" "y" ]
    Assert.Equal(2, steps.Length)
    Assert.Equal<Item list>([ Item.Heading(1, "B"); Item.Heading(2, "B1"); Item.Text "t" ], steps.[1].Items)

[<Fact>]
let ``prose after the last code block is a final step without code`` () =
    let steps = stepsOf [ c "a" "1"; p "bye" ]
    Assert.Equal(2, steps.Length)
    Assert.Equal(None, steps.[1].Code)
    Assert.Equal<Item list>([ Item.Text "bye" ], steps.[1].Items)

[<Fact>]
let ``consecutive code blocks are separate steps`` () =
    let steps = stepsOf [ c "a" "1"; c "b" "2" ]
    Assert.Equal(2, steps.Length)
    Assert.Empty steps.[0].Items

[<Fact>]
let ``no code blocks gives prose steps, empty gives none`` () =
    Assert.Equal(1, (stepsOf [ h 1 "A"; p "x" ]).Length)
    Assert.Equal(2, (stepsOf [ h 1 "A"; p "x"; h 1 "B"; p "y" ]).Length)
    Assert.Empty(stepsOf [])

// ---- Next and Prev with fake ports ------------------------------------------------------------

type Fake(runbook: Runbook, ?state: State) =
    member val State: State option = state with get, set
    member val Copied: string list = [] with get, set
    member val Ran: string list = [] with get, set
    member val ExitCode = 0 with get, set
    member val Written: Output list = [] with get, set

    member this.Ports: Ports =
        { LoadRunbook = fun _ -> Ok runbook
          LoadState = fun file -> Ok(this.State |> Option.filter (fun s -> s.File = file))
          SaveState =
            fun s ->
                this.State <- Some s
                Ok()
          ClearState =
            fun file ->
                this.State <- this.State |> Option.filter (fun s -> s.File <> file)
                Ok()
          ClearAllState =
            fun () ->
                this.State <- None
                Ok()
          Copy =
            fun t ->
                this.Copied <- this.Copied @ [ t ]
                Ok()
          Run =
            fun c ->
                this.Ran <- this.Ran @ [ c ]
                Ok this.ExitCode
          Write = fun o -> this.Written <- this.Written @ [ o ] }

let sample =
    { Actions = Map.ofList [ "json", [ Print ]; "sh", [ Print; Execute ] ]
      Root =
        Tree.build
            [ h 1 "Setup"
              p "do it"
              c "bash" "echo one"
              h 2 "More"
              c "json" "{}"
              c "sh" "echo three" ] }

let next (f: Fake) settings =
    Next.handle f.Ports settings { Overrides = Overrides.none }

let prev (f: Fake) settings =
    Prev.handle f.Ports settings { Overrides = Overrides.none }

let stepOf (f: Fake) = f.State |> Option.map _.Step

[<Fact>]
let ``next copies by default, prints prose and advances`` () =
    let f = Fake sample
    Assert.Equal(Ok(), next f Settings.defaults)
    Assert.Equal<string list>([ "echo one" ], f.Copied)
    Assert.Contains(Output.Heading(1, "Setup"), f.Written)
    Assert.Contains(Output.Copied "echo one", f.Written)
    Assert.Contains(Output.Text "do it", f.Written)
    Assert.Equal(Some 1, stepOf f)

[<Fact>]
let ``next prints for a print action and does not copy`` () =
    let f = Fake(sample, { File = "RUNBOOK.md"; Step = 1 })
    next f Settings.defaults |> ignore
    Assert.Empty f.Copied
    Assert.Contains(CodeText(Some "json", "{}"), f.Written)
    Assert.Contains(Output.Heading(2, "More"), f.Written)

[<Fact>]
let ``execute falls back to copy without allow-execute and still advances`` () =
    let f = Fake(sample, { File = "RUNBOOK.md"; Step = 2 })
    Assert.Equal(Ok(), next f Settings.defaults)
    Assert.Empty f.Ran
    Assert.Equal<string list>([ "echo three" ], f.Copied)
    Assert.Contains(Output.Copied "echo three", f.Written)
    Assert.True(f.Written |> List.exists (function Warning _ -> true | _ -> false))
    Assert.Equal(Some 3, stepOf f)

[<Fact>]
let ``execute runs when allowed, via config or the command line`` () =
    let f = Fake(sample, { File = "RUNBOOK.md"; Step = 2 })
    next f { Settings.defaults with AllowExecute = true } |> ignore
    Assert.Equal<string list>([ "echo three" ], f.Ran)
    Assert.Contains(Output.Running "echo three", f.Written)

    let g = Fake(sample, { File = "RUNBOOK.md"; Step = 2 })

    Next.handle g.Ports Settings.defaults { Overrides = { Overrides.none with AllowExecute = Some true } }
    |> ignore

    Assert.Equal<string list>([ "echo three" ], g.Ran)

[<Fact>]
let ``a failing command is an error and does not advance`` () =
    let f = Fake(sample, { File = "RUNBOOK.md"; Step = 2 })
    f.ExitCode <- 7

    match next f { Settings.defaults with AllowExecute = true } with
    | Error(ExecuteFailed _ as e) -> Assert.Equal(3, FrunError.exitCode e)
    | other -> failwithf "unexpected %A" other

    Assert.Equal(Some 2, stepOf f)

[<Fact>]
let ``next past the end says so and keeps the state`` () =
    let f = Fake(sample, { File = "RUNBOOK.md"; Step = 3 })
    Assert.Equal(Ok(), next f Settings.defaults)
    Assert.Contains(Notice "runbook complete", f.Written)
    Assert.Equal(Some 3, stepOf f)

[<Fact>]
let ``state for a different file starts over`` () =
    let f = Fake(sample, { File = "other.md"; Step = 2 })
    next f Settings.defaults |> ignore
    Assert.Equal(Some 1, stepOf f)
    Assert.Equal<string list>([ "echo one" ], f.Copied)

[<Fact>]
let ``prev shows the step before the last one shown`` () =
    let f = Fake(sample, { File = "RUNBOOK.md"; Step = 2 })
    Assert.Equal(Ok(), prev f Settings.defaults)
    Assert.Equal<string list>([ "echo one" ], f.Copied)
    Assert.Equal(Some 1, stepOf f)

[<Fact>]
let ``prev at the first step does nothing`` () =
    for step in [ 0; 1 ] do
        let f = Fake(sample, { File = "RUNBOOK.md"; Step = step })
        Assert.Equal(Ok(), prev f Settings.defaults)
        Assert.Contains(Notice "already at the first step", f.Written)
        Assert.Empty f.Copied

[<Fact>]
let ``next after prev replays the step that prev backed off from`` () =
    let f = Fake(sample, { File = "RUNBOOK.md"; Step = 2 })
    prev f Settings.defaults |> ignore
    next f Settings.defaults |> ignore
    Assert.Contains(CodeText(Some "json", "{}"), f.Written)
    Assert.Equal(Some 2, stepOf f)

[<Fact>]
let ``exit codes follow the convention`` () =
    Assert.Equal(2, FrunError.exitCode (RunbookNotFound "x"))
    Assert.Equal(4, FrunError.exitCode (ClipboardFailed "x"))
    Assert.Equal(5, FrunError.exitCode (CorruptState "x"))

[<Fact>]
let ``a prose-only step prints and changes nothing else`` () =
    let runbook = { Actions = Map.empty; Root = Tree.build [ c "bash" "echo one"; p "all done" ] }
    let f = Fake(runbook, { File = "RUNBOOK.md"; Step = 1 })
    Assert.Equal(Ok(), next f { Settings.defaults with AllowExecute = true })
    Assert.Equal<Output list>([ Output.Text "all done" ], f.Written)
    Assert.Empty f.Copied
    Assert.Empty f.Ran
    Assert.Equal(Some 2, stepOf f)

[<Fact>]
let ``reset forgets progress so next starts at the first step`` () =
    let f = Fake(sample, { File = "RUNBOOK.md"; Step = 2 })
    Assert.Equal(Ok(), Reset.handle f.Ports Settings.defaults { Overrides = Overrides.none; All = false })
    Assert.Equal(None, f.State)
    next f Settings.defaults |> ignore
    Assert.Equal<string list>([ "echo one" ], f.Copied)
    Assert.Equal(Some 1, stepOf f)

[<Fact>]
let ``reset only forgets the current file unless --all`` () =
    let f = Fake(sample, { File = "other.md"; Step = 2 })
    Assert.Equal(Ok(), Reset.handle f.Ports Settings.defaults { Overrides = Overrides.none; All = false })
    Assert.Equal(Some 2, stepOf f)
    Assert.Equal(Ok(), Reset.handle f.Ports Settings.defaults { Overrides = Overrides.none; All = true })
    Assert.Equal(None, f.State)

[<Fact>]
let ``progress in another file does not affect this one`` () =
    let f = Fake(sample, { File = "other.md"; Step = 2 })
    next f Settings.defaults |> ignore
    Assert.Equal<string list>([ "echo one" ], f.Copied)

// ---- Show and Toc -----------------------------------------------------------------------------

[<Fact>]
let ``show prints everything in order and does not act or move progress`` () =
    let runbook = { Actions = Map.empty; Root = Tree.build [ p "intro"; h 1 "A"; p "a"; c "bash" "echo one"; h 2 "B"; c "json" "{}" ] }
    let f = Fake runbook
    Assert.Equal(Ok(), Show.handle f.Ports Settings.defaults { Overrides = Overrides.none })

    let expected =
        [ Output.Text "intro"
          Output.Heading(1, "A")
          Output.Text "a"
          Output.CodeText(Some "bash", "echo one")
          Output.Heading(2, "B")
          Output.CodeText(Some "json", "{}") ]

    Assert.Equal<Output list>(expected, f.Written)
    Assert.Empty f.Copied
    Assert.Empty f.Ran
    Assert.Equal(None, f.State)

[<Fact>]
let ``toc lists headings indented by depth`` () =
    let root = Tree.build [ h 1 "A"; h 2 "B"; h 3 "C"; h 2 "D"; h 1 "E" ]
    Assert.Equal<string list>([ "A"; "  B"; "    C"; "  D"; "E" ], Toc.lines root)

[<Fact>]
let ``toc indents relative to the shallowest heading`` () =
    Assert.Equal<string list>([ "A"; "  B" ], Toc.lines (Tree.build [ h 2 "A"; h 3 "B" ]))

[<Fact>]
let ``toc prints the lines, or a notice when there are no headings`` () =
    let f = Fake { Actions = Map.empty; Root = Tree.build [ h 1 "A"; h 2 "B" ] }
    Assert.Equal(Ok(), Toc.handle f.Ports Settings.defaults { Overrides = Overrides.none })
    Assert.Equal<Output list>([ Output.Text "A"; Output.Text "  B" ], f.Written)

    let empty = Fake { Actions = Map.empty; Root = Tree.build [ p "just text" ] }
    Assert.Equal(Ok(), Toc.handle empty.Ports Settings.defaults { Overrides = Overrides.none })
    Assert.Equal<Output list>([ Output.Notice "no headings in RUNBOOK.md" ], empty.Written)
