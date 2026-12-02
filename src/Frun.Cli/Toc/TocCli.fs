namespace Frun.Cli

open Flap
open Frun.Domain

/// Slice: `frun toc`.
module TocCli =

    let name = "toc"

    let command =
        Command.create name
        |> Command.about "Print the table of contents (the headings)"
        |> Command.arg CommonArgs.file

    let map (m: Matches) : Result<Toc.Command, string> =
        Ok { Overrides = CommonArgs.overrides m }

    let (|TocCmd|_|) (m: Matches) : Result<Toc.Command, string> option =
        Matches.trySubcommand name m |> Option.map map

    let run (deps: Deps) (mapped: Result<Toc.Command, string>) : int =
        mapped
        |> Output.orFail (fun cmd -> Toc.handle deps.Ports deps.Settings cmd |> Output.report)
