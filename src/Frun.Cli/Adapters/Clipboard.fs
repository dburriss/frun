namespace Frun.Cli

open System
open System.Diagnostics

/// The OS clipboard, through the platform's own tool.
module Clipboard =

    let private tool () : string * string list =
        if OperatingSystem.IsMacOS() then
            "pbcopy", []
        elif OperatingSystem.IsWindows() then
            "clip", []
        elif not (String.IsNullOrEmpty(Environment.GetEnvironmentVariable "WAYLAND_DISPLAY")) then
            "wl-copy", []
        else
            "xclip", [ "-selection"; "clipboard" ]

    let copy (text: string) : Result<unit, string> =
        let name, args = tool ()
        let info = ProcessStartInfo(name)
        info.RedirectStandardInput <- true
        info.UseShellExecute <- false

        for a in args do
            info.ArgumentList.Add a

        try
            use p = Process.Start info
            p.StandardInput.Write text
            p.StandardInput.Close()
            p.WaitForExit()
            if p.ExitCode = 0 then Ok() else Error(name + " exited with " + string p.ExitCode)
        with ex ->
            Error("could not run " + name + ": " + ex.Message)
