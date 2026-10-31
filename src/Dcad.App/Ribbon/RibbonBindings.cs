// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.Input;
using Dcad.App.ViewModels;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Wires;

namespace Dcad.App.Ribbon;

/// <summary>
/// Which ribbon items already do something (plan step U2.A): each binds a spec item id to an existing M5
/// command, so the ribbon runs exactly what the menu and the command line ran before. Typed commands go
/// through <see cref="CommandLineViewModel.Invoke"/> (same path as typing them). Items not listed here are
/// shown disabled with their plan step; a step that delivers an item adds its binding here.
/// </summary>
internal static class RibbonBindings
{
    public static IReadOnlyDictionary<string, RibbonAction> For(MainWindowViewModel vm)
    {
        RibbonAction Typed(string command) =>
            new RibbonAction.Command(new RelayCommand(() => vm.CommandLine.Invoke(command)), command.Split(' ')[0]);
        RibbonAction Run(System.Windows.Input.ICommand command) => new RibbonAction.Command(command);
        RibbonAction Do(Action action) => new RibbonAction.Command(new RelayCommand(action));
        RibbonAction Toggle(string property, Func<bool> get, Action<bool> set) => new RibbonAction.Toggle([property], get, set);

        var showProperties = Run(vm.ShowPropertiesCommand);

        return new Dictionary<string, RibbonAction>(StringComparer.Ordinal)
        {
            // Home
            ["SR-HOME-05"] = Typed("SELECT"),
            ["SR-HOME-09"] = Typed("MOVE"),
            ["SR-HOME-10"] = Typed("ROTATE"),
            ["SR-HOME-11"] = Typed("MIRROR"),
            ["SR-HOME-13"] = Run(vm.DeleteSelectionCommand),
            ["SR-HOME-14"] = showProperties,
            ["SR-HOME-17"] = Toggle(nameof(vm.IsGridEnabled), () => vm.IsGridEnabled, v => vm.IsGridEnabled = v),
            ["SR-HOME-18"] = Toggle(nameof(vm.IsSnapEnabled), () => vm.IsSnapEnabled, v => vm.IsSnapEnabled = v),
            ["SR-HOME-19"] = Toggle(nameof(vm.IsOrthoEnabled), () => vm.IsOrthoEnabled, v => vm.IsOrthoEnabled = v),

            // Insert
            ["SR-INS-01"] = Typed("PLACEDEVICE"),
            ["SR-INS-02"] = Run(vm.NewDeviceCommand),
            ["SR-INS-05"] = Typed("WIRE"),
            ["SR-INS-06"] = Typed("SPLICE"),
            ["SR-INS-08"] = Typed("OFFSHEET"),
            ["SR-INS-09"] = Typed("LABEL"),
            ["SR-INS-10"] = Typed("TEXT"),
            ["SR-INS-16"] = Run(vm.NewSheetCommand),

            // Wiring
            ["SR-WIRE-01"] = Typed("WIRE"),
            ["SR-WIRE-02"] = Typed("OFFSHEET"),

            // Page
            ["SR-PAGE-01"] = Run(vm.NewSheetCommand),
            // The typed commands, through the shell's page keys (which keep a waiting command alive).
            ["SR-PAGE-05"] = new RibbonAction.Command(vm.PreviousSheetCommand, "PREVPAGE"),
            ["SR-PAGE-06"] = new RibbonAction.Command(vm.NextSheetCommand, "NEXTPAGE"),

            // Devices
            ["SR-DEV-01"] = showProperties,
            ["SR-DEV-08"] = Do(() => vm.OpenView(DevicesDocumentKind.KindId)),
            ["SR-DEV-09"] = Do(() => vm.OpenView(WiresDocumentKind.KindId)),

            // Check
            ["SR-CHECK-01"] = Typed("DRC"),

            // Help (SH-17): the sheets are created after the ribbon, so they are looked up when clicked.
            ["SH-HELP-02"] = Do(() => vm.Help.ShowShortcutsCommand.Execute(null)),
            ["SH-HELP-03"] = Do(() => vm.Help.ShowCommandsCommand.Execute(null)),
            ["SH-HELP-04"] = Do(() => vm.Help.ShowAboutCommand.Execute(null)),

            // Contextual tabs (SH-06): Symbol Tools acts on the selected symbols.
            ["SR-SYM-01"] = Typed("ROTATE"),
            ["SR-SYM-02"] = Typed("MIRROR"),
            ["SR-SYM-08"] = showProperties,

            // View (workspace groups, then the shared shell groups)
            ["SR-VIEW-02"] = Typed("ZOOM E"),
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
