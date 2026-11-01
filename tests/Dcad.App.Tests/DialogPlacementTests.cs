// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.App.Views;

namespace Dcad.App.Tests;

/// <summary>docs/ui SH-20: a resizable dialog opens at the size it was closed with; a message box does not.</summary>
public sealed class DialogPlacementTests
{
    private static AppSettingsStore NewStore() =>
        new(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json"));

    [AvaloniaFact]
    public void AResizableDialog_ReopensAtTheSizeItWasClosedWith()
    {
        var store = NewStore();
        var first = new SettingsDialog();
        DialogPlacement.Remember(first, store);
        first.Show();
        first.Width = 700;
        first.Height = 500;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        first.Close();

        var saved = Assert.Single(store.Load().Dialogs);
        Assert.Equal(typeof(SettingsDialog).FullName, saved.Key);
        Assert.Equal(700, saved.Value.Width);
        Assert.Equal(500, saved.Value.Height);

        var second = new SettingsDialog();
        DialogPlacement.Remember(second, store);
        Assert.Equal(700, second.Width);
        Assert.Equal(500, second.Height);
    }

    [AvaloniaFact]
    public void ARememberedSizeBelowTheMinimum_IsRaisedToIt()
    {
        var store = NewStore();
        store.Save(store.Load() with { Dialogs = new Dictionary<string, DialogBounds> { [typeof(SettingsDialog).FullName!] = new(0, 0, 10, 10) } });

        var dialog = new SettingsDialog();
        DialogPlacement.Remember(dialog, store);

        Assert.Equal(dialog.MinWidth, dialog.Width);
        Assert.Equal(dialog.MinHeight, dialog.Height);
    }

    [AvaloniaFact]
    public void AMessageBoxSizedToItsText_IsNotRemembered()
    {
        var store = NewStore();
        var dialog = new ConfirmDialog();
        DialogPlacement.Remember(dialog, store);
        dialog.Show();
        dialog.Close();

        Assert.Empty(store.Load().Dialogs);
    }

    [AvaloniaFact]
    public void BadRememberedBounds_AreDroppedWhenLoading()
    {
        var store = NewStore();
        Directory.CreateDirectory(Path.GetDirectoryName(store.FilePath)!);
        File.WriteAllText(store.FilePath, """{ "Dialogs": { "A": { "X": 0, "Y": 0, "Width": -5, "Height": 100 }, "B": null, "C": { "X": 1, "Y": 2, "Width": 300, "Height": 200 } } }""");

        var dialogs = store.Load().Dialogs;

        Assert.Equal(["C"], dialogs.Keys);
    }
}
