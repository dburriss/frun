# frun

A CLI tool to assist with CLI-heavy demos, runbooks, and setups. It reads a Markdown file and walks through it one step at a time: `frun next` prints the headings and paragraphs up to the next code block, then acts on that block (by default it copies it to your clipboard).

```sh
frun next            # show the next step and run its actions
frun prev            # go back one step and show it again
frun next -f demo.md # use another runbook (default: RUNBOOK.md)
frun reset           # forget progress for the runbook and start over
frun reset --all     # forget progress for every runbook
frun show            # print the whole runbook without acting on it
frun toc             # print the table of contents (headings)
frun completions zsh # shell completions
```

## Steps

The runbook is a tree: headings own what follows them until a heading of the same or a shallower level. A code block and a heading are both stopping points for `next`:

- A **step with code** is the headings and prose since the previous stop, ending with a code block. `next` shows them, then runs the block's actions.
- A **prose-only step** is prose with no code block before the next heading (or the end of the file). `next` just prints it; there is nothing to copy, print or execute. This includes text before the first heading.
- Prose after a code block never attaches to it: it leads up to the next stop.
- Headings with no prose between them stay together, so an h1 directly followed by an h2 is one stop.

Headings print louder the higher they are (h1 bold, underlined and upper-cased; deeper headings quieter and indented). Colour is off when piped or when `NO_COLOR` is set.

Progress is stored per runbook in `.frun/`, in a file named after the runbook's full path, so switching `--file` keeps each file's place. `frun reset` forgets the current file's progress so the next `frun next` starts from the top; `frun reset --all` forgets all of it.

## Actions

Each code block has one or more actions, applied in order:

| Action | What it does |
|---|---|
| `copy` | Copy the block to the OS clipboard (default) |
| `print` | Print the block to stdout |
| `execute` | Run the block with `/bin/sh -c`. Only with `--allow-execute` (or `AllowExecute` in config); otherwise it falls back to `copy` |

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
