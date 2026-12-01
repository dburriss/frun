namespace Frun.Domain

module Next =

    type Command = { Overrides: Overrides }

    /// Show the next step and run its actions. Past the end it says so and leaves the state alone.
    /// A failing action leaves the state alone too, so `next` retries the same step.
    let handle (ports: Ports) (settings: Settings) (cmd: Command) : Result<unit, FrunError> =
        let settings = Overrides.apply cmd.Overrides settings

        Present.load ports settings
        |> Result.bind (fun (runbook, steps, position) ->
            match List.tryItem position steps with
            | None ->
                ports.Write(Notice "runbook complete")
                Ok()
            | Some step ->
                Present.step ports settings runbook step
                |> Result.bind (fun () ->
                    ports.SaveState
                        { File = settings.File
                          Step = position + 1 }))
