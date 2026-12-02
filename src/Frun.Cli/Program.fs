module Frun.Cli.Program

open System
open Flap
open Flap.Console
open Foncig
open Frun.Domain
open Frun.Cli.NextCli
open Frun.Cli.PrevCli
open Frun.Cli.ResetCli
open Frun.Cli.ShowCli
open Frun.Cli.TocCli
open Frun.Cli.CompletionsCli

/// One line per command: a slice's partial active pattern matches and maps, its `run` executes.
let private dispatch (deps: Deps) (m: Matches) : int =
    match m with
    | NextCmd cmd -> NextCli.run deps cmd
    | PrevCmd cmd -> PrevCli.run deps cmd
    | ResetCmd cmd -> ResetCli.run deps cmd
    | ShowCmd cmd -> ShowCli.run deps cmd
    | TocCmd cmd -> TocCli.run deps cmd
    | CompletionsCmd cmd -> CompletionsCli.run deps cmd
    | _ -> Output.fail "unknown command"

let private ports () : Ports =
    { LoadRunbook = Markdown.load
      LoadState = StateFile.load
      SaveState = StateFile.save
      ClearState = StateFile.clear
      ClearAllState = StateFile.clearAll
      Copy = Clipboard.copy
      Run = Shell.run
      Write = ConsoleWriter.create () }

[<EntryPoint>]
let main argv =
    let env name = Option.ofObj (Environment.GetEnvironmentVariable name)

    try
        match Complete.respond env (List.ofArray argv) Cli.root with
        | Some candidates ->
            Console.Write candidates
            0
        | None ->
            // tryParseWithTty lets Flap colour help and errors on a terminal (NO_COLOR and pipes turn it off).
            let outTty = Terminal.isOutputTty ()
            let errTty = Terminal.isErrorTty ()

            match Command.tryParseWithTty outTty errTty env (List.ofArray argv) Cli.root with
            | Error e ->
                let text = ParseError.render e
                let exitCode = ParseError.exitCode e
                if exitCode = 0 then Console.WriteLine text else Console.Error.WriteLine text
                exitCode
            | Ok m ->
                let vars =
                    Environment.GetEnvironmentVariables()
                    |> Seq.cast<System.Collections.DictionaryEntry>
                    |> Seq.map (fun e -> string e.Key, string e.Value)

                let home = Environment.GetFolderPath Environment.SpecialFolder.UserProfile

                match FrunSettings.load vars home (IO.Directory.GetCurrentDirectory()) with
                | Error errors ->
                    errors |> List.iter (fun e -> Console.Error.WriteLine("error: " + ConfigError.describe e))
                    2
                | Ok settings ->
                    dispatch { Settings = settings; Ports = ports (); Root = Cli.root } m
    with ex ->
        Console.Error.WriteLine("frun: unexpected error: " + ex.Message)
        1
