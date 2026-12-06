// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Dcad.App.Commands;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dcad.Canvas.Avalonia;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>CR-05: a letter on the drawing runs its command at once, and a question with one-letter answers takes the letter, with no Enter.</summary>
public sealed class HotkeyTests
{
    private static readonly SheetId Page = SheetId.New();

    private static CommandDescriptor Command(string name, string? scope, string? hotkey, string[]? aliases = null) =>
        new(name, aliases ?? [], () => throw new NotSupportedException(), scope, Hotkey: hotkey);

    [Fact]
    public void TheRegistry_ResolvesAHotkey_InTheActiveScopeFirst_ThenGlobally()
    {
        var registry = new CommandRegistry { ActiveScope = "schematic" };
        registry.Register(Command("WIRE", "schematic", "W"));
        registry.Register(Command("SPLICENODE", "harness", "W"));
        registry.Register(Command("FIND", null, "F"));

        Assert.True(registry.TryResolveHotkey("w", out var wire)); // not case sensitive
        Assert.Equal("WIRE", wire!.Name);
        Assert.True(registry.TryResolveHotkey("F", out var find));
        Assert.Equal("FIND", find!.Name);
        Assert.False(registry.TryResolveHotkey("Q", out _));

        registry.ActiveScope = "harness";
        Assert.True(registry.TryResolveHotkey("W", out var other));
        Assert.Equal("SPLICENODE", other!.Name);
    }

    [Fact]
    public void TheRegistry_RefusesTwoCommandsOnOneLetter_AndALetterThatIsNotOne()
    {
        var registry = new CommandRegistry();
        registry.Register(Command("WIRE", "schematic", "W"));
        registry.Register(Command("FIND", null, "F"));

        Assert.Throws<InvalidOperationException>(() => registry.Register(Command("WALL", "schematic", "w")));
        Assert.Throws<InvalidOperationException>(() => registry.Register(Command("FILL", "schematic", "F"))); // a global letter hides it
        Assert.Throws<InvalidOperationException>(() => registry.Register(Command("TWO", "schematic", "AB")));
        Assert.Throws<InvalidOperationException>(() => registry.Register(Command("DIGIT", "schematic", "1")));
        registry.Register(Command("OTHER", "harness", "W")); // another workspace may use the same letter
    }

    [AvaloniaFact]
    public void RunHotkey_RunsTheCommand_ButNotWhileACommandWaits()
    {
        var line = NewShell().CommandLine;

        Assert.False(line.RunHotkey("Q"));
        Assert.True(line.RunHotkey("W")); // WIRE: no sheet is open, so it only says so
        Assert.Null(line.ActiveCommandName);

        line.Ask("WIRE", "[C]ancel", _ => null);
        Assert.False(line.RunHotkey("W")); // a waiting command owns the letters
    }

    [AvaloniaFact]
    public void AnswerChoice_AnswersAtOnce_WithALetterOfTheQuestion_AndOnlyThen()
    {
        var line = NewShell().CommandLine;
        string? answered = null;
        line.Ask("WIRE", "Pin X already has wire 1. [S]plice / [A]llow / [C]ancel <A>:", "SAC", answer =>
        {
            answered = answer;
            return null;
        });

        Assert.False(line.AnswerChoice('x'));
        Assert.Null(answered);
        Assert.True(line.AnswerChoice('s'));
        Assert.Equal("S", answered);
        Assert.Null(line.ActiveCommandName);
        Assert.Null(line.ActiveChoiceKeys);
        Assert.False(line.AnswerChoice('s')); // nothing waits any more
    }

    [AvaloniaFact]
    public void AQuestionWithoutChoiceKeys_IsAnsweredByTypingAsBefore()
    {
        var line = NewShell().CommandLine;
        line.Ask("PD", "Device tag:", _ => null);

        Assert.Null(line.ActiveChoiceKeys);
        Assert.False(line.AnswerChoice('k'));
    }

    [AvaloniaFact]
    public void TheSetting_FollowsTheSettingsFile_AtOnce()
    {
        var store = new AppSettingsStore(NewSettingsPath());
        var shell = new MainWindowViewModel(store);
        Assert.False(shell.CadCommandTyping);

        var page = new GeneralSettingsViewModel(store) { CadCommandTyping = true };

        Assert.True(shell.CadCommandTyping);
        Assert.True(store.Load().CadCommandTyping);

        GeneralSettingsViewModel.Reset(store);
        Assert.False(shell.CadCommandTyping);
        Assert.NotNull(page);
    }

    [AvaloniaFact]
    public void Del_OnTheCanvas_DeletesTheSelection_WithNoQuestion()
    {
        var (shell, store, lamp) = TwoLamps(NewShell());
        using var host = new Keys(shell);
        host.EditorPage.State.ReplaceSelection([EntityRef.Of(lamp)]);

        host.Window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
        Dispatcher.UIThread.RunJobs();

        Assert.Single(store.Current.Devices); // CR-06: E1's only symbol went, so E1 and its wire went too
        Assert.Empty(store.Current.Wires);
        Assert.Null(shell.CommandLine.ActiveCommandName);
    }

