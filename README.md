# frun

A CLI tool to assist with CLI-heavy demos, runbooks, and setups. It reads a Markdown file and walks through it one step at a time: `frun next` prints the headings and paragraphs up to the next code block, then acts on that block (by default it copies it to your clipboard).

```sh
frun next            # show the next step and run its actions
frun prev            # go back one step and show it again
frun next -f demo.md # use another runbook (default: RUNBOOK.md)
frun completions zsh # shell completions
```

## Steps

The runbook is a tree: headings own what follows them until a heading of the same or a shallower level. A **step** is everything since the previous code block, ending with a code block, so a step shows every heading you entered along the way. Headings print louder the higher they are (h1 bold, underlined and upper-cased; deeper headings quieter and indented). Colour is off when piped or when `NO_COLOR` is set.

Progress is stored in `.frun/state.json`. Changing `--file` starts that file from the beginning.

## Actions

Each code block has one or more actions, applied in order:

| Action | What it does |
|---|---|
| `copy` | Copy the block to the OS clipboard (default) |
| `print` | Print the block to stdout |
| `execute` | Run the block with `/bin/sh -c`. Only with `--allow-execute` (or `AllowExecute` in config); otherwise skipped with a notice |

Actions are chosen per fence language in the YAML frontmatter of the Markdown file:

```markdown
---
actions:
  json: [print]
  bash: [copy, execute]
---
```

A language that isn't listed uses the default actions (`copy`). See [examples/RUNBOOK.md](examples/RUNBOOK.md).

## Configuration

Settings come from these layers, later ones winning:

1. `~/.frun/config.json`
2. `.frun/config.json`
3. Environment variables prefixed `FRUN_`, with `__` as the separator (`FRUN__AllowExecute=true`)
4. Command-line flags

| Key | Meaning |
|---|---|
| `File` | Runbook path (default `RUNBOOK.md`) |
| `AllowExecute` | Allow `execute` actions (default `false`) |
| `DefaultActions` | Actions for languages without an entry (default `["copy"]`) |
| `Actions` | Per-language actions, e.g. `{ "json": ["print"] }`. Wins over the frontmatter |

```json
{
  "DefaultActions": ["print"],
  "Actions": { "bash": ["copy"] }
}
```

Action resolution per code block: config `Actions[lang]`, then frontmatter `actions[lang]`, then `DefaultActions`, then `copy`.

## Exit codes

`0` success, `1` unexpected error, `2` bad input (missing or invalid runbook, bad flag), `3` a command run by `execute` failed, `4` clipboard failure, `5` unreadable or unwritable state. A failing step is not marked as done, so `frun next` retries it.
