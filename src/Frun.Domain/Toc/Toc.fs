namespace Frun.Domain

module Toc =

    type Command = { Overrides: Overrides }

    /// One line per heading, indented by depth below the shallowest level so the hierarchy shows.
    let lines (root: Node list) : string list =
        let rec walk (nodes: Node list) =
            nodes
            |> List.collect (fun node ->
                match node with
                | Sub s -> (s.Level, s.Title) :: walk s.Children
                | _ -> [])

        let headings = walk root

        match headings with
        | [] -> []
        | _ ->
            let top = headings |> List.map fst |> List.min
            headings |> List.map (fun (level, title) -> System.String(' ', 2 * (level - top)) + title)

    /// Print the table of contents of the runbook, without touching progress.
    let handle (ports: Ports) (settings: Settings) (cmd: Command) : Result<unit, FrunError> =
        let settings = Overrides.apply cmd.Overrides settings

        ports.LoadRunbook settings.File
        |> Result.map (fun runbook ->
            match lines runbook.Root with
            | [] -> ports.Write(Notice("no headings in " + settings.File))
            | ls -> ls |> List.iter (Output.Text >> ports.Write))
