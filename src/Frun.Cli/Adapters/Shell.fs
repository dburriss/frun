namespace Frun.Cli

open System
open System.Diagnostics

/// Runs a command through the platform shell, inheriting stdio so output shows live.
module Shell =

    let run (command: string) : Result<int, string> =
        let info =
            if OperatingSystem.IsWindows() then
                ProcessStartInfo("cmd", [ "/c"; command ])
            else
                ProcessStartInfo("/bin/sh", [ "-c"; command ])

        info.UseShellExecute <- false

        try
            use p = Process.Start info
            p.WaitForExit()
            Ok p.ExitCode
        with ex ->
            Error ex.Message
