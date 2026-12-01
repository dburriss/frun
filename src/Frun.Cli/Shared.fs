namespace Frun.Cli

open System
open Frun.Domain

/// What every slice's `run` receives. Built once in Program.fs.
type Deps =
    {
        /// File layers and environment, decoded once in `main`. The command line is applied per command.
        Settings: Settings
        Ports: Ports
        /// The root command, needed by the `completions` slice to generate scripts.
        Root: Flap.Command
    }

/// Console output shared by the slices. Exit codes: 0 ok, 1 general, 2 bad input, 3+ domain specific.
module Output =

    let fail (message: string) : int =
        Console.Error.WriteLine("error: " + message)
        2

    /// Run `f` on a successfully mapped command; a mapping failure becomes an error message (exit code 2).
    let orFail (f: 'a -> int) (mapped: Result<'a, string>) : int =
        match mapped with
        | Ok a -> f a
        | Error message -> fail message

    /// Render a use case result: 0 on success, the domain error's exit code otherwise.
    let report (result: Result<unit, FrunError>) : int =
        match result with
        | Ok() -> 0
        | Error e ->
            Console.Error.WriteLine("error: " + FrunError.describe e)
            FrunError.exitCode e

/// The arguments `next` and `prev` share, and how they become command-line overrides.
module CommonArgs =

    open Flap

    let file =
        Arg.create "file"
        |> Arg.short 'f'
        |> Arg.long "file"
        |> Arg.valueName "PATH"
        |> Arg.help "Markdown runbook to walk (default RUNBOOK.md)"
        |> Arg.valueHint FilePath

    let allowExecute =
        Arg.create "allow-execute"
        |> Arg.long "allow-execute"
        |> Arg.flag
        |> Arg.help "Let `execute` actions run commands"

    /// Only what was typed on the command line, so config and env fill the rest.
    let overrides (m: Matches) : Overrides =
        let typed id =
            match Matches.valueSource id m with
            | Some CommandLine -> true
            | _ -> false

        { File = if typed "file" then Matches.tryString "file" m else None
          AllowExecute = if typed "allow-execute" then Some(Matches.flag "allow-execute" m) else None }
