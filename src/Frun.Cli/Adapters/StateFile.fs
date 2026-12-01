namespace Frun.Cli

open System.IO
open Flexi.Json
open Flexi.Json.JsonExtensions
open Frun.Domain

/// `.frun/state.json`: `{ "file": "RUNBOOK.md", "step": 3 }`.
module StateFile =

    let dir = ".frun"
    let path = Path.Combine(dir, "state.json")

    let load () : Result<State option, FrunError> =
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

    let clear () : Result<unit, FrunError> =
        try
            if File.Exists path then File.Delete path
            Ok()
        with ex ->
            Error(StateNotSaved ex.Message)

    let save (state: State) : Result<unit, FrunError> =
        try
            Directory.CreateDirectory dir |> ignore

            let json =
                JsonValue.Record [| "file", JsonValue.String state.File; "step", JsonValue.Integer(int64 state.Step) |]

            File.WriteAllText(path, json.ToString true + "\n")
            Ok()
        with ex ->
            Error(StateNotSaved ex.Message)
