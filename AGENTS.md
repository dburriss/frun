# frun

A CLI tool to assist with CLI-heavy demos, runbooks, and setups. It reads a Markdown file and walks through the commands it contains.

`CLAUDE.md` is a symlink to this file. Edit `AGENTS.md` only.

## Stack

| Concern | Choice |
|---|---|
| Language | F# |
| Target | `net10.0`, Native AOT (`PublishAot`) |
| CLI parsing | [Flap](https://github.com/dburriss/flap) (reflection-free, pipe-friendly) |
| Configuration | [Foncig](https://github.com/dburriss/foncig) (`Foncig.Defaults`, `Foncig.Core`, `Foncig.Json`) |
| JSON | [Flexi.Json](https://github.com/dburriss/flexi-json). Config file is `flexi.json`-style JSON read through Foncig/Flexi, no reflection serializers |
| Markdown parsing | `FuncyDown.Parser` |
| Tests | xUnit v3 (`xunit.v3`) |

Everything must stay AOT/trim safe. Do **not** add `Microsoft.Extensions.Configuration` binding, `System.Text.Json` reflection serialization, YamlDotNet, or Argu. Check any new package under `PublishAot` and fix warnings before relying on it.

## Architecture

Follows the eru guide `software-design/fsharp-cli-design` (read it with eru before structuring new code): a domain project with no CLI dependency, and a CLI project organised by **slice** (one folder per command), not by layer.

```
src/
  Frun.Domain/        no reference to Flap or Foncig
    Shared.fs         only what 2+ slices share (types, errors, ports)
    <Slice>/<Name>.fs command type + use case (`handle`)
  Frun.Cli/           references Frun.Domain, Flap, Foncig
    Shared.fs         Deps, Output helpers (Result -> exit code)
    <Slice>/<Name>Cli.fs   Flap definition + pure mapper + (|Cmd|_|) pattern + run
    Cli.fs            root command composed from each slice's `command`
    Program.fs        parse, build Deps once, one dispatch line per command
tests/
  Frun.Domain.Tests/
  Frun.Cli.Tests/
```

Each CLI slice is one module with four parts:

1. **Flap definition**: `let command = Command.create name |> Command.arg ...`
2. **Pure mapper**: `map (m: Matches) : Result<DomainCommand, string>`
3. **Partial active pattern**: `let (|RunCmd|_|) (m: Matches) = Matches.trySubcommand name m |> Option.map map`
4. **`run deps mapped`**: calls the use case and renders output (`Output.orFail` gives exit code 2 on mapping failure)

`Program.fs` parses with the pure `Command.tryParse`, builds `Deps` once, then dispatches one line per command:

```fsharp
match m with
| RunCmd cmd         -> RunCli.run deps cmd
| CompletionsCmd cmd -> CompletionsCli.run deps cmd
| _                  -> Output.fail "unknown command"
```

Adding a command = a folder in each project, one line in `Cli.fs`, one line in `Program.fs`. No `Commands/`, `Handlers/` or `Router` folders.

Rules:

- Feed `Arg.possibleValues` and the mapper's parser from the same list of names so shell completion and validation cannot drift.
- Include a `completions <shell>` slice (CLI-only, no domain counterpart) that generates scripts from the root command in `Deps`.
- Parse and map are pure. Console is touched only in `run` and `main`.
- Name domain modules (`RunBook`) and CLI modules (`RunBookCli`) differently to avoid clashes.
- Read config and env vars once in `main` (Foncig, decoded into a plain settings record) and pass values or ports via `Deps`. Slices never see the config object.
- Parse the Markdown with FuncyDown in an adapter and map to domain types there. The domain never sees parser types.
- Executing shell commands is an adapter behind a port (a record of functions) so use cases are testable without spawning processes.
- Exit codes: `0` success, `1` general error, `2` bad input or mapping failure, `3+` domain-specific. Success output to stdout, errors to stderr.

## Build and test

```sh
dotnet build
dotnet test --solution frun.slnx   # Microsoft.Testing.Platform (opted in via global.json)
dotnet publish src/Frun.Cli -c Release -r osx-arm64   # Native AOT
```

Project settings for the CLI project:

```xml
<TargetFramework>net10.0</TargetFramework>
<OtherFlags>$(OtherFlags) --reflectionfree</OtherFlags>
<TreatWarningsAsErrors>true</TreatWarningsAsErrors>
<PublishAot>true</PublishAot>
<InvariantGlobalization>true</InvariantGlobalization>
<WarningsNotAsErrors>IL2104;IL3053</WarningsNotAsErrors> <!-- FSharp.Core warnings -->
```

Test projects use `xunit.v3` with `Microsoft.NET.Test.Sdk` and `xunit.runner.visualstudio`. Prefer testing pure mappers and use cases directly; use fakes for ports.

## Conventions

- Prefer immutable data, `Result` for expected failures, no exceptions for control flow.
- Keep changes small and tested. Add a test with every behaviour change.
- Do not commit unless asked.
