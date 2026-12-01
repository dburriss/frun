namespace Frun.Cli

open Flap
open Frun.Domain

/// Slice: `frun reset`.
module ResetCli =

    let name = "reset"

    let all =
        Arg.create "all"
        |> Arg.long "all"
        |> Arg.flag
        |> Arg.help "Forget progress for every runbook, not just --file"

    let command =
        Command.create name
        |> Command.about "Forget progress and start over from the first step"
        |> Command.arg CommonArgs.file
        |> Command.arg all

    let map (m: Matches) : Result<Reset.Command, string> =
        Ok
            { Overrides = CommonArgs.overrides m
              All = Matches.flag "all" m }

    let (|ResetCmd|_|) (m: Matches) : Result<Reset.Command, string> option =
        Matches.trySubcommand name m |> Option.map map

    let run (deps: Deps) (mapped: Result<Reset.Command, string>) : int =
        mapped
        |> Output.orFail (fun cmd -> Reset.handle deps.Ports deps.Settings cmd |> Output.report)
