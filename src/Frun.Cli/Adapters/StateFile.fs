namespace Frun.Cli

open System.IO
open Flexi.Json
open Flexi.Json.JsonExtensions
open Frun.Domain

/// One file per runbook in `.frun/`, named after the runbook's full path
/// (`/home/me/RUNBOOK.md` -> `home_me_RUNBOOK.md.json`): `{ "file": "RUNBOOK.md", "step": 3 }`.
module StateFile =

    let dir = ".frun"

    let path (file: string) =
        let flat =
            (Path.GetFullPath file).Split([| '/'; '\\'; ':' |], System.StringSplitOptions.RemoveEmptyEntries)
            |> String.concat "_"

        Path.Combine(dir, flat + ".json")

    let load (file: string) : Result<State option, FrunError> =
        let path = path file

        if not (File.Exists path) then
            Ok None
        else
            try
                let json = JsonValue.Parse(File.ReadAllText path)

                Ok(
                    Some
                        { File = json.["file"].AsString()
                          Step = json.["step"].AsInteger() }
                )
            with ex ->
                Error(CorruptState ex.Message)

    let clear (file: string) : Result<unit, FrunError> =
        try
            let path = path file
            if File.Exists path then File.Delete path
            Ok()
        with ex ->
            Error(StateNotSaved ex.Message)

    let clearAll () : Result<unit, FrunError> =
        try
            if Directory.Exists dir then Directory.Delete(dir, true)
            Ok()
        with ex ->
            Error(StateNotSaved ex.Message)

    let save (state: State) : Result<unit, FrunError> =
        try
            Directory.CreateDirectory dir |> ignore

            let json =
                JsonValue.Record [| "file", JsonValue.String state.File; "step", JsonValue.Integer(int64 state.Step) |]

            File.WriteAllText(path state.File, json.ToString true + "\n")
            Ok()
        with ex ->
            Error(StateNotSaved ex.Message)
