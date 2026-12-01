#!/bin/bash

# Wrapper script for the F# install-alpha script.
#
# Arguments:
#   --dry-run    Simulate without building or installing.
#
# Usage:
#   ./install-alpha.sh
#   ./install-alpha.sh --dry-run

dotnet fsi scripts/install-alpha.fsx \
  --fsproj "src/Frun.Cli/Frun.Cli.fsproj" \
  --solution "frun.slnx" \
  --package-id "Frun.Cli" \
  "$@"
