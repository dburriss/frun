/// The root command: just composes each slice's `command`.
module Frun.Cli.Cli

open Flap

let root =
    Command.create "frun"
    |> Command.version "0.1.0"
    |> Command.about "Walk through a Markdown runbook one step at a time"
    |> Command.subcommandRequired
    |> Command.subcommand NextCli.command
    |> Command.subcommand PrevCli.command
    |> Command.subcommand ResetCli.command
    |> Command.subcommand ShowCli.command
    |> Command.subcommand TocCli.command
    |> Command.subcommand CompletionsCli.command
