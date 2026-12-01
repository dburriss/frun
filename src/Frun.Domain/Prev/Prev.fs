namespace Frun.Domain

module Prev =

    type Command = { Overrides: Overrides }

    /// Go back one step: show the step before the one shown last, and move the position to it.
    let handle (ports: Ports) (settings: Settings) (cmd: Command) : Result<unit, FrunError> =
        let settings = Overrides.apply cmd.Overrides settings

        Present.load ports settings
        |> Result.bind (fun (runbook, steps, position) ->
            // `position` steps have been shown; the last one shown is `position - 1`, so go to `position - 2`.
            let target = min (position - 2) (List.length steps - 1)

            match List.tryItem target steps with
            | Some step when target >= 0 ->
                Present.step ports settings runbook step
                |> Result.bind (fun () ->
                    ports.SaveState
                        { File = settings.File
                          Step = target + 1 })
            | _ ->
                ports.Write(Notice "already at the first step")
                Ok())
