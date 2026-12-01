---
actions:
  bash: [copy]
  json: [print]
  sh: [print, execute]
---
Text before the first heading is shown with the first step.

# Setup

Paragraphs are printed before the code block they lead up to.

```bash
echo "this is copied to the clipboard"
```

## Configure

The default action is `copy`; the frontmatter above maps `json` to `print`.

```json
{ "name": "frun" }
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
