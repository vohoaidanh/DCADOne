// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.Input;
using Dcad.App.ViewModels;
using Dcad.Sdk.Ui;

namespace Dcad.App.Ribbon;

/// <summary>
/// What a ribbon item does (REP-12): an item of the shell's own (<see cref="ShellRibbon"/>: panels, theme, language,
/// help) by its id; a toggle by its <see cref="RibbonItemSpec.State"/> (the drawing aids); any other by its typed
/// command, through <see cref="CommandLineViewModel.Invoke"/> (same path as typing it). An item with none of these is
/// shown disabled with its plan step.
/// </summary>
internal static class RibbonBindings
{
    /// <summary>The toggle states a contributed item may name (as the status bar's drawing-aid fields).</summary>
    public static IReadOnlySet<string> States { get; } = new HashSet<string>(StringComparer.Ordinal) { "grid", "snap", "ortho", "showgrid", "showmarkers" };

    public static Func<IRibbonContribution, RibbonItemSpec, RibbonAction?> For(MainWindowViewModel vm)
    {
        var shell = ShellActions(vm);
        // A binding to an id the shell's layout lacks is a programming error, not a silent no-op.
        var ids = ShellRibbonLayout.ViewGroups.Concat(ShellRibbonLayout.HelpTab.Groups).SelectMany(g => g.Items).Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
        if (shell.Keys.Where(id => !ids.Contains(id)).ToList() is { Count: > 0 } unknown)
        {
            throw new InvalidOperationException($"Shell ribbon actions bound to unknown item ids: {string.Join(", ", unknown)}");
        }

        var states = new Dictionary<string, RibbonAction>(StringComparer.Ordinal)
        {
            ["showgrid"] = new RibbonAction.Toggle([nameof(vm.IsGridVisible)], () => vm.IsGridVisible, v => vm.IsGridVisible = v),
            ["showmarkers"] = new RibbonAction.Toggle([nameof(vm.IsMarkersVisible)], () => vm.IsMarkersVisible, v => vm.IsMarkersVisible = v),
            ["grid"] = new RibbonAction.Toggle([nameof(vm.IsGridEnabled)], () => vm.IsGridEnabled, v => vm.IsGridEnabled = v),
            ["snap"] = new RibbonAction.Toggle([nameof(vm.IsSnapEnabled)], () => vm.IsSnapEnabled, v => vm.IsSnapEnabled = v),
            ["ortho"] = new RibbonAction.Toggle([nameof(vm.IsOrthoEnabled)], () => vm.IsOrthoEnabled, v => vm.IsOrthoEnabled = v),
        };
        return (owner, spec) =>
            shell.TryGetValue(spec.Id, out var own) ? own
            : spec.State is { } state ? states.GetValueOrDefault(state)
            : spec.CommandName is { Length: > 0 } line
                ? ToggleOf(owner, spec, vm) is { } pressed
                    ? new RibbonAction.Pressed(new RelayCommand(() => vm.CommandLine.Invoke(line)), CommandLineViewModel.SplitFirstToken(line).Token, pressed)
                    : new RibbonAction.Command(new RelayCommand(() => vm.CommandLine.Invoke(line)), CommandLineViewModel.SplitFirstToken(line).Token, line.Trim())
            : spec.Kind == RibbonItemKind.Combo && ChoicesOf(owner, spec, vm) is { } choices ? new RibbonAction.Source(choices)
            : null;
    }

    /// <summary>A contributed combo's source (<see cref="IRibbonContribution.Choices"/>), behind the fault barrier: a
    /// source that throws is reported and shows the spec's sample value, never breaking the ribbon.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "Fault barrier around module and plugin ribbon code.")]
    private static GuardedChoices? ChoicesOf(IRibbonContribution owner, RibbonItemSpec spec, MainWindowViewModel vm)
    {
        try
        {
            return owner.Choices(spec.Id, vm.Host) is { } source ? new GuardedChoices(source, spec, message => vm.CommandLine.Report(message, MessageSeverity.Error)) : null;
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            vm.CommandLine.Report($"{spec.Id}: {ex.Message}", MessageSeverity.Error);
            return null;
        }
    }

    /// <summary>A contributed item's pressed look (<see cref="IRibbonContribution.Toggle"/>), behind the fault barrier.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "Fault barrier around module and plugin ribbon code.")]
    private static GuardedToggle? ToggleOf(IRibbonContribution owner, RibbonItemSpec spec, MainWindowViewModel vm)
    {
        try
        {
            return owner.Toggle(spec.Id, vm.Host) is { } source ? new GuardedToggle(source, spec, message => vm.CommandLine.Report(message, MessageSeverity.Error)) : null;
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            vm.CommandLine.Report($"{spec.Id}: {ex.Message}", MessageSeverity.Error);
            return null;
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "Fault barrier around module and plugin ribbon code.")]
    private sealed class GuardedToggle : IRibbonToggle
    {
        private readonly IRibbonToggle _inner;
        private readonly RibbonItemSpec _spec;
        private readonly Action<string> _report;

