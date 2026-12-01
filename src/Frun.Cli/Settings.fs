namespace Frun.Cli

open System.IO
open Foncig
open Frun.Domain

/// File layers and environment to a plain `Settings`. Read once in `main`; slices never see Foncig.
///
/// Lowest first: `~/.frun/config.json`, `.frun/config.json`, `FRUN__*` environment variables.
/// The command line is applied afterwards with `Overrides.apply`, so it wins.
module FrunSettings =

    let private formats = [ JsonSource.format ]

    let private envPrefix = "FRUN_"

    let builder (env: seq<string * string>) (home: string) (cwd: string) : ConfigBuilder =
        ConfigBuilder.empty
        |> ConfigBuilder.add (HostSources.file formats false (Path.Combine(home, ".frun", "config.json")))
        |> ConfigBuilder.add (HostSources.file formats false (Path.Combine(cwd, ".frun", "config.json")))
        |> ConfigBuilder.add (ConfigSource.fromEnv "env" (EnvOptions.withPrefix envPrefix) env)

    let private actionList (key: string) (names: string list) : Result<Action list, ConfigError list> =
        match Actions.parseNames names with
        | Ok a -> Ok a
        | Error e -> Error [ InvalidKey(key, FrunError.describe e, None) ]

    /// Keys: `File`, `AllowExecute`, `DefaultActions` (list), `Actions:<lang>` (list).
    let decode (cfg: Config) : Result<Settings, ConfigError list> =
        let file = Config.get cfg "File" Settings.defaults.File

        let allow =
            Config.tryBool cfg "AllowExecute" |> Result.map (Option.defaultValue Settings.defaults.AllowExecute)

        let defaults =
            match Config.tryGet cfg "DefaultActions:0" with
            | None -> Ok Settings.defaults.DefaultActions
            | Some _ -> Config.list cfg "DefaultActions" |> Result.mapError List.singleton |> Result.bind (actionList "DefaultActions")

        let section = Config.section cfg "Actions"

        let langs =
            Config.children section
            |> List.fold
                (fun acc lang ->
                    acc
                    |> Result.bind (fun map ->
                        Config.list section lang
                        |> Result.mapError List.singleton
                        |> Result.bind (actionList ("Actions:" + lang))
                        |> Result.map (fun a -> Map.add (lang.ToLowerInvariant()) a map)))
                (Ok Map.empty)

        match allow, defaults, langs with
        | Ok allow, Ok defaults, Ok langs ->
            Ok
                { File = file
                  AllowExecute = allow
                  DefaultActions = defaults
                  LangActions = langs }
        | _ ->
            Error(
                [ (match allow with
                   | Error e -> [ e ]
                   | _ -> [])
                  (match defaults with
                   | Error e -> e
                   | _ -> [])
                  (match langs with
                   | Error e -> e
                   | _ -> []) ]
                |> List.concat
            )

    let load (env: seq<string * string>) (home: string) (cwd: string) : Result<Settings, ConfigError list> =
        match ConfigBuilder.build (builder env home cwd) with
        | Error e -> Error e
        | Ok cfg -> decode cfg
