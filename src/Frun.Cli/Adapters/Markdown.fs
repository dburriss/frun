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

    /// FuncyDown does not return every paragraph as one `Paragraph`. A paragraph that spans several lines, or that
    /// starts with inline markup (code span, emphasis, link, image), comes back as a run of top-level `Text` and
    /// inline elements, ending in a `Paragraph` for the last line. Dropping them loses the start of the paragraph,
    /// so such a run is stitched back into one.
    let private isInline (element: Element) =
        match element with
        | InlineCode _
        | Emphasis _
        | StrongEmphasis _
        | StrikeThrough _
        | Link _
        | Image _ -> true
        | _ -> false

    /// A piece of a run: its markdown text, and whether it is plain text (a line of the paragraph).
    let private piece (element: Element) : (bool * string) option =
        match element with
        | Element.Text t -> Some(true, t)
        | e when isInline e -> Some(false, asString e)
        | _ -> None

    /// Join pieces as they are: line breaks and blank lines arrive as `Text` elements of their own.
    let private joinPieces (pieces: (bool * string) list) : string =
        pieces |> List.map snd |> String.concat ""

    let private flatten (elements: Element list) : Flat list =
        // Collect the pieces of one paragraph; a `Paragraph` is its last line and closes the run.
        let rec gather (acc: (bool * string) list) (rest: Element list) =
            match rest with
            | Paragraph p :: tail -> List.rev ((true, p) :: acc), tail
            | e :: tail ->
                match piece e with
                | Some pc -> gather (pc :: acc) tail
                | None -> List.rev acc, rest
            | [] -> List.rev acc, rest

        let rec go (acc: Flat list) (rest: Element list) : Flat list =
            match rest with
            | [] -> List.rev acc
            | Header h :: tail -> go (FHeading(level h.Size, h.Text.Trim()) :: acc) tail
            | BlockCode c :: tail ->
                let code =
                    FCode
                        { Lang = c.Language
                          Body = c.Code.TrimEnd('\n', '\r') }

                go (code :: acc) tail
            | Paragraph _ :: _
            | Element.Text _ :: _ -> para acc rest
            | e :: _ when isInline e -> para acc rest
            | _ :: tail -> go acc tail

        and para acc rest =
            let pieces, tail = gather [] rest

            // A blank line inside a run ends a paragraph.
            let paras =
                (joinPieces pieces).Replace("\r\n", "\n").Split([| "\n\n" |], System.StringSplitOptions.None)
                |> Array.map _.Trim()
                |> Array.filter (fun t -> t <> "")
                |> Array.map FPara
                |> Array.toList

            go (List.rev paras @ acc) tail

        go [] elements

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
