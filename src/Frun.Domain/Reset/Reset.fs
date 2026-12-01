namespace Frun.Domain

module Reset =

    /// `All` forgets progress for every runbook file, not just the current one.
    type Command = { Overrides: Overrides; All: bool }

    /// Forget saved progress so `next` starts from the first step again. Fine if there is none.
    let handle (ports: Ports) (settings: Settings) (cmd: Command) : Result<unit, FrunError> =
        let settings = Overrides.apply cmd.Overrides settings

        if cmd.All then
            ports.ClearAllState()
            |> Result.map (fun () -> ports.Write(Notice "progress reset for all runbooks"))
        else
            ports.ClearState settings.File
            |> Result.map (fun () -> ports.Write(Notice $"progress reset: the next step of {settings.File} is the first one"))
