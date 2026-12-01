namespace Frun.Domain

/// What a code block can be told to do. Applied in the order listed.
type Action =
    | Copy
    | Print
    | Execute

module Action =

    let cases = [ "copy", Copy; "print", Print; "execute", Execute ]

    /// Names offered to Flap (validation, completion) and used by the parsers.
    let names = cases |> List.map fst

    let tryParse (text: string) : Action option =
        let key = text.Trim().ToLowerInvariant()
        cases |> List.tryFind (fun (n, _) -> n = key) |> Option.map snd

type CodeBlock = { Lang: string option; Body: string }

/// The runbook is a tree: headings own everything up to the next heading of the same or a shallower level.
type Node =
    | Para of string
    | Code of CodeBlock
    | Sub of Section

and Section =
    { Level: int
      Title: string
      Children: Node list }

type Runbook =
    {
        /// From the frontmatter: fence language (lowercase) to actions.
        Actions: Map<string, Action list>
        /// Content before the first heading, then the top-level sections.
        Root: Node list
    }

/// Persisted per runbook file in `.frun/`. `Step` is how many steps have been shown (the next step to show).
type State = { File: string; Step: int }

/// Fully resolved settings: file layers and environment, then the command line on top.
type Settings =
    { File: string
      AllowExecute: bool
      /// Used when neither config nor frontmatter names actions for a code block's language.
      DefaultActions: Action list
      /// From config; wins over the frontmatter.
      LangActions: Map<string, Action list> }

module Settings =

    let defaults =
        { File = "RUNBOOK.md"
          AllowExecute = false
          DefaultActions = [ Copy ]
          LangActions = Map.empty }

/// Values given on the command line. Only what was actually typed is `Some`, so config and env fill the rest.
type Overrides =
    { File: string option
      AllowExecute: bool option }

module Overrides =

    let none = { File = None; AllowExecute = None }

    /// The command line wins over everything below it.
    let apply (o: Overrides) (s: Settings) : Settings =
        { s with
            File = defaultArg o.File s.File
            AllowExecute = defaultArg o.AllowExecute s.AllowExecute }

type FrunError =
    | RunbookNotFound of path: string
    | InvalidRunbook of message: string
    | CorruptState of message: string
    | StateNotSaved of message: string
    | ClipboardFailed of message: string
    | ExecuteFailed of command: string * message: string

module FrunError =

    /// 1 general, 2 bad input, 3+ domain specific.
    let exitCode (e: FrunError) =
        match e with
        | RunbookNotFound _
        | InvalidRunbook _ -> 2
        | ExecuteFailed _ -> 3
        | ClipboardFailed _ -> 4
        | CorruptState _
        | StateNotSaved _ -> 5

    let describe (e: FrunError) =
        match e with
        | RunbookNotFound p -> "runbook not found: " + p
        | InvalidRunbook m -> "invalid runbook: " + m
        | CorruptState m -> "cannot read .frun state: " + m
        | StateNotSaved m -> "cannot write .frun state: " + m
        | ClipboardFailed m -> "clipboard: " + m
        | ExecuteFailed(c, m) -> "command failed: " + c + " (" + m + ")"

/// What the use cases ask the outside world to show.
type Output =
    /// Heading with its level (1 is the top).
    | Heading of level: int * title: string
    | Text of string
    | CodeText of lang: string option * body: string
    /// Informational; goes to stderr so stdout stays clean for `print`.
    | Notice of string
    /// Text was put on the clipboard; carries the full text, the adapter decides how much to show.
    | Copied of string
    /// A command is about to run; carries the full command, the adapter decides how much to show.
    | Running of string
    /// Something did not go as asked, but the run continues. Goes to stderr.
    | Warning of string

/// Everything the use cases need from the outside. Adapters live in the CLI project.
type Ports =
    { LoadRunbook: string -> Result<Runbook, FrunError>
      /// Saved progress for the given runbook file.
      LoadState: string -> Result<State option, FrunError>
      SaveState: State -> Result<unit, FrunError>
      /// Forget saved progress for the given runbook file, so the next `next` starts from the top.
      ClearState: string -> Result<unit, FrunError>
      /// Forget saved progress for every runbook file.
      ClearAllState: unit -> Result<unit, FrunError>
      /// Copy text to the OS clipboard.
      Copy: string -> Result<unit, string>
      /// Run a shell command to completion; `Ok` carries its exit code.
      Run: string -> Result<int, string>
      Write: Output -> unit }
