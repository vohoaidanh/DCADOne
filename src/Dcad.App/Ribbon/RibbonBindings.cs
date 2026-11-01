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
    public static IReadOnlySet<string> States { get; } = new HashSet<string>(StringComparer.Ordinal) { "grid", "snap", "ortho" };

    public static Func<RibbonItemSpec, RibbonAction?> For(MainWindowViewModel vm)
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
            ["grid"] = new RibbonAction.Toggle([nameof(vm.IsGridEnabled)], () => vm.IsGridEnabled, v => vm.IsGridEnabled = v),
            ["snap"] = new RibbonAction.Toggle([nameof(vm.IsSnapEnabled)], () => vm.IsSnapEnabled, v => vm.IsSnapEnabled = v),
            ["ortho"] = new RibbonAction.Toggle([nameof(vm.IsOrthoEnabled)], () => vm.IsOrthoEnabled, v => vm.IsOrthoEnabled = v),
        };
        return spec =>
            shell.TryGetValue(spec.Id, out var own) ? own
            : spec.State is { } state ? states.GetValueOrDefault(state)
            : spec.CommandName is { Length: > 0 } line
                ? new RibbonAction.Command(new RelayCommand(() => vm.CommandLine.Invoke(line)), CommandLineViewModel.SplitFirstToken(line).Token)
                : null;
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