    [AvaloniaFact]
    public void KeyW_StartsTheWireTool_WithNoEnter_AndTheLetterIsNotTyped()
    {
        var (shell, _, _) = TwoLamps(NewShell());
        using var host = new Keys(shell);

        host.Press(PhysicalKey.W, "w");

        Assert.IsType<WireTool>(host.EditorPage.ActiveTool);
        Assert.False(shell.CommandInput.IsOpen);
    }

    [AvaloniaFact]
    public void AKeyWithoutAShortcut_OpensNothing_AndTheSlashOpensTheInput_OnlyWithTheCommandInputOn()
    {
        var settings = new AppSettingsStore(NewSettingsPath());
        var (shell, _, _) = TwoLamps(new MainWindowViewModel(settings));
        using var host = new Keys(shell);

        host.Press(PhysicalKey.Q, "q");
        Assert.False(shell.CommandInput.IsOpen);

        host.Window.KeyTextInput("/");
        Assert.False(shell.CommandInput.IsOpen); // CR-20: off by default - commands start from their buttons

        settings.Save(settings.Load() with { CommandLine = true });
        host.Window.KeyTextInput("/");
        Assert.True(shell.CommandInput.IsOpen);
        Assert.Equal(string.Empty, shell.CommandInput.Text);
    }

    [AvaloniaFact]
    public void WithCadStyleTyping_TheLetterOpensTheInput_AndRunsNothing()
    {
        var settings = new AppSettingsStore(NewSettingsPath());
        var shell = new MainWindowViewModel(settings);
        settings.Save(settings.Load() with { CadCommandTyping = true });
        TwoLamps(shell);
        using var host = new Keys(shell);

        host.Press(PhysicalKey.W, "w");

        Assert.IsNotType<WireTool>(host.EditorPage.ActiveTool);
        Assert.True(shell.CommandInput.IsOpen);
        Assert.Equal("w", shell.CommandInput.Text);
    }

    [AvaloniaFact]
    public void KeyR_RotatesTheSelectedSymbol_InOneStep()
    {
        var (shell, store, lamp) = TwoLamps(NewShell());
        using var host = new Keys(shell);
        host.EditorPage.State.ReplaceSelection([EntityRef.Of(lamp)]);
        var steps = store.UndoSteps.Count;

        host.Press(PhysicalKey.R, "r");

        Assert.Equal(steps + 1, store.UndoSteps.Count);
    }

    [AvaloniaFact]
    public void Space_RotatesTheSelection_WhenNoToolClaimsIt()
    {
        var (shell, store, lamp) = TwoLamps(NewShell());
        using var host = new Keys(shell);
        host.EditorPage.State.ReplaceSelection([EntityRef.Of(lamp)]);
        var steps = store.UndoSteps.Count;

        host.Window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
        host.Window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(steps + 1, store.UndoSteps.Count);
        Assert.Equal(Rotation.R90, store.Current.Sheets[Page].Symbols[lamp].Rotation);
    }

    [AvaloniaFact]
    public void ARotatedGroup_TurnsAboutItsCentre_AsOneStep()
    {
        var (shell, store, lamp) = TwoLamps(NewShell());
        using var host = new Keys(shell);
        var symbols = store.Current.Sheets[Page].Symbols;
        var before = symbols.Values.ToDictionary(s => s.Id, s => s.Position);
        host.EditorPage.State.ReplaceSelection(symbols.Keys.Select(id => EntityRef.Of(id)));
        var steps = store.UndoSteps.Count;

        Assert.True(host.EditorPage.RotateSelection());

        Assert.Equal(steps + 1, store.UndoSteps.Count);
        var after = store.Current.Sheets[Page].Symbols;
        Assert.All(after.Values, s => Assert.Equal(Rotation.R90, s.Rotation));
        // Both symbols were on one row; turned about a common centre they are on one column, the same distance apart.
        Assert.Equal(after[lamp].Position.X, after.Values.Single(s => s.Id != lamp).Position.X);
        Assert.Equal(Math.Abs(before.Values.Max(p => p.X) - before.Values.Min(p => p.X)), Math.Abs(after.Values.Max(s => s.Position.Y) - after.Values.Min(s => s.Position.Y)));

        Assert.True(host.EditorPage.RotateSelection(clockwise: true)); // back where they were
        Assert.All(store.Current.Sheets[Page].Symbols.Values, s => Assert.Equal(before[s.Id], s.Position));
    }

