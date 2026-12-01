namespace Frun.Domain

/// What a step shows before its code block.
type Item =
    | Heading of level: int * title: string
    | Text of string

/// One stop for `next`: what to show, and the code block to act on (none for a prose-only step).
type Step =
    { Items: Item list
      Code: CodeBlock option }

module Steps =

    let private isText item =
        match item with
        | Text _ -> true
        | Heading _ -> false

    /// Depth-first walk of the tree. A code block and a heading are both stopping points:
    ///
    /// - a code block ends the step it closes (its prose and headings come first);
    /// - a heading ends the step before it when that step has prose but no code block, so the prose is shown
    ///   on its own with nothing to copy, print or execute;
    /// - headings with no prose between them stay together, so h1 followed by h2 is one stop, not two.
    let build (root: Node list) : Step list =
        let rec walk (nodes: Node list) : Choice<Item, CodeBlock> list =
            nodes
            |> List.collect (fun node ->
                match node with
                | Para text -> [ Choice1Of2(Text text) ]
                | Code code -> [ Choice2Of2 code ]
                | Sub section -> Choice1Of2(Heading(section.Level, section.Title)) :: walk section.Children)

        let flushProse steps pending =
            if List.isEmpty pending then
                steps
            else
                { Items = List.rev pending; Code = None } :: steps

        let rec go events steps pending =
            match events with
            | [] -> List.rev (flushProse steps pending)
            | Choice2Of2 code :: rest ->
                go rest ({ Items = List.rev pending; Code = Some code } :: steps) []
            | Choice1Of2(Heading _ as heading) :: rest ->
                if List.exists isText pending then
                    go rest (flushProse steps pending) [ heading ]
                else
                    go rest steps (heading :: pending)
            | Choice1Of2 item :: rest -> go rest steps (item :: pending)

        go (walk root) [] []
