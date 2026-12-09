module CliTests

open System
open System.IO
open Xunit
open Flap
open Frun.Domain
open Frun.Cli

let parse argv =
    match Command.tryParse argv Cli.root with
    | Ok m -> m
    | Error e -> failwithf "parse failed: %s" (ParseError.render e)

// ---- Mappers ----------------------------------------------------------------------------------

[<Fact>]
let ``next maps typed args to overrides`` () =
    match parse [ "next"; "--file"; "x.md"; "--allow-execute" ] with
    | NextCli.NextCmd(Ok cmd) ->
        Assert.Equal(Some "x.md", cmd.Overrides.File)
        Assert.Equal(Some true, cmd.Overrides.AllowExecute)
    | _ -> failwith "no match"

[<Fact>]
let ``next without args leaves overrides empty so config applies`` () =
    match parse [ "next" ] with
    | NextCli.NextCmd(Ok cmd) -> Assert.Equal(Overrides.none, cmd.Overrides)
    | _ -> failwith "no match"

[<Fact>]
let ``prev maps and does not match next`` () =
    let m = parse [ "prev"; "-f"; "y.md" ]

    match m with
    | PrevCli.PrevCmd(Ok cmd) -> Assert.Equal(Some "y.md", cmd.Overrides.File)
    | _ -> failwith "no match"

    Assert.True((match m with NextCli.NextCmd _ -> false | _ -> true))

[<Fact>]
let ``reset maps and does not match next`` () =
    let m = parse [ "reset" ]
    Assert.True((match m with ResetCli.ResetCmd(Ok c) -> not c.All | _ -> false))
    Assert.True((match parse [ "reset"; "--all" ] with ResetCli.ResetCmd(Ok c) -> c.All | _ -> false))
    Assert.True((match m with NextCli.NextCmd _ -> false | _ -> true))

[<Fact>]
let ``show and toc map the file override`` () =
    match parse [ "show"; "-f"; "z.md" ] with
    | ShowCli.ShowCmd(Ok cmd) -> Assert.Equal(Some "z.md", cmd.Overrides.File)
    | _ -> failwith "no match"

    match parse [ "toc" ] with
    | TocCli.TocCmd(Ok cmd) -> Assert.Equal(Overrides.none, cmd.Overrides)
    | _ -> failwith "no match"

// ---- Markdown adapter -------------------------------------------------------------------------

let md =
    "---\nactions:\n  json: [print]\n  bash: copy\n---\nIntro\n\n# One\n\nText\n\n```bash\necho hi\n```\n\n## Two\n\n```json\n{}\n```\n"

[<Fact>]
let ``markdown adapter reads frontmatter actions`` () =
    match Markdown.parse md with
    | Ok r ->
        Assert.Equal<Action list>([ Print ], r.Actions.["json"])
        Assert.Equal<Action list>([ Copy ], r.Actions.["bash"])
    | Error e -> failwithf "%A" e

[<Fact>]
let ``markdown adapter builds the heading tree and steps`` () =
    match Markdown.parse md |> Result.map (fun r -> Steps.build r.Root) with
    | Ok steps ->
        Assert.Equal(3, steps.Length)
        Assert.Equal(None, steps.[0].Code)
        Assert.Equal(Some "bash", steps.[1].Code |> Option.bind _.Lang)
        Assert.Equal("echo hi", steps.[1].Code.Value.Body)
        Assert.Contains(Item.Heading(1, "One"), steps.[1].Items)
        Assert.Contains(Item.Heading(2, "Two"), steps.[2].Items)
    | Error e -> failwithf "%A" e

[<Fact>]
let ``markdown adapter rejects unknown actions and bad yaml`` () =
    let isInvalid r =
        match r with
        | Error(InvalidRunbook _) -> true
        | _ -> false

    Assert.True(isInvalid (Markdown.parse "---\nactions:\n  bash: [yeet]\n---\n# A\n"))
    Assert.True(isInvalid (Markdown.parse "---\n- just\n- a list\n---\n# A\n"))

