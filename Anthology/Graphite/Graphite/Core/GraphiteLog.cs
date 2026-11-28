// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;
using System.IO;

namespace Infinity.Graphite;

/// <summary>
/// Where the graphics layer's diagnostics go. The console is empty for a windowed host started by double click or
/// from an IDE, and the debugger output is only there while one is attached, so the same lines are appended to a
/// file as well: <c>graphite.log</c> next to the executable, or wherever <c>PROWL_GRAPHITE_LOG</c> points.
/// </summary>
public static class GraphiteLog
{
    private static readonly object s_lock = new();
    private static string? s_path;
    private static bool s_fileFailed;

    /// <summary>The file the diagnostics are appended to, whether or not it could be opened.</summary>
    public static string FilePath
    {
        get
        {
            s_path ??= Environment.GetEnvironmentVariable("PROWL_GRAPHITE_LOG") is { Length: > 0 } custom
                ? custom
                : Path.Combine(AppContext.BaseDirectory, "graphite.log");
            return s_path;
        }
    }

    /// <summary>Writes one line to the console, the debugger and the log file. Never throws.</summary>
    public static void Write(string message)
    {
        try
        {
            Console.WriteLine(message);
            System.Diagnostics.Debug.WriteLine(message);
        }
        catch
        {
            // A host without a console and without a debugger still gets the file.
        }

        if (s_fileFailed)
            return;

        try
        {
            lock (s_lock)
                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}{Environment.NewLine}");
        }
        catch
        {
            // An unwritable directory costs the file, not the message: the console and the debugger still had it.
            s_fileFailed = true;
        }
    }
}
