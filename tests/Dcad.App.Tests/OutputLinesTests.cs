// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Dcad.App.Commands;
using Dcad.App.Localization;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.Sdk.Plugins;
using Dcad.Sdk.Ui;

namespace Dcad.App.Tests;

/// <summary>U2 gate, slice g5: the lines of the Output panel and its Command history tab (SH-12).</summary>
public sealed class OutputLinesTests
{
    private static readonly DeviceId K1 = DeviceId.New();
    private static readonly WireId Wire14 = WireId.New();

    /// <summary>Device K1 and wire 14 (the links only read the tag and the number).</summary>
    private static ProjectDocument ADocument()
    {
        var pin = new PinRef(K1, "X1", "1");
        var document = ProjectDocument.Create("Test", DateTimeOffset.UtcNow);
        return document with
        {
            Devices = document.Devices.Add(K1, new Device { Id = K1, Tag = "K1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            Wires = document.Wires.Add(Wire14, new Wire { Id = Wire14, Number = "14", A = pin, B = pin, CsaMm2 = 1.5, Color = "RD" }),
        };
    }

    private static MainWindowViewModel WithK1()
    {
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
        Assert.True(store.Execute(new AddDevice(new Device { Id = K1, Tag = "K1", Parts = DeviceParts.Only(TestParts.Lamp.Id) })).Succeeded);
        shell.Session.Store = store;
        return shell;
    }

    private static string Text(OutputLine line) => string.Concat(line.Parts.Select(part => part.Text));

    [Theory]
    [InlineData("K1 failed", "K1", " failed")]
    [InlineData("click to place K1.", "click to place ", "K1", ".")]
    [InlineData("pin K1.X1.86 is free", "pin ", "K1.X1.86", " is free")]
    [InlineData("no device 'K1'", "no device '", "K1", "'")]
    [InlineData("wire 14 already exists", "wire ", "14", " already exists")]
    [InlineData("Wire 14", "Wire ", "14")]
    [InlineData("dây 14", "dây ", "14")]
    [InlineData("delete K1?", "delete ", "K1", "?")]
    [InlineData("14 steps", "14 steps")]
    [InlineData("K12 and XK1", "K12 and XK1")]
    public void AMessage_IsSplitAroundWhatItNames(string message, params string[] parts)
    {
        var split = new OutputEntityLinks().Split(message, ADocument());

        Assert.Equal(parts, split.Select(part => part.Text));
    }

    [Fact]
    public void ALink_KnowsItsEntity()
    {
        var links = new OutputEntityLinks();

        var device = Assert.Single(links.Split("K1.X1.86", ADocument()));
        Assert.Equal(EntityRef.Of(K1), device.Entity);
        Assert.True(device.IsLink);

        Assert.Equal(EntityRef.Of(Wire14), links.Split("wire 14", ADocument())[1].Entity);
    }

    [Fact]
    public void WithNoProject_AMessageIsPlain()
    {
        var part = Assert.Single(new OutputEntityLinks().Split("K1", null));
        Assert.False(part.IsLink);
    }

    [AvaloniaFact]
    public void ALine_HasTheRunningCommandAsSource_WithoutItsPrefixTwice()
    {
        var shell = WithK1();
        shell.CommandLine.Ask("WIRE", "Waiting", _ => null);

        shell.CommandLine.Report("WIRE: pick a pin", MessageSeverity.Warning);

        var line = shell.CommandLine.Log.Lines[^1];
        Assert.Equal("WIRE", line.Source);
        Assert.Equal("pick a pin", Text(line));
        Assert.True(line.IsWarning);
        Assert.Equal("WIRE: pick a pin", shell.CommandLine.History[^1]); // the collapsed line says it in full
    }

    [AvaloniaFact]
    public void WithNothingRunning_TheSourceIsTheApp_AndTheDefaultIsInfo()
    {
        var shell = WithK1();

        shell.CommandLine.Report("hello");

        var line = shell.CommandLine.Log.Lines[^1];
        Assert.Equal(Strings.OutputSourceApp, line.Source);
        Assert.Equal(MessageSeverity.Info, line.Severity);
    }

    [AvaloniaFact]
    public void WhatWasTyped_IsSaidBackPlain()
    {
        var shell = WithK1();

        shell.CommandLine.Invoke("PD K1 coil");

        var echo = shell.CommandLine.Log.Lines.First(line => line.Source == Strings.OutputSourceCommand);
        Assert.False(Assert.Single(echo.Parts).IsLink);
    }

    [AvaloniaFact]
    public void AnError_OpensTheOutputTab_ByItself_AWarningDoesNot()
    {
        var shell = WithK1();
        shell.Output.IsOpen = false;

        shell.CommandLine.Report("careful", MessageSeverity.Warning);
        Assert.False(shell.Output.IsOpen);

        shell.CommandLine.Report("broken", MessageSeverity.Error);

        Assert.True(shell.Output.IsOpen);
        Assert.Equal(OutputViewModel.OutputTabId, shell.Output.SelectedTab.Id);
        Assert.False(shell.Output.StaysOpen);
    }

    [AvaloniaFact]
    public void AHostReport_CarriesItsSeverity_AndAFailingCommandIsAnError()
    {
        var shell = WithK1();

        shell.Host.Report("broken", MessageSeverity.Error);
        Assert.True(shell.CommandLine.Log.Lines[^1].IsError);

        shell.CommandLine.Registry.Register(new CommandDescriptor("BOOM", [], () => throw new InvalidOperationException("no")));
        shell.CommandLine.Invoke("BOOM");
        Assert.True(shell.CommandLine.Log.Lines[^1].IsError);
    }

    [AvaloniaFact]
    public void ClickingALink_SelectsWhatItNames()
    {
        var shell = WithK1();
        shell.CommandLine.Report("no room for K1");
        var link = shell.CommandLine.Log.Lines[^1].Parts.Single(part => part.IsLink);

        shell.CommandLine.Log.OpenEntityCommand.Execute(link);

        Assert.Contains(K1, shell.Selection.Current.Devices);
    }

    [AvaloniaFact]
    public void ALinkToSomethingGone_LeavesTheSelection_AndSaysSo()
    {
        var shell = WithK1();
        shell.CommandLine.Report("no room for K1");
        var link = shell.CommandLine.Log.Lines[^1].Parts.Single(part => part.IsLink);
        var store = shell.Session.Store!;
        var other = DeviceId.New();
        Assert.True(store.Execute(new AddDevice(new Device { Id = other, Tag = "K2", Parts = DeviceParts.Only(TestParts.Lamp.Id) })).Succeeded);
        shell.Host.Selection.SelectEntities(new SelectionTarget { Devices = System.Collections.Immutable.ImmutableHashSet.Create(other) });
        Assert.True(store.Execute(new DeleteDevice(K1)).Succeeded);

        shell.CommandLine.Log.OpenEntityCommand.Execute(link);

        Assert.Contains(other, shell.Selection.Current.Devices);
        Assert.True(shell.CommandLine.Log.Lines[^1].IsWarning);
    }

    [AvaloniaFact]
    public void TheCommandHistory_ListsCommandsRun_NotTheirMessages_NorUnknownOnes()
    {
        var shell = WithK1();
        var before = shell.CommandLine.CommandLog.Lines.Count;

        shell.CommandLine.Invoke("UNDO 1");
        shell.CommandLine.Invoke("NOSUCH");
        shell.CommandLine.Report("a message");
        shell.UndoCommand.Execute(null);

        Assert.Equal(["UNDO 1", "UNDO"], shell.CommandLine.CommandLog.Lines.Skip(before).Select(Text));
    }

    [AvaloniaFact]
    public void TheCommandHistoryTab_ShowsTheCommandLog()
    {
        var shell = WithK1();

        Assert.Same(shell.CommandLine.CommandLog, shell.Output.Tabs.Single(tab => tab.Id == "history").Content);
    }

    [AvaloniaFact]
    public void InTheWindow_ALinkIsAButton_AndTheHistoryTabHasItsOwnList()
    {
        var shell = WithK1();
        var window = new MainWindow { DataContext = shell, Width = 1366, Height = 768 };
        try
        {
            window.Show();
            shell.Output.IsOpen = true;
            shell.CommandLine.Report("no room for K1");
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            var view = window.GetVisualDescendants().OfType<OutputLinesView>().Single();
            var link = view.GetVisualDescendants().OfType<Button>().Single(button => button.IsEffectivelyVisible);
            link.Command!.Execute(link.CommandParameter);
            Assert.Contains(K1, shell.Selection.Current.Devices);

            shell.Output.SelectTabCommand.Execute(shell.Output.Tabs.Single(tab => tab.Id == "history"));
            Dispatcher.UIThread.RunJobs();
            Assert.Same(shell.CommandLine.CommandLog, window.GetVisualDescendants().OfType<OutputLinesView>().Single().DataContext);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ACommandRejectedOnThePage_IsAnError()
    {
        var shell = WithK1();
        shell.Output.IsOpen = false;

        shell.ActiveSheet!.Execute(new DeleteDevice(DeviceId.New()));

        Assert.True(shell.CommandLine.Log.Lines[^1].IsError);
        Assert.True(shell.Output.IsOpen);
    }

    [AvaloniaFact]
    public void DrcWithIssues_IsAWarning_OnTheDrcTab_AndACleanOne_ASuccess()
    {
        var clean = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));
        clean.Session.Store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        clean.CommandLine.Invoke("DRC");
        Assert.False(clean.Drc.HasIssues);
        Assert.True(clean.CommandLine.Log.Lines[^1].IsSuccess);

        var shell = WithK1(); // a device with no symbol
        shell.CommandLine.Invoke("DRC");
        Assert.True(shell.Drc.HasIssues);
        Assert.True(shell.CommandLine.Log.Lines[^1].IsWarning);
        Assert.Equal(OutputViewModel.DrcTabId, shell.Output.SelectedTab.Id);
    }

    [AvaloniaFact]
    public async Task ASaveFailingTwiceWithTheSameMessage_NeverReadsAsSaved()
    {
        var shell = WithK1();
        var orphan = TopologyId.New();
        var broken = ProjectDocument.Create("Broken", DateTimeOffset.UtcNow) with
        {
            Topologies = ValueDictionary<TopologyId, Topology>.Empty.Add(orphan, new Topology { Id = orphan }),
        };
        var folder = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString());
        Directory.CreateDirectory(folder);
        shell.Session.Store = new DocumentStore(broken, new CommandContext(TestParts.Catalog));
        shell.Session.ProjectFolder = folder;
        var before = shell.CommandLine.Log.Lines.Count;

        await shell.Session.SaveProjectCommand.ExecuteAsync(null);
        await shell.Session.SaveProjectCommand.ExecuteAsync(null);
        await shell.Session.WaitForWritesAsync();

        Assert.Null(shell.SavedText);
        var lines = shell.CommandLine.Log.Lines.Skip(before).ToList();
        Assert.Equal(2, lines.Count);
        Assert.All(lines, line => Assert.True(line.IsError));

        shell.Session.Store = new DocumentStore(ProjectDocument.Create("Fixed", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        await shell.Session.SaveProjectCommand.ExecuteAsync(null);
        await shell.Session.WaitForWritesAsync();
        Assert.NotNull(shell.SavedText); // the old failure does not stick to a save that worked
    }

    [AvaloniaFact]
    public void AProjectThatCannotBeOpened_ReportsAnError()
    {
        var shell = WithK1();
        shell.Output.IsOpen = false;

        shell.Session.LastError = "cannot read it";

        Assert.True(shell.CommandLine.Log.Lines[^1].IsError);
        Assert.Equal("cannot read it", Text(shell.CommandLine.Log.Lines[^1]));
        Assert.True(shell.Output.IsOpen);
    }

    [AvaloniaFact]
    public void AnErrorAtStartUp_OpensThePanel_ThoughItCameBeforeThePanelWasThere()
    {
        var shell = new MainWindowViewModel(
            new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")),
            plugins: [new BrokenAttachPlugin()]);

        Assert.Contains(shell.CommandLine.Log.Lines, line => line.IsError);
        Assert.True(shell.Output.IsOpen);
        Assert.False(shell.Output.StaysOpen);
    }

    private sealed class BrokenAttachPlugin : IDcadPlugin
    {
        public string Id => "test.broken-attach";

        public void Register(IPluginRegistry registry) => registry.Commands.Add(new BrokenAttachCommand());

        private sealed class BrokenAttachCommand : ICommandContribution, IHostAttachable
        {
            public string Name => "BROKENATTACH";

            public IReadOnlyList<string> Aliases => [];

            public void Attach(IUiHost host) => throw new InvalidOperationException("no");
        }
    }

    [AvaloniaFact]
    public void AMessageOfTheShell_IsNotTheWaitingCommands_AndATransparentCommandSpeaksForItself()
    {
        var shell = WithK1();
        shell.CommandLine.Registry.Register(new CommandDescriptor("HOP", [], () => new HopSession(shell.Host), IsTransparent: true));
        shell.CommandLine.Ask("WIRE", "Waiting", _ => null);

        shell.CommandLine.ReportFromApp("Saved");
        Assert.Equal(Strings.OutputSourceApp, shell.CommandLine.Log.Lines[^1].Source);

        shell.CommandLine.Invoke("HOP");
        var line = shell.CommandLine.Log.Lines[^1];
        Assert.Equal("HOP", line.Source);
        Assert.Equal("nowhere to go", Text(line));
        Assert.Equal("WIRE", shell.CommandLine.ActiveCommandName);
    }

    private sealed class HopSession(IUiHost host) : ICommandSession
    {
        public string? Start(string arguments)
        {
            host.Report("HOP: nowhere to go", MessageSeverity.Warning);
            return null;
        }

        public string? HandleInput(string input) => null;
    }

    [AvaloniaFact]
    public void AnEmptyEnterAtAPrompt_LeavesNoLine()
    {
        var shell = WithK1();
        shell.CommandLine.Ask("WIRE", "Waiting", _ => null);
        var before = shell.CommandLine.Log.Lines.Count;

        shell.CommandLine.SubmitCommand.Execute(null);

        Assert.Equal(before, shell.CommandLine.Log.Lines.Count);
    }

    [AvaloniaFact]
    public void OpeningTheCollapsedPanel_ShowsTheNewestLine_AndALongLineWraps()
    {
        var shell = WithK1();
        var window = new MainWindow { DataContext = shell, Width = 1366, Height = 768 };
        try
        {
            window.Show();
            shell.Output.IsOpen = true;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            shell.Output.IsOpen = false;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            for (var i = 0; i < 60; i++)
            {
                shell.CommandLine.Report($"line {i}");
            }

            shell.CommandLine.Report(string.Concat(Enumerable.Repeat("a long message ", 60)));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            shell.Output.IsOpen = true;
            for (var i = 0; i < 3; i++)
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }

            var list = window.GetVisualDescendants().OfType<OutputLinesView>().Single().GetVisualDescendants().OfType<ListBox>().Single();
            var newest = list.ContainerFromIndex(shell.CommandLine.Log.Lines.Count - 1);
            Assert.NotNull(newest);
            Assert.True(newest.Bounds.Width <= list.Bounds.Width);
            Assert.True(newest.Bounds.Height > 30); // wrapped, not clipped at the panel's edge
        }
        finally
        {
            window.Close();
        }
    }
}
