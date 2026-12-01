namespace Frun.Domain

module Present =

    let private apply (ports: Ports) (settings: Settings) (code: CodeBlock) (action: Action) : Result<unit, FrunError> =
        match action with
        | Print ->
            ports.Write(CodeText(code.Lang, code.Body))
            Ok()
        | Copy ->
            match ports.Copy code.Body with
            | Ok() ->
                ports.Write(Copied code.Body)
                Ok()
            | Error m -> Error(ClipboardFailed m)
        | Execute ->
            ports.Write(Running code.Body)

            match ports.Run code.Body with
            | Ok 0 -> Ok()
            | Ok exitCode -> Error(ExecuteFailed(code.Body, "exit code " + string exitCode))
            | Error m -> Error(ExecuteFailed(code.Body, m))

    /// Without permission to execute, `execute` falls back to `copy`, so the command is still on the clipboard.
    /// Actions stay in order and a fallback never copies twice.
    let private effectiveActions (settings: Settings) (actions: Action list) : Action list =
        if settings.AllowExecute then
            actions
        else
            actions |> List.map (fun a -> if a = Execute then Copy else a) |> List.distinct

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
            let wanted = Actions.resolve settings runbook code.Lang

            if List.contains Execute wanted && not settings.AllowExecute then
                ports.Write(Warning "execute is not allowed, copying instead (pass --allow-execute or set AllowExecute to run)")

            wanted
            |> effectiveActions settings
            |> List.fold (fun acc action -> acc |> Result.bind (fun () -> apply ports settings code action)) (Ok())


    /// Load the runbook and the progress saved for that file.
    let load (ports: Ports) (settings: Settings) : Result<Runbook * Step list * int, FrunError> =
        ports.LoadRunbook settings.File
        |> Result.bind (fun runbook ->
            ports.LoadState settings.File
            |> Result.map (fun state ->
                let position =
                    match state with
                    | Some st -> st.Step
                    | None -> 0

                runbook, Steps.build runbook.Root, position))
