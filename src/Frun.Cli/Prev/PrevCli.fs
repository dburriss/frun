namespace Frun.Cli

open Flap
open Frun.Domain

/// Slice: `frun prev`.
module PrevCli =

    let name = "prev"

    let command =
        Command.create name
        |> Command.about "Go back one step and show it again"
        |> Command.arg CommonArgs.file
        |> Command.arg CommonArgs.allowExecute

    let map (m: Matches) : Result<Prev.Command, string> =
        Ok { Overrides = CommonArgs.overrides m }

    let (|PrevCmd|_|) (m: Matches) : Result<Prev.Command, string> option =
        Matches.trySubcommand name m |> Option.map map

    let run (deps: Deps) (mapped: Result<Prev.Command, string>) : int =
        mapped
        |> Output.orFail (fun cmd -> Prev.handle deps.Ports deps.Settings cmd |> Output.report)
