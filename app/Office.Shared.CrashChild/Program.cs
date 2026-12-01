// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

// Started by Office.Shared.Tests (FailureInjectionTests, ContentionTests). Each mode reaches a point inside a save, writes the `ready` file, and waits to be killed
// (or, for leave-wal, ends itself without closing the file). Usage: Office.Shared.CrashChild <mode> <ready-file> <args...>
using Office.Shared;

if (args.Length < 2) { Console.Error.WriteLine("usage: <mode> <ready-file> <args...>"); return 2; }
var mode = args[0];
var ready = args[1];
var big = "{\"name\":\"unsaved\",\"pad\":\"" + new string('x', 4 * 1024 * 1024) + "\"}";   // large enough to spill pages into the log before commit
var details = new StoreDetails("P", "", "", "", "", "Project Manager");

void Hang()
{
    File.WriteAllText(ready, Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
    Thread.Sleep(Timeout.Infinite);
}

switch (mode)
{
    case "ops-save":                     // killed inside a AORMS-Works save transaction
    {
        using var odp = OdpFile.Open(args[2]);
        odp.Batch(() => { odp.SetProjectDoc(big); Hang(); });
        return 1;
    }
    case "drawing-then-ops-save":        // a drawing write commits (as AORMS-Works drafting's save), then killed inside the AORMS-Works save
    {
        using var odp = OdpFile.Open(args[2]);
        odp.SetDrawing("a.dxf", "dxf", System.Text.Encoding.UTF8.GetBytes(args[3]));
        odp.Batch(() => { odp.SetProjectDoc(big); Hang(); });
        return 1;
    }
    case "save-as":                      // killed after the Save as copy is written, before it takes the name
        ProjectSaveAs.Run(args[2], args[3], "{\"name\":\"copy\"}", details, Array.Empty<StoreLevel>(), _ => OpenElsewhereResult.No, afterWrite: _ => Hang());
        return 1;
    case "first-save":                   // killed after the new file is complete, before it replaces the existing one
        ProjectFirstSave.Write(args[2], "New", "{\"name\":\"new\"}", _ => OpenElsewhereResult.No, afterWrite: _ => Hang());
        return 1;
    case "first-save-before-rename":     // killed after an existing target's log is removed and before the new file takes the name
        ProjectFilePlace.BeforeRenameForTest = _ => Hang();
        ProjectFirstSave.Write(args[2], "New", "{\"name\":\"new\"}", _ => OpenElsewhereResult.No);
        return 1;
    case "write-doc":                    // a standalone AORMS-Works saving its own record into the file, then ending normally
    {
        using (var odp = OdpFile.Open(args[2])) odp.SetProjectDoc(args[3]);
        File.WriteAllText(ready, "done");
        return 0;
    }
    case "leave-wal":                    // commits a project record and ends without closing: the file is left with its log
    {
        var odp = OdpFile.Open(args[2]);
        odp.SetProjectDoc(args[3]);
        File.WriteAllText(ready, "done");
        System.Diagnostics.Process.GetCurrentProcess().Kill();      // no close, no checkpoint, no crash dump
        return 1;
    }
    default:
        Console.Error.WriteLine($"unknown mode {mode}");
        return 2;
}
