# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.1.2] - 2026-12-09

### Fixed

- A paragraph that spans several lines, or starts with inline markup such as a code span, bold, italics or a link, is no longer cut down to its last line when shown. The whole paragraph is printed.

## [0.1.1] - 2026-12-02

### Fixed

- A nested bullet list no longer swallows the rest of the runbook, which left only the headings before it and no steps. Fixed by upgrading `FuncyDown.Parser` to 0.1.2.

## [0.1.0] - 2026-12-02

### Added

- `frun next` and `frun prev` walk a Markdown runbook one step at a time, with progress in `.frun/state.json`.
- Headings are kept as a hierarchy and printed louder the higher they are.
- Per-language `copy`, `print` and `execute` actions from the YAML frontmatter; `execute` needs `--allow-execute`.
- Layered configuration: `~/.frun/config.json`, `.frun/config.json`, `FRUN__*` environment variables, then flags.
- `frun reset` forgets progress and starts over.
- `frun show` prints the whole runbook and `frun toc` prints its headings; neither runs actions or changes progress.
- `frun completions <shell>`.
