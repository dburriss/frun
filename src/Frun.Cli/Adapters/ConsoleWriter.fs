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

    /// frun's own messages are yellow, a colour the headings do not use, so they are not mistaken for runbook text.
    let noticeStyle: Style = Style.empty |> Style.fg Yellow

    let warningStyle: Style = Style.empty |> Style.fg BrightYellow |> Style.bold

    let mutedStyle: Style = Style.empty |> Style.fg BrightBlack

    /// First line of the copied text, cut to `max` characters; notes how many lines were left out.
    let preview (max: int) (body: string) : string =
        let lines = body.Split('\n') |> Array.map (fun l -> l.TrimEnd('\r'))
        let first = lines[0]
        let cut = if first.Length > max then first.Substring(0, max - 1) + "…" else first
        let more = lines.Length - 1
        if more > 0 then $"{cut} (+{more} more lines)" else cut

    /// "<icon> <label>  <preview>": label in the notice colour, preview muted.
    let private actionLine (colour: bool) (label: string) (body: string) : string =
        Style.renderIf colour noticeStyle label + "  " + Style.renderIf colour mutedStyle (preview 60 body)

    let copiedLine (colour: bool) (body: string) : string = actionLine colour "📋 Copied" body

    let warningLine (colour: bool) (text: string) : string =
        Style.renderIf colour warningStyle ("⚠️  " + text)

    let runningLine (colour: bool) (body: string) : string = actionLine colour "⚡ Running" body

    let write (colour: bool) (output: Output) : unit =
        match output with
        | Heading(level, title) ->
            Console.Out.WriteLine()
            Console.Out.WriteLine(Style.renderIf colour (headingStyle level) (headingText level title))
        | Text text -> Console.Out.WriteLine text
        | CodeText(_, body) -> Console.Out.WriteLine body
        | Copied body -> Console.Error.WriteLine(copiedLine colour body)
        | Running body -> Console.Error.WriteLine(runningLine colour body)
        | Warning text -> Console.Error.WriteLine(warningLine colour text)
        | Notice text -> Console.Error.WriteLine(Style.renderIf colour noticeStyle text)

    let create () : Output -> unit = write (Terminal.supportsColour ())
