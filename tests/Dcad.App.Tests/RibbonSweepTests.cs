// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using Avalonia.Headless.XUnit;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.App.Tests;

/// <summary>
/// F7 (acceptance.md rows S7, S9): every enabled item of the ribbon is pressed once on the trial machine, with a device selected and then
/// with a wire selected, in English and in Vietnamese. None fails, none is unknown, and what it shows is in the app's language.
/// </summary>
[Collection(nameof(AppLanguage))]
public sealed class RibbonSweepTests
{
    [AvaloniaTheory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryRibbonItem_DoesSomething_InTheAppsLanguage(string language)
    {
        using var app = new WholeAppRun(language, "ribbon");
        var project = Path.Combine(app.Folder, "machine-24v.dcad");
        Copy(Path.Combine(WholeAppRun.RepoRoot(), "samples", "machine-24v.dcad"), project);
        var shell = app.Shell;
        shell.Session.OpenRecentCommand.Execute(project);
        WholeAppRun.Settle();
        var store = shell.Session.Store!;
        var pages = SchematicPages.For(shell.Host);
        var page = pages.Active!.SheetId;
        var start = store.Current;
        var relay = start.Devices.Values.Single(d => d.Tag == "K1").Id;
        var wire = start.Sheets[page].WireGraphics.Values.First().WireId;

        var failed = new List<string>();
        var commands = shell.Ribbon.Tabs.Concat(shell.Ribbon.ContextTabs).SelectMany(t => t.Groups).SelectMany(g => g.Items)
            .Where(i => i.CommandName is { Length: > 0 } name && !name.StartsWith("FRAMEEDIT", StringComparison.Ordinal) && !name.StartsWith("PARTEDIT", StringComparison.Ordinal))
            .Select(i => i.CommandName!)
            .Concat(["EDITCOMPONENT", "NEWCONNECTOR", "LIBSOURCES", "LIBRELOAD", "LIBIMPORT", "LIBEXPORT", "PARTS", "PRODUCTGROUPS", "FUNCTIONTYPES"]) // the Library page's, off the ribbon (CR-56)
            .Distinct(StringComparer.Ordinal).ToList();
        Assert.True(commands.Count > 100, $"Only {commands.Count} commands were found on the ribbon.");
        foreach (var command in commands)
        {
            foreach (var onWire in new[] { false, true })
            {
                pages.Open(page);
                shell.Host.Selection.SelectEntities(onWire ? new SelectionTarget { Wires = ImmutableHashSet.Create(wire) } : new SelectionTarget { Devices = ImmutableHashSet.Create(relay) });
                WholeAppRun.Settle();
                var lines = shell.CommandLine.Log.Lines.Count;
                try
                {
                    app.Run(command);
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    failed.Add($"{command}: {ex.GetType().Name} {ex.Message}");
                }

                app.Look(command + (onWire ? " wire" : " device"));
                app.ReadOutput(command, lines);
                foreach (var line in shell.CommandLine.Log.Lines.Skip(lines).Where(l => l.IsError || string.Concat(l.Parts.Select(p => p.Text)).Contains("Unknown command", StringComparison.Ordinal)))
                {
                    failed.Add($"{command} ({(onWire ? "wire" : "device")}): {string.Concat(line.Parts.Select(p => p.Text))}");
                }

                pages.Active?.Cancel();
                shell.CommandLine.CancelCommand.Execute(null);
                while (store.UndoSteps.Count > 0 && !ReferenceEquals(store.Current, start))
                {
                    store.Undo();
                }
            }
        }

        Assert.True(failed.Count == 0, string.Join(Environment.NewLine, failed));
        Assert.True(!app.Wrong.Any(), string.Join(Environment.NewLine, app.Wrong));
        Assert.True(app.Dialogs.Count > 15, "Dialogs shown: " + string.Join(", ", app.Dialogs));
    }

    private static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from))
        {
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        }

        foreach (var folder in Directory.GetDirectories(from))
        {
            Copy(folder, Path.Combine(to, Path.GetFileName(folder)));
        }
    }
}
