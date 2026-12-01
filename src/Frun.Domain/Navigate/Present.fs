namespace Frun.Domain

module Present =

    let private firstLine (body: string) =
        body.Split('\n') |> Array.tryHead |> Option.defaultValue "" |> fun l -> l.TrimEnd()

    let private apply (ports: Ports) (settings: Settings) (code: CodeBlock) (action: Action) : Result<unit, FrunError> =
        match action with
        | Print ->
            ports.Write(CodeText(code.Lang, code.Body))
            Ok()
        | Copy ->
            match ports.Copy code.Body with
            | Ok() ->
                ports.Write(Notice("copied to clipboard: " + firstLine code.Body))
                Ok()
            | Error m -> Error(ClipboardFailed m)
        | Execute when not settings.AllowExecute ->
            ports.Write(Notice "skipped execute: pass --allow-execute (or set AllowExecute) to run commands")
            Ok()
        | Execute ->
            ports.Write(Notice("$ " + firstLine code.Body))

            match ports.Run code.Body with
            | Ok 0 -> Ok()
            | Ok exitCode -> Error(ExecuteFailed(code.Body, "exit code " + string exitCode))
            | Error m -> Error(ExecuteFailed(code.Body, m))

    /// Show a step's headings and prose, then run the actions for its code block, in order.
    /// Stops at the first failing action.
    let step (ports: Ports) (settings: Settings) (runbook: Runbook) (s: Step) : Result<unit, FrunError> =
        let writeItems items =
            for item in items do
                match item with
                | Heading(level, title) -> ports.Write(Output.Heading(level, title))
                | Text text -> ports.Write(Output.Text text)

        writeItems s.Items

        match s.Code with
        | None -> Ok()
        | Some code ->
            Actions.resolve settings runbook code.Lang
            |> List.fold (fun acc action -> acc |> Result.bind (fun () -> apply ports settings code action)) (Ok())


    /// Load the runbook and the saved state (a different file than last time starts over).
    let load (ports: Ports) (settings: Settings) : Result<Runbook * Step list * int, FrunError> =
        ports.LoadRunbook settings.File
        |> Result.bind (fun runbook ->
            ports.LoadState()
            |> Result.map (fun state ->
                let position =
                    match state with
                    | Some st when st.File = settings.File -> st.Step
                    | _ -> 0

                runbook, Steps.build runbook.Root, position))
