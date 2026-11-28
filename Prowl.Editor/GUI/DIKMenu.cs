// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;
using System.Linq;

using Infinity.DIK;
using Infinity.Editor.Core;
using Infinity.Runtime;

namespace Infinity.Editor.GUI;

/// <summary>Editor commands that exercise the Desktop Integration Kit without writing a script.</summary>
public static class DikMenu
{
    private static BsodSimulator? s_bsod;

    [MenuItem("Tools/DIK/BSOD Simulator", priority: 0)]
    private static void ShowBsod()
    {
        s_bsod?.Dispose();
        s_bsod = Dik.SimulateBsod();
    }

    [MenuItem("Tools/DIK/Stop BSOD Simulator", priority: 1)]
    private static void StopBsod()
    {
        s_bsod?.Stop();
        s_bsod?.Dispose();
        s_bsod = null;
    }

    [MenuItem("Tools/DIK/Security Scan", priority: 2)]
    private static void Scan() => Dik.MessageBox(Dik.ScanSecurity().FormatForDialog(), "Infinity Engine - Security Scan", MessageBoxButtons.Ok, MessageBoxIcon.Warning);

    [MenuItem("Tools/DIK/Machine Snapshot", priority: 3)]
    private static void Snapshot()
    {
        ComputerSnapshot snapshot = Dik.Snapshot();
        Debug.Log($"[DIK] {snapshot.MachineName} | {snapshot.OsDescription} | CPU {snapshot.Cpu.Name} | " +
                  $"{snapshot.Memory.TotalBytes / (1024 * 1024)} MB RAM | {snapshot.ProcessCount} processes");
        foreach (DiskInfo disk in snapshot.Disks)
            Debug.Log($"[DIK] Disk {disk.Name}: {disk.FreeBytes / (1024 * 1024)} / {disk.TotalBytes / (1024 * 1024)} MB free");
    }

    [MenuItem("Tools/DIK/List Windows", priority: 4)]
    private static void ListWindows()
    {
        WindowInfo[] windows = [.. Dik.GetWindows()];
        Debug.Log($"[DIK] {windows.Length} visible window(s)");
        foreach (WindowInfo window in windows.Take(40))
            Debug.Log($"[DIK] 0x{window.Handle:X} {window.Title}");
    }

    [MenuItem("Tools/DIK/Beep", priority: 5)]
    private static void Beep() => Dik.Beep();

    [MenuItem("Tools/DIK/Open Engine Folder", priority: 6)]
    private static void OpenEngineFolder() => Dik.OpenFolder(AppContext.BaseDirectory);
}
