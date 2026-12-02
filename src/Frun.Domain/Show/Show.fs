namespace Frun.Domain

module Show =

    type Command = { Overrides: Overrides }

    /// Print the whole runbook, headings, prose and code, without acting on any code block or touching progress.
    let handle (ports: Ports) (settings: Settings) (cmd: Command) : Result<unit, FrunError> =
        let settings = Overrides.apply cmd.Overrides settings

        let rec write (nodes: Node list) =
            for node in nodes do
                match node with
                | Para text -> ports.Write(Output.Text text)
                | Code code -> ports.Write(Output.CodeText(code.Lang, code.Body))
                | Sub section ->
                    ports.Write(Output.Heading(section.Level, section.Title))
                    write section.Children

        ports.LoadRunbook settings.File
        |> Result.map (fun runbook -> write runbook.Root)
