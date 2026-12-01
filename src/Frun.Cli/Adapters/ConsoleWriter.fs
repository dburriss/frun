namespace Frun.Cli

open System
open Flap.Console
open Frun.Domain

/// Renders use case output. Headings get quieter as they get deeper: h1 is the loudest.
module ConsoleWriter =

    let headingStyle (level: int) : Style =
        match level with
        | 1 -> Style.empty |> Style.fg BrightMagenta |> Style.bold |> Style.underline
        | 2 -> Style.empty |> Style.fg BrightCyan |> Style.bold
        | 3 -> Style.empty |> Style.fg Green |> Style.bold
        | 4 -> Style.empty |> Style.bold
        | _ -> Style.empty

    /// h1 is upper-cased too, and deeper headings are indented, so hierarchy shows without colour.
    let headingText (level: int) (title: string) : string =
        let indent = String(' ', 2 * (max 1 level - 1))
        indent + (if level = 1 then title.ToUpperInvariant() else title)

    let write (colour: bool) (output: Output) : unit =
        match output with
        | Heading(level, title) ->
            Console.Out.WriteLine()
            Console.Out.WriteLine(Style.renderIf colour (headingStyle level) (headingText level title))
        | Text text -> Console.Out.WriteLine text
        | CodeText(_, body) -> Console.Out.WriteLine body
        | Notice text -> Console.Error.WriteLine text

    let create () : Output -> unit = write (Terminal.supportsColour ())
