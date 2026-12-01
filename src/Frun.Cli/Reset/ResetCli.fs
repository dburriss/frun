namespace Frun.Cli

open Flap
open Frun.Domain

/// Slice: `frun reset`.
module ResetCli =

    let name = "reset"

    let command =
        Command.create name |> Command.about "Forget progress and start over from the first step"

    let map (_: Matches) : Result<Reset.Command, string> = Ok Reset.Command

    let (|ResetCmd|_|) (m: Matches) : Result<Reset.Command, string> option =
        Matches.trySubcommand name m |> Option.map map

    let run (deps: Deps) (mapped: Result<Reset.Command, string>) : int =
        mapped
        |> Output.orFail (fun cmd -> Reset.handle deps.Ports cmd |> Output.report)
