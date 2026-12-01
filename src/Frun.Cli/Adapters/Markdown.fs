namespace Frun.Cli

open System.IO
open Flexi.Yaml
open FuncyDown
open FuncyDown.Element
open Frun.Domain

/// Markdown file to domain `Runbook`. FuncyDown and Flexi.Yaml types stop here.
module Markdown =

    let private actionNames (value: YamlValue) : Result<string list, FrunError> =
        match value with
        | YamlValue.String s -> Ok [ s ]
        | YamlValue.Sequence items ->
            items
            |> Array.toList
            |> List.fold
                (fun acc item ->
                    acc
                    |> Result.bind (fun names ->
                        match item with
                        | YamlValue.String s -> Ok(names @ [ s ])
                        | _ -> Error(InvalidRunbook "frontmatter actions must be a list of names")))
                (Ok [])
        | _ -> Error(InvalidRunbook "frontmatter actions must be a list of names")

    /// `actions:` in the frontmatter: fence language to action names.
    let parseActions (yaml: string) : Result<Map<string, Action list>, FrunError> =
        match YamlValue.TryParse yaml with
        | None -> Error(InvalidRunbook "frontmatter is not valid YAML")
        | Some YamlValue.Null -> Ok Map.empty
        | Some(YamlValue.Mapping props) ->
            let actions =
                props
                |> Array.tryPick (fun (k, v) ->
                    match k with
                    | YamlValue.String "actions" -> Some v
                    | _ -> None)

            match actions with
            | None
            | Some YamlValue.Null -> Ok Map.empty
            | Some(YamlValue.Mapping langs) ->
                langs
                |> Array.toList
                |> List.fold
                    (fun acc (k, v) ->
                        acc
                        |> Result.bind (fun map ->
                            match k with
                            | YamlValue.String lang ->
                                actionNames v
                                |> Result.bind Actions.parseNames
                                |> Result.map (fun a -> Map.add (lang.Trim().ToLowerInvariant()) a map)
                            | _ -> Error(InvalidRunbook "frontmatter action keys must be code fence languages")))
                    (Ok Map.empty)
            | Some _ -> Error(InvalidRunbook "frontmatter 'actions' must map a language to a list of actions")
        | Some _ -> Error(InvalidRunbook "frontmatter must be a YAML mapping")

    let private level (size: HeaderSize) =
        match size with
        | H1 -> 1
        | H2 -> 2
        | H3 -> 3
        | H4 -> 4
        | H5 -> 5
        | H6 -> 6

    let private flatten (elements: Element list) : Flat list =
        elements
        |> List.choose (fun element ->
            match element with
            | Header h -> Some(FHeading(level h.Size, h.Text.Trim()))
            | Paragraph text -> Some(FPara(text.Trim()))
            | BlockCode c ->
                Some(
                    FCode
                        { Lang = c.Language
                          Body = c.Code.TrimEnd('\n', '\r') }
                )
            | _ -> None)

    let parse (text: string) : Result<Runbook, FrunError> =
        let yaml, body = Frontmatter.split text

        let actions =
            match yaml with
            | Some y -> parseActions y
            | None -> Ok Map.empty

        actions
        |> Result.map (fun a ->
            { Actions = a
              Root = (Document.parse body).Elements |> flatten |> Tree.build })

    let load (path: string) : Result<Runbook, FrunError> =
        if File.Exists path then
            parse (File.ReadAllText path)
        else
            Error(RunbookNotFound path)
