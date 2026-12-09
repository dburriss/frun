---
actions:
  bash: [copy]
  json: [print]
  sh: [print, execute]
---
Text before the first heading is shown with the first step.

# Setup

See the documentation at https://github.com/dburriss/frun

```bash
echo "this is copied to the clipboard"
```

## Features

- Instruction printing
- Configurable copy, print, and execute actions
- Formatting of code fences for json, yaml, and bash

## Configure

The default action is `copy`; the frontmatter above maps `json` to `print`.

```yaml
actions:
  bash: [copy]
  json: [print]
  sh: [print, execute]
```

This one prints, then runs only when `--allow-execute` is given.

```sh
echo "executed"
```

# Teardown

Headings are louder the higher they are: h1 is boldest, h2 quieter, and so on.

```bash
echo "bye"
```
