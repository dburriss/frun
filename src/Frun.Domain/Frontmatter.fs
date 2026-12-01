namespace Frun.Domain

/// Splitting the YAML frontmatter from a Markdown document. Pure; the YAML itself is read by an adapter.
module Frontmatter =

    /// `(frontmatter yaml, body)`. Frontmatter is a leading `---` line, YAML, then a closing `---` line.
    /// Without a closing line the whole text is the body.
    let split (text: string) : string option * string =
        let lines = text.Replace("\r\n", "\n").Split('\n')
        let isFence (l: string) = l.TrimEnd() = "---"

        if lines.Length > 0 && isFence lines.[0] then
            match lines |> Array.skip 1 |> Array.tryFindIndex isFence with
            | Some i ->
                let yaml = lines |> Array.skip 1 |> Array.take i |> String.concat "\n"
                let body = lines |> Array.skip (i + 2) |> String.concat "\n"
                Some yaml, body
            | None -> None, text
        else
            None, text

module Actions =

    /// Turn names from YAML or config into actions; an unknown name is bad input.
    let parseNames (names: string list) : Result<Action list, FrunError> =
        let step acc name =
            acc
            |> Result.bind (fun parsed ->
                match Action.tryParse name with
                | Some a -> Ok(parsed @ [ a ])
                | None ->
                    Error(
                        InvalidRunbook(
                            "unknown action '" + name + "' (expected " + String.concat ", " Action.names + ")"
                        )
                    ))

        names |> List.fold step (Ok [])

    /// Per block: config for the language, then the frontmatter, then config defaults.
    let resolve (settings: Settings) (runbook: Runbook) (lang: string option) : Action list =
        let key = lang |> Option.map (fun l -> l.Trim().ToLowerInvariant())
        let find map = key |> Option.bind (fun k -> Map.tryFind k map)

        match find settings.LangActions with
        | Some a -> a
        | None ->
            match find runbook.Actions with
            | Some a -> a
            | None -> settings.DefaultActions
