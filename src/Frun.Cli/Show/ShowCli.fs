namespace Frun.Cli

open Flap
open Frun.Domain

/// Slice: `frun show`.
module ShowCli =

    let name = "show"

    let command =
        Command.create name
        |> Command.about "Print the whole runbook without acting on it"
        |> Command.arg CommonArgs.file

    let map (m: Matches) : Result<Show.Command, string> =
        Ok { Overrides = CommonArgs.overrides m }

    let (|ShowCmd|_|) (m: Matches) : Result<Show.Command, string> option =
        Matches.trySubcommand name m |> Option.map map

    let run (deps: Deps) (mapped: Result<Show.Command, string>) : int =
        mapped
        |> Output.orFail (fun cmd -> Show.handle deps.Ports deps.Settings cmd |> Output.report)
