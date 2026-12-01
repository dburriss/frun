namespace Frun.Cli

open System

type TokenKind =
    | Plain
    | Comment
    | Quoted
    | Variable
    | Keyword
    | Command
    | Flag
    | Operator
    | Number
    | Key

/// Pure, reflection-free tokenizers for fenced code. A line's tokens always concatenate back to the line,
/// so highlighting never changes the text. Unknown languages come back as a single `Plain` token.
module Highlight =

    let private shellKeywords =
        set [ "if"; "then"; "else"; "elif"; "fi"; "for"; "while"; "until"; "do"; "done"; "case"; "esac"
              "in"; "function"; "select"; "time"; "export"; "local"; "readonly"; "return" ]

    let private isWordChar (c: char) = Char.IsLetterOrDigit c || c = '_'

    /// Names of the languages `tokenize` knows (lower case).
    let supported = [ "bash"; "sh"; "shell"; "zsh"; "console"; "json"; "jsonc" ]

    let private push (acc: ResizeArray<TokenKind * string>) (kind: TokenKind) (text: string) =
        if text.Length > 0 then
            // merge neighbours of the same kind to keep token lists short
            if acc.Count > 0 && fst acc[acc.Count - 1] = kind then
                acc[acc.Count - 1] <- (kind, snd acc[acc.Count - 1] + text)
            else
                acc.Add((kind, text))

    /// Index just past a quoted string starting at `start` (handles backslash escapes in "..." only for sh).
    let private stringEnd (line: string) (start: int) (escapes: bool) : int =
        let quote = line[start]
        let mutable i = start + 1
        let mutable fin = false

        while not fin && i < line.Length do
            if escapes && line[i] = '\\' && quote = '"' then i <- i + 2
            elif line[i] = quote then
                i <- i + 1
                fin <- true
            else i <- i + 1

        min i line.Length

    let private bashLine (line: string) : (TokenKind * string) list =
        let acc = ResizeArray()
        let mutable i = 0
        // true when the next word is in command position (start of line, or after | && || ; ( )
        let mutable atCommand = true

        while i < line.Length do
            let c = line[i]

            if Char.IsWhiteSpace c then
                push acc Plain (string c)
                i <- i + 1
            elif c = '#' && (i = 0 || Char.IsWhiteSpace line[i - 1]) then
                push acc Comment (line.Substring i)
                i <- line.Length
            elif c = '"' || c = '\'' then
                let e = stringEnd line i true
                push acc Quoted (line.Substring(i, e - i))
                i <- e
                atCommand <- false
            elif c = '$' && i + 1 < line.Length && (isWordChar line[i + 1] || line[i + 1] = '{' || line[i + 1] = '(') then
                let mutable e = i + 1

                if line[e] = '{' then
                    while e < line.Length && line[e] <> '}' do e <- e + 1
                    e <- min (e + 1) line.Length
                elif line[e] = '(' then
                    e <- e + 1 // `$(` highlights as a variable opener; the command inside is re-read as normal words
                else
                    while e < line.Length && isWordChar line[e] do e <- e + 1

                push acc Variable (line.Substring(i, e - i))
                i <- e
                if line[e - 1] = '(' then atCommand <- true
            elif c = '|' || c = '&' || c = ';' || c = '>' || c = '<' || c = '(' || c = ')' then
                let mutable e = i + 1
                while e < line.Length && (line[e] = c) && c <> ';' && c <> '(' && c <> ')' do e <- e + 1
                push acc Operator (line.Substring(i, e - i))
                i <- e
                atCommand <- (c = '|' || c = '&' || c = ';' || c = '(')
            elif c = '-' && not atCommand && (i = 0 || Char.IsWhiteSpace line[i - 1]) then
                let mutable e = i
                while e < line.Length && not (Char.IsWhiteSpace line[e]) && line[e] <> '=' do e <- e + 1
                push acc Flag (line.Substring(i, e - i))
                i <- e
            else
                let mutable e = i
                let stops (ch: char) = Char.IsWhiteSpace ch || "|&;<>()\"'$".IndexOf ch >= 0
                // always consume at least one char so we cannot loop
                e <- e + 1
                while e < line.Length && not (stops line[e]) do e <- e + 1
                let word = line.Substring(i, e - i)

                if atCommand && word.Contains '=' && not (word.StartsWith "=") then
                    // VAR=value prefix: name is a variable, still in command position afterwards
                    let eq = word.IndexOf '='
                    push acc Variable (word.Substring(0, eq))
                    push acc Operator "="
                    push acc Plain (word.Substring(eq + 1))
                elif shellKeywords.Contains word then
                    push acc Keyword word
                    atCommand <- true
                elif atCommand then
                    push acc Command word
                    atCommand <- false
                elif word.Length > 0 && word |> Seq.forall Char.IsDigit then
                    push acc Number word
                else
                    push acc Plain word

                i <- e

        List.ofSeq acc

    /// `$ ` / `> ` prompts are kept as muted operators so the command after them is still in command position.
    let private consoleLine (line: string) =
        let trimmed = line.TrimStart()
        let lead = line.Length - trimmed.Length

        if trimmed.StartsWith "$ " || trimmed.StartsWith "> " then
            [ Plain, line.Substring(0, lead); Operator, trimmed.Substring(0, 2) ]
            @ bashLine (trimmed.Substring 2)
        else
            bashLine line

    let private jsonLine (line: string) : (TokenKind * string) list =
        let acc = ResizeArray()
        let mutable i = 0

        while i < line.Length do
            let c = line[i]

            if c = '"' then
                let e = stringEnd line i true
                let mutable k = e
                while k < line.Length && Char.IsWhiteSpace line[k] do k <- k + 1
                let isKey = k < line.Length && line[k] = ':'
                push acc (if isKey then Key else Quoted) (line.Substring(i, e - i))
                i <- e
            elif c = '/' && i + 1 < line.Length && line[i + 1] = '/' then
                push acc Comment (line.Substring i)
                i <- line.Length
            elif Char.IsDigit c || (c = '-' && i + 1 < line.Length && Char.IsDigit line[i + 1]) then
                let mutable e = i + 1
                while e < line.Length && (Char.IsDigit line[e] || "+-.eE".IndexOf line[e] >= 0) do e <- e + 1
                push acc Number (line.Substring(i, e - i))
                i <- e
            elif Char.IsLetter c then
                let mutable e = i
                while e < line.Length && Char.IsLetter line[e] do e <- e + 1
                let word = line.Substring(i, e - i)
                push acc (if word = "true" || word = "false" || word = "null" then Keyword else Plain) word
                i <- e
            elif "{}[],:".IndexOf c >= 0 then
                push acc Operator (string c)
                i <- i + 1
            else
                push acc Plain (string c)
                i <- i + 1

        List.ofSeq acc

    /// Tokens for one line of code in the given fence language (case-insensitive).
    let tokenizeLine (lang: string option) (line: string) : (TokenKind * string) list =
        let l = lang |> Option.map (fun s -> s.Trim().ToLowerInvariant())

        match l with
        | Some("bash" | "sh" | "shell" | "zsh") -> bashLine line
        | Some "console" -> consoleLine line
        | Some("json" | "jsonc") -> jsonLine line
        | _ -> [ Plain, line ]

    /// Tokens for each line of `body`. Lines are split on `\n`, with any `\r` left on the line.
    let tokenize (lang: string option) (body: string) : (TokenKind * string) list list =
        body.Split('\n') |> Array.map (tokenizeLine lang) |> List.ofArray
