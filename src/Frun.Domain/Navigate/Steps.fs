namespace Frun.Domain

/// What a step shows before its code block.
type Item =
    | Heading of level: int * title: string
    | Text of string

/// Everything since the previous code block, ending with a code block (none for trailing prose).
type Step =
    { Items: Item list
      Code: CodeBlock option }

module Steps =

    /// Depth-first walk, so entering a new h2 under a new h1 emits both headings in the same step.
    let build (root: Node list) : Step list =
        let rec walk (nodes: Node list) : Choice<Item, CodeBlock> list =
            nodes
            |> List.collect (fun node ->
                match node with
                | Para text -> [ Choice1Of2(Text text) ]
                | Code code -> [ Choice2Of2 code ]
                | Sub section -> Choice1Of2(Heading(section.Level, section.Title)) :: walk section.Children)

        let steps, pending =
            walk root
            |> List.fold
                (fun (steps, pending) event ->
                    match event with
                    | Choice1Of2 item -> steps, item :: pending
                    | Choice2Of2 code ->
                        { Items = List.rev pending
                          Code = Some code }
                        :: steps,
                        [])
                ([], [])

        let trailing =
            if List.isEmpty pending then
                []
            else
                [ { Items = List.rev pending
                    Code = None } ]

        List.rev steps @ trailing
