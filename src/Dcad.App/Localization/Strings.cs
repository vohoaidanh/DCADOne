// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Resources;

namespace Dcad.App.Localization;

/// <summary>
/// Thin wrapper over the embedded <c>Resources/Strings.resx</c> (en, neutral) and
/// <c>Strings.vi.resx</c> (vi satellite) resources, bindable from XAML via <c>x:Static</c>.
/// Reads <see cref="CultureInfo.CurrentUICulture"/>, set once at startup from
/// <see cref="Settings.AppSettings.Language"/> (M5-T2: language switch applies on restart).
/// </summary>
public static class Strings
{
    private static readonly ResourceManager Resources = new("Dcad.App.Resources.Strings", typeof(Strings).Assembly);

    public static string MenuFile => Get(nameof(MenuFile));

    public static string MenuFileNewProject => Get(nameof(MenuFileNewProject));

    public static string MenuFileOpen => Get(nameof(MenuFileOpen));

    public static string MenuFileSave => Get(nameof(MenuFileSave));

    public static string MenuFileSaveAs => Get(nameof(MenuFileSaveAs));

    public static string MenuFileRecent => Get(nameof(MenuFileRecent));

    public static string MenuFileRecentEmpty => Get(nameof(MenuFileRecentEmpty));

    public static string MenuExit => Get(nameof(MenuExit));

    public static string MenuEdit => Get(nameof(MenuEdit));

    public static string MenuEditUndo => Get(nameof(MenuEditUndo));

    public static string MenuEditRedo => Get(nameof(MenuEditRedo));

    public static string MenuView => Get(nameof(MenuView));

    public static string MenuHelp => Get(nameof(MenuHelp));

    public static string MenuViewTheme => Get(nameof(MenuViewTheme));

    public static string MenuViewThemeLight => Get(nameof(MenuViewThemeLight));

    public static string MenuViewThemeDark => Get(nameof(MenuViewThemeDark));

    public static string MenuViewThemeSystem => Get(nameof(MenuViewThemeSystem));

    public static string MenuViewLanguage => Get(nameof(MenuViewLanguage));

    public static string MenuViewLanguageEnglish => Get(nameof(MenuViewLanguageEnglish));

    public static string MenuViewLanguageVietnamese => Get(nameof(MenuViewLanguageVietnamese));

    public static string MenuViewPanels => Get(nameof(MenuViewPanels));

    public static string MenuViewPanelsProject => Get(nameof(MenuViewPanelsProject));

    public static string MenuViewPanelsProperties => Get(nameof(MenuViewPanelsProperties));

    public static string MenuViewPanelsMessages => Get(nameof(MenuViewPanelsMessages));

    public static string MenuViewPanelsCommand => Get(nameof(MenuViewPanelsCommand));

    public static string PanelProjectTitle => Get(nameof(PanelProjectTitle));

    public static string PanelProjectBody => Get(nameof(PanelProjectBody));

    public static string PanelPropertiesTitle => Get(nameof(PanelPropertiesTitle));

    public static string PanelPropertiesBody => Get(nameof(PanelPropertiesBody));

    public static string PanelMessagesTitle => Get(nameof(PanelMessagesTitle));

    public static string PanelMessagesBody => Get(nameof(PanelMessagesBody));

    public static string PanelCommandTitle => Get(nameof(PanelCommandTitle));

    public static string PanelCommandBody => Get(nameof(PanelCommandBody));

    public static string DocumentWelcomeTitle => Get(nameof(DocumentWelcomeTitle));

    public static string DocumentWelcomeBody => Get(nameof(DocumentWelcomeBody));

    public static string DocumentDevicesTitle => Get(nameof(DocumentDevicesTitle));

    public static string StatusReady => Get(nameof(StatusReady));

    public static string StatusGrid => Get(nameof(StatusGrid));

    public static string StatusSnap => Get(nameof(StatusSnap));

    public static string StatusOrtho => Get(nameof(StatusOrtho));

    public static string StatusZoom => Get(nameof(StatusZoom));

    public static string StatusLanguageRestartNotice => Get(nameof(StatusLanguageRestartNotice));

    public static string UnsavedChangesTitle => Get(nameof(UnsavedChangesTitle));

    public static string UnsavedChangesMessage => Get(nameof(UnsavedChangesMessage));

    public static string UnsavedChangesSave => Get(nameof(UnsavedChangesSave));

    public static string UnsavedChangesDiscard => Get(nameof(UnsavedChangesDiscard));

    public static string UnsavedChangesCancel => Get(nameof(UnsavedChangesCancel));

    private static string Get(string key) => Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;
}