        public GuardedToggle(IRibbonToggle inner, RibbonItemSpec spec, Action<string> report)
        {
            _inner = inner;
            _spec = spec;
            _report = report;
            inner.Changed += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
        }

        public event EventHandler? Changed;

        public bool IsOn
        {
            get
            {
                try
                {
                    return _inner.IsOn;
                }
                catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
                {
                    _report($"{_spec.Id}: {ex.Message}");
                    return false;
                }
            }
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "Fault barrier around module and plugin ribbon code.")]
    private sealed class GuardedChoices : IRibbonChoices
    {
        private readonly IRibbonChoices _inner;
        private readonly RibbonItemSpec _spec;
        private readonly Action<string> _report;

        public GuardedChoices(IRibbonChoices inner, RibbonItemSpec spec, Action<string> report)
        {
            _inner = inner;
            _spec = spec;
            _report = report;
            inner.Changed += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
        }

        public event EventHandler? Changed;

        public string Current => Guard(() => _inner.Current, _spec.Value ?? string.Empty);

        public IReadOnlyList<string> Options => Guard(() => _inner.Options, []);

        public uint? ColourOf(string choice) => Guard(() => _inner.ColourOf(choice), null);

        public void Choose(string choice) => Guard(() =>
        {
            _inner.Choose(choice);
            return true;
        }, false);

        private T Guard<T>(Func<T> read, T fallback)
        {
            try
            {
                return read();
            }
            catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
            {
                _report($"{_spec.Id}: {ex.Message}");
                return fallback;
            }
        }
    }

    /// <summary>The shell's own items, by id (they run shell actions, not typed commands).</summary>
    internal static IReadOnlyDictionary<string, RibbonAction> ShellActions(MainWindowViewModel vm)
    {
        RibbonAction Do(Action action) => new RibbonAction.Command(new RelayCommand(action));
        RibbonAction Toggle(string property, Func<bool> get, Action<bool> set) => new RibbonAction.Toggle([property], get, set);

        return new Dictionary<string, RibbonAction>(StringComparer.Ordinal)
        {
            // Help (SH-17): the sheets are created after the ribbon, so they are looked up when clicked.
            ["SH-HELP-02"] = Do(() => vm.Help.ShowShortcutsCommand.Execute(null)),
            ["SH-HELP-03"] = Do(() => vm.Help.ShowCommandsCommand.Execute(null)),
            ["SH-HELP-04"] = Do(() => vm.Help.ShowAboutCommand.Execute(null)),
            ["SH-HELP-05"] = Do(() => vm.ShowWelcomePageCommand.Execute(null)),

            // View (the shared shell groups at the end of the workspace's View tab)
            ["SH-VIEW-01"] = Toggle(nameof(vm.IsProjectPaneVisible), () => vm.IsProjectPaneVisible, v => vm.IsProjectPaneVisible = v),
            ["SH-VIEW-02"] = Toggle(nameof(vm.IsPropertiesPaneVisible), () => vm.IsPropertiesPaneVisible, v => vm.IsPropertiesPaneVisible = v),
            ["SH-VIEW-03"] = new RibbonAction.Toggle([nameof(vm.Output)], () => vm.Output.IsOpen, v => vm.Output.IsOpen = v),
            ["SH-VIEW-05"] = Toggle(nameof(vm.IsFocusMode), () => vm.IsFocusMode, v => vm.IsFocusMode = v),
            ["SH-VIEW-06"] = Toggle(nameof(vm.IsFullScreen), () => vm.IsFullScreen, v => vm.IsFullScreen = v),
            ["SH-VIEW-07"] = Do(() => vm.ResetLayoutCommand.Execute(null)),
            ["SH-VIEW-08"] = new RibbonAction.Choice(
                [nameof(vm.Theme)],
                () => vm.Theme switch
                {
                    Settings.AppTheme.Light => Localization.Strings.MenuViewThemeLight,
                    Settings.AppTheme.Dark => Localization.Strings.MenuViewThemeDark,
                    _ => Localization.Strings.MenuViewThemeSystem,
                },
                [
                    new RibbonChoice(Localization.Strings.MenuViewThemeSystem, vm.SetThemeSystemCommand),
                    new RibbonChoice(Localization.Strings.MenuViewThemeLight, vm.SetThemeLightCommand),
                    new RibbonChoice(Localization.Strings.MenuViewThemeDark, vm.SetThemeDarkCommand),
                ]),
            ["SH-VIEW-09"] = new RibbonAction.Choice(
                [nameof(vm.Language)],
                () => vm.Language == "vi" ? Localization.Strings.LanguageNameVietnamese : Localization.Strings.LanguageNameEnglish,
                [
                    new RibbonChoice(Localization.Strings.LanguageNameEnglish, vm.SetLanguageEnglishCommand),
                    new RibbonChoice(Localization.Strings.LanguageNameVietnamese, vm.SetLanguageVietnameseCommand),
                ]),
        };
    }
}
