namespace Frun.Cli

open Flap
open Frun.Domain

/// Slice: `frun next`.
module NextCli =

    let name = "next"

    let command =
        Command.create name
        |> Command.about "Show the next step and run its actions"
        |> Command.arg CommonArgs.file
        |> Command.arg CommonArgs.allowExecute

    let map (m: Matches) : Result<Next.Command, string> =
        Ok { Overrides = CommonArgs.overrides m }

    let (|NextCmd|_|) (m: Matches) : Result<Next.Command, string> option =
        Matches.trySubcommand name m |> Option.map map

    let run (deps: Deps) (mapped: Result<Next.Command, string>) : int =
        mapped
        |> Output.orFail (fun cmd -> Next.handle deps.Ports deps.Settings cmd |> Output.report)