[<Fact>]
let ``markdown without frontmatter has no actions`` () =
    match Markdown.parse "# A\n\n```bash\nx\n```\n" with
    | Ok r -> Assert.Empty r.Actions
    | Error e -> failwithf "%A" e

[<Fact>]
let ``markdown adapter keeps later steps after a nested bullet list`` () =
    let text =
        "# A\n\n## B\n\n- item\n  - nested\n\n```bash\nx\n```\n\n## C\n\n```bash\ny\n```\n"

    match Markdown.parse text |> Result.map (fun r -> Steps.build r.Root) with
    | Ok steps ->
        let bodies = steps |> List.choose (fun s -> s.Code |> Option.map _.Body)
        Assert.Equal<string list>([ "x"; "y" ], bodies)
    | Error e -> failwithf "%A" e

// ---- Settings layering ------------------------------------------------------------------------

let withDirs (f: string -> string -> 'a) : 'a =
    let root = Path.Combine(Path.GetTempPath(), "frun-" + Guid.NewGuid().ToString "N")
    let home = Path.Combine(root, "home")
    let cwd = Path.Combine(root, "cwd")
    Directory.CreateDirectory(Path.Combine(home, ".frun")) |> ignore
    Directory.CreateDirectory(Path.Combine(cwd, ".frun")) |> ignore

    try
        f home cwd
    finally
        Directory.Delete(root, true)

let loadOk env home cwd =
    match FrunSettings.load env home cwd with
    | Ok s -> s
    | Error e -> failwithf "%A" e

[<Fact>]
let ``no config gives the defaults`` () =
    withDirs (fun home cwd -> Assert.Equal(Settings.defaults, loadOk [] home cwd))

[<Fact>]
let ``local config beats global config`` () =
    withDirs (fun home cwd ->
        File.WriteAllText(Path.Combine(home, ".frun", "config.json"), """{"File":"global.md","AllowExecute":true,"DefaultActions":["print"]}""")
        File.WriteAllText(Path.Combine(cwd, ".frun", "config.json"), """{"File":"local.md"}""")
        let s = loadOk [] home cwd
        Assert.Equal("local.md", s.File)
        Assert.True s.AllowExecute
        Assert.Equal<Action list>([ Print ], s.DefaultActions))

[<Fact>]
let ``env beats config files`` () =
    withDirs (fun home cwd ->
        File.WriteAllText(Path.Combine(cwd, ".frun", "config.json"), """{"File":"local.md","AllowExecute":false}""")
        let s = loadOk [ "FRUN__File", "env.md"; "FRUN__AllowExecute", "true" ] home cwd
        Assert.Equal("env.md", s.File)
        Assert.True s.AllowExecute)

[<Fact>]
let ``per language actions and default actions come from config`` () =
    withDirs (fun home cwd ->
        File.WriteAllText(Path.Combine(cwd, ".frun", "config.json"), """{"DefaultActions":["print","copy"],"Actions":{"json":["print"],"sh":["execute"]}}""")
        let s = loadOk [] home cwd
        Assert.Equal<Action list>([ Print; Copy ], s.DefaultActions)
        Assert.Equal<Action list>([ Print ], s.LangActions.["json"])
        Assert.Equal<Action list>([ Execute ], s.LangActions.["sh"]))

[<Fact>]
let ``an unknown action in config is an error`` () =
    withDirs (fun home cwd ->
        File.WriteAllText(Path.Combine(cwd, ".frun", "config.json"), """{"DefaultActions":["yeet"]}""")
        Assert.True(Result.isError (FrunSettings.load [] home cwd)))

[<Fact>]
let ``command line beats env and config`` () =
    withDirs (fun home cwd ->
        let s = loadOk [ "FRUN__File", "env.md" ] home cwd
        let applied = Overrides.apply { File = Some "cli.md"; AllowExecute = None } s
        Assert.Equal("cli.md", applied.File))

// ---- State file -------------------------------------------------------------------------------

[<Fact>]
let ``state is kept per runbook file in .frun`` () =
    let cwd = Path.Combine(Path.GetTempPath(), "frun-state-" + Guid.NewGuid().ToString "N")
    Directory.CreateDirectory cwd |> ignore
    let previous = Directory.GetCurrentDirectory()
    Directory.SetCurrentDirectory cwd

    try
        Assert.Equal(Ok None, StateFile.load "R.md")
        Assert.Equal(Ok(), StateFile.save { File = "R.md"; Step = 4 })
        Assert.Equal(Ok(), StateFile.save { File = "docs/R.md"; Step = 2 })
        Assert.Equal(Ok(Some { File = "R.md"; Step = 4 }), StateFile.load "R.md")
        Assert.Equal(Ok(Some { File = "docs/R.md"; Step = 2 }), StateFile.load "docs/R.md")
        Assert.Equal(Ok(), StateFile.clear "R.md")
        Assert.Equal(Ok None, StateFile.load "R.md")
        Assert.Equal(Ok(Some { File = "docs/R.md"; Step = 2 }), StateFile.load "docs/R.md")
        Assert.Equal(Ok(), StateFile.clear "R.md")
        Assert.Equal(Ok(), StateFile.clearAll ())
        Assert.Equal(Ok None, StateFile.load "docs/R.md")
        Assert.Equal(Ok(), StateFile.clearAll ())
        Assert.Equal(Ok(), StateFile.save { File = "R.md"; Step = 4 })
        File.WriteAllText(StateFile.path "R.md", "not json")
        Assert.True(match StateFile.load "R.md" with Error(CorruptState _) -> true | _ -> false)
    finally
        Directory.SetCurrentDirectory previous
        Directory.Delete(cwd, true)

[<Fact>]
let ``copied preview keeps short single-line text`` () =
    Assert.Equal("echo one", ConsoleWriter.preview 60 "echo one")

[<Fact>]
let ``copied preview truncates long lines and counts hidden lines`` () =
    let body = String('x', 100) + "\nsecond\nthird"
    Assert.Equal(String('x', 59) + "… (+2 more lines)", ConsoleWriter.preview 60 body)

[<Fact>]
let ``copied line has icon and no escape codes without colour`` () =
    Assert.Equal("📋 Copied  echo one", ConsoleWriter.copiedLine false "echo one")

[<Fact>]
let ``running line has icon and no escape codes without colour`` () =
    Assert.Equal("⚡ Running  echo one", ConsoleWriter.runningLine false "echo one")

// ---- Highlighting -----------------------------------------------------------------------------

let private kinds lang line = Highlight.tokenizeLine (Some lang) line

[<Theory>]
[<InlineData("bash", "kubectl get pods -n \"my ns\" | grep $NAME # done")>]
[<InlineData("sh", "FOO=bar make -j4 && echo ${HOME}")>]
[<InlineData("console", "  $ dotnet build --no-restore")>]
[<InlineData("json", "  { \"a\": [1, -2.5e3, true, null], \"b\": \"x\\\"y\" } // c")>]
[<InlineData("unknown", "anything  at all")>]
let ``tokens always concatenate back to the line`` (lang: string, line: string) =
    let joined = kinds lang line |> List.map snd |> String.concat ""
    Assert.Equal(line, joined)

[<Fact>]
let ``bash marks command, flag, string, variable and comment`` () =
    let t = kinds "bash" "git commit -m \"msg\" $X # note"
    Assert.Contains((Command, "git"), t)
    Assert.Contains((Flag, "-m"), t)
    Assert.Contains((Quoted, "\"msg\""), t)
    Assert.Contains((Variable, "$X"), t)
    Assert.Contains((Comment, "# note"), t)

[<Fact>]
let ``bash treats the word after a pipe as a command`` () =
    let t = kinds "sh" "ls | wc -l"
    Assert.Contains((Command, "ls"), t)
    Assert.Contains((Command, "wc"), t)
    Assert.Contains((Operator, "|"), t)

[<Fact>]
let ``bash hash inside a word is not a comment`` () =
    Assert.DoesNotContain(Comment, kinds "bash" "echo a#b" |> List.map fst)

[<Fact>]
let ``console prompt is not part of the command`` () =
    let t = kinds "console" "$ ls -la"
    Assert.Contains((Operator, "$ "), t)
    Assert.Contains((Command, "ls"), t)

[<Fact>]
let ``json separates keys from string values`` () =
    let t = kinds "json" "\"name\": \"frun\", \"n\": 3, \"ok\": true"
    Assert.Contains((Key, "\"name\""), t)
    Assert.Contains((Quoted, "\"frun\""), t)
    Assert.Contains((Number, "3"), t)
    Assert.Contains((Keyword, "true"), t)

[<Fact>]
let ``language is case-insensitive and unknown stays plain`` () =
    Assert.Equal<(TokenKind * string) list>([ Command, "ls" ], kinds "BASH" "ls")
    Assert.Equal<(TokenKind * string) list>([ Plain, "ls" ], kinds "cobol" "ls")
    Assert.Equal<(TokenKind * string) list>([ Plain, "ls" ], Highlight.tokenizeLine None "ls")

[<Fact>]
let ``code text is untouched without colour`` () =
    Assert.Equal("a\nb", ConsoleWriter.codeText false (Some "bash") "a\nb")

[<Fact>]
let ``code text with colour gets a gutter on every line`` () =
    let out = ConsoleWriter.codeText true (Some "bash") "ls\npwd"
    let lines = out.Split('\n')
    Assert.Equal(2, lines.Length)
    Assert.All(lines, fun l -> Assert.Contains("│", l))

[<Fact>]
let ``warning line has an icon and no escape codes without colour`` () =
    Assert.Equal("⚠️  careful", ConsoleWriter.warningLine false "careful")

// ---- Inline code at the start of a paragraph --------------------------------------------------

let private proseOf (text: string) =
    match Markdown.parse text |> Result.map (fun r -> Steps.build r.Root) with
    | Ok steps ->
        steps
        |> List.collect _.Items
        |> List.choose (function
            | Item.Text t -> Some t
            | _ -> None)
    | Error e -> failwithf "%A" e

[<Fact>]
let ``paragraph starting with inline code keeps the code text`` () =
    let text =
        "## Run the plugins\n\n`hello` is a plain script; `registry` has real commands behind it.\n\n```bash\nhedy hello; hedy registry --help\n```\n"

    Assert.Equal<string list>([ "`hello` is a plain script; `registry` has real commands behind it." ], proseOf text)

[<Fact>]
let ``paragraph starting with inline code keeps it with the heading above`` () =
    let text = "# T\n\n## Show the versions\n\n`registry` moved from 0.1.1 to 0.1.2.\n\n```bash\nx\n```\n"
    Assert.Equal<string list>([ "`registry` moved from 0.1.1 to 0.1.2." ], proseOf text)

[<Fact>]
let ``paragraphs made only of inline markup, or starting with other inline markup, are kept`` () =
    let text = "# A\n\n`only`\n\n`lead` and `trail`\n\n**bold** start\n\n*em* start\n\n[l](http://x) link start\n\nplain `mid`\n"

    Assert.Equal<string list>(
        [ "`only`"
          "`lead` and `trail`"
          "**bold** start"
          "*em* start"
          "[l](http://x) link start"
          "plain `mid`" ],
        proseOf text
    )

[<Fact>]
let ``multi-line paragraph keeps every line`` () =
    let text =
        "## Sign in\n\nOne GitHub sign-in against the facade. On a first login with no plugins, hedy lists the default plugins and offers to\ninstall them: answer yes.\n\n```bash\nhedy login\n```\n"

    Assert.Equal<string list>(
        [ "One GitHub sign-in against the facade. On a first login with no plugins, hedy lists the default plugins and offers to\ninstall them: answer yes." ],
        proseOf text
    )

[<Fact>]
let ``multi-line paragraphs keep all lines and stay separate`` () =
    Assert.Equal<string list>(
        [ "A\nB\nC"; "single"; "foo `x` bar\nbaz" ],
        proseOf "# T\n\nA\nB\nC\n\nsingle\n\nfoo `x` bar\nbaz\n"
    )
