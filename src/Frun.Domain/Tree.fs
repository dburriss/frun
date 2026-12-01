namespace Frun.Domain

/// What a Markdown adapter produces: blocks in document order, headings not yet nested.
type Flat =
    | FHeading of level: int * title: string
    | FPara of string
    | FCode of CodeBlock

module Tree =

    /// Nest flat blocks by heading level. A heading owns everything up to the next heading of the same or a
    /// shallower level, so h1 > h3 nests and h1 > h2 > h3 > h2 closes the h3 first.
    let build (blocks: Flat list) : Node list =
        // Reads nodes belonging to a section of `parentLevel`; stops at a heading that closes it.
        let rec nodes parentLevel (blocks: Flat list) (acc: Node list) =
            match blocks with
            | [] -> List.rev acc, []
            | FHeading(level, _) :: _ when level <= parentLevel -> List.rev acc, blocks
            | FHeading(level, title) :: rest ->
                let children, remaining = nodes level rest []

                let section =
                    Sub
                        { Level = level
                          Title = title
                          Children = children }

                nodes parentLevel remaining (section :: acc)
            | FPara text :: rest -> nodes parentLevel rest (Para text :: acc)
            | FCode code :: rest -> nodes parentLevel rest (Code code :: acc)

        nodes 0 blocks [] |> fst
