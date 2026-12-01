namespace Frun.Domain

module Reset =

    type Command = Command

    /// Forget saved progress so `next` starts from the first step again. Fine if there is none.
    let handle (ports: Ports) (_: Command) : Result<unit, FrunError> =
        ports.ClearState()
        |> Result.map (fun () -> ports.Write(Notice "progress reset: the next step is the first one"))