    [AvaloniaFact]
    public void ShiftDel_DeletesTheDeviceOfTheSelectedSymbol_EvenWhenAnotherSymbolDrawsIt()
    {
        var (shell, store, lamp) = TwoLamps(NewShell());
        var device = store.Current.Sheets[Page].Symbols[lamp].DeviceId;
        Assert.True(store.Execute(new PlaceSymbol(Page, new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = device, Position = new Point2(150, 200) })).Succeeded);
        using var host = new Keys(shell);
        host.EditorPage.State.ReplaceSelection([EntityRef.Of(lamp)]);

        host.Window.KeyPressQwerty(PhysicalKey.Delete, RawInputModifiers.Shift);
        Dispatcher.UIThread.RunJobs();

        Assert.False(store.Current.Devices.ContainsKey(device));
        Assert.DoesNotContain(store.Current.Sheets[Page].Symbols.Values, s => s.DeviceId == device); // both symbols went
    }

    [AvaloniaFact]
    public void ASecondWireOnAPin_IsAnsweredByOneKey_NoEnter()
    {
        var (shell, store, _) = TwoLamps(NewShell());
        using var host = new Keys(shell);
        var wires = store.Current.Wires.Count;

        DrawSecondWire(host.EditorPage);
        Assert.Equal("WIRE", shell.CommandLine.ActiveCommandName);
        Assert.Equal("SAC", shell.CommandLine.ActiveChoiceKeys);
        host.Press(PhysicalKey.C, "c"); // cancel
        Assert.Null(shell.CommandLine.ActiveCommandName);
        Assert.Equal(wires, store.Current.Wires.Count);
        Assert.False(shell.CommandInput.IsOpen);

        DrawSecondWire(host.EditorPage);
        host.Press(PhysicalKey.A, "a"); // allow
        Assert.Equal(wires + 1, store.Current.Wires.Count);
        Assert.Null(shell.CommandLine.ActiveCommandName);
    }

    private static void DrawSecondWire(SheetEditorViewModel page)
    {
        page.UseWire();
        var markers = page.Scene.Items.OfType<PinMarkerRenderItem>().ToList();
        var start = markers.First(m => !m.Connected && m.Position.X < 150).Position;
        var end = markers.First(m => m.Connected && m.Position.X > 150).Position;
        page.PointerDown(start);
        page.PointerUp(start);
        page.PointerMove(end);
        page.PointerDown(end);
        page.PointerUp(end);
    }

    private static string NewSettingsPath() => Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json");

    private static MainWindowViewModel NewShell() => new(new AppSettingsStore(NewSettingsPath()));

    /// <summary>Two lamps on one page, joined E1.2 to E2.1; the page is open.</summary>
    private static (MainWindowViewModel Shell, DocumentStore Store, SymbolInstanceId FirstLamp) TwoLamps(MainWindowViewModel shell)
    {
        var store = new DocumentStore(ProjectDocument.Create("Hotkeys", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var (e1, e2, s1, s2, wire) = (DeviceId.New(), DeviceId.New(), SymbolInstanceId.New(), SymbolInstanceId.New(), WireId.New());
        Assert.True(store.Execute(new Transaction("Set up",
        [
            new AddSheet(new Sheet { Id = Page, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId }),
            new AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new AddDevice(new Device { Id = e2, Tag = "E2", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s1, DeviceId = e1, Position = new Point2(50, 100) }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s2, DeviceId = e2, Position = new Point2(250, 100) }),
            new AddWire(new Wire { Id = wire, Number = "5", A = new PinRef(e1, "X1", "2"), B = new PinRef(e2, "X1", "1"), CsaMm2 = 1.5, Color = "RD" }),
            new AddWireGraphic(Page, new WireGraphic { Id = WireGraphicId.New(), WireId = wire, Start = new PinGraphicAnchor(s1, new("X1", "2")), End = new PinGraphicAnchor(s2, new("X1", "1")) }),
        ])).Succeeded);
        shell.Session.Store = store;
        return (shell, store, s1);
    }

    /// <summary>The shell in a window with the page open and the canvas focused, so keys reach the window's key handler as typed ones do.</summary>
    private sealed class Keys : IDisposable
    {
        public Keys(MainWindowViewModel shell)
        {
            Window = new MainWindow { DataContext = shell, Width = 1366, Height = 768 };
            Window.Show();
            Dispatcher.UIThread.RunJobs();
            EditorPage = SchematicPages.For(shell.Host).Open(Page)!;
            Dispatcher.UIThread.RunJobs();
            Assert.True(Window.GetVisualDescendants().OfType<CadCanvasControl>().First().Focus());
        }

        public MainWindow Window { get; }

        public SheetEditorViewModel EditorPage { get; }

        /// <summary>A key goes down and, as on a keyboard, its character follows as text input.</summary>
        public void Press(PhysicalKey key, string text)
        {
            Window.KeyPressQwerty(key, RawInputModifiers.None);
            Window.KeyTextInput(text);
            Dispatcher.UIThread.RunJobs();
        }

        public void Dispose() => Window.Close();
    }
}
