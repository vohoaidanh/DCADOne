// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.App.Settings;

/// <summary>
/// Persisted shell preferences (M5-T2): theme, language (applies on next start), which dock panels
/// are open, and the status-bar toggle states. Not the project file format — see docs/05-file-format.md
/// for that; this is UI-shell state local to the user's machine.
/// </summary>
public sealed record AppSettings
{
    public AppTheme Theme { get; init; } = AppTheme.System;

    public string Language { get; init; } = "en";

    /// <summary>The left column (navigators, SH-08) docked rather than collapsed to its icon strip.</summary>
    public bool ShowProjectPane { get; init; } = true;

    /// <summary>The right column (Properties, SH-09, CR-10) docked rather than collapsed to its strip.</summary>
    public bool ShowPropertiesPane { get; init; } = true;

    /// <summary>Output panel open (about 140 px) instead of its one-line collapsed state (docs/ui SH-12, default collapsed).</summary>
    public bool OutputOpen { get; init; }

    /// <summary>Output pinned: it stays open when the drawing is clicked (SH-12).</summary>
    public bool OutputPinned { get; init; }

    public bool GridEnabled { get; init; } = true;

    public bool SnapEnabled { get; init; } = true;

    public bool OrthoEnabled { get; init; }

    /// <summary>The grid is drawn on the paper (SR-VIEW-10); snapping to it is <see cref="GridEnabled"/>.</summary>
    public bool ShowGrid { get; init; } = true;

    /// <summary>DRC issue markers shown on canvas items (SR-CHECK-03, SR-VIEW-11).</summary>
    public bool ShowMarkers { get; init; } = true;

    /// <summary>ST-02 *Interface size*, in percent (90 to 150, step 10).</summary>
    public int UiScale { get; init; } = 100;

    /// <summary>ST-03 (D-105: the shell's) *Prompt near the cursor*: a running command's prompt follows the pointer.</summary>
    public bool PromptNearCursor { get; init; } = true;

    /// <summary>Minutes between autosaves of unsaved changes to the project's .autosave/ folder; 0 turns autosave off (docs/07-ui-ux.md section 9).</summary>
    public int AutosaveMinutes { get; init; } = 5;

    /// <summary>Undo steps kept per open project (docs/07-ui-ux.md section 9).</summary>
    public int UndoLimit { get; init; } = 200;

    /// <summary>CR-05: false (the default), a letter typed on a drawing runs its shortcut (W wire, R rotate...); true, it
    /// opens the command input as in a CAD program and the shortcuts are off.</summary>
    public bool CadCommandTyping { get; init; }

    /// <summary>CR-20 (owner, 2026-11-20): true, a command's question is typed in the input by the pointer and / opens it; false
    /// (the default for now), the question is asked in a dialog and every command starts from its button.
    /// <see cref="CadCommandTyping"/> on keeps the input as well.</summary>
    public bool CommandLine { get; init; }

    /// <summary>Opened project folders, most recent first, capped at <see cref="ProjectSessionViewModel.MaxRecentProjects"/>.</summary>
    public IReadOnlyList<string> RecentProjects { get; init; } = [];

    /// <summary>
    /// LB-01: the user's library sources, highest priority first (the bundled library is always last and not listed).
    /// Null until the first start has made <i>My library</i>.
    /// </summary>
    public IReadOnlyList<LibrarySourceSetting>? LibrarySources { get; init; }

    /// <summary>CR-23, CR-24: what a new project starts with (a company's locations and units); null = the built-in defaults.</summary>
    public NewProjectSetting? NewProject { get; init; }

    /// <summary>Ribbon collapsed to its tab row (SH-05, Ctrl+F1), kept across restarts (SH-18).</summary>
    public bool RibbonCollapsed { get; init; }

    /// <summary>Width of the left column in logical pixels (SH-08).</summary>
    public double LeftColumnWidth { get; init; } = DefaultLeftColumnWidth;

    /// <summary>Width of the right column (Properties) in logical pixels (SH-09, CR-10).</summary>
    public double RightColumnWidth { get; init; } = DefaultRightColumnWidth;

    /// <summary>Id of the left column's selected tab, or null for the first.</summary>
    public string? ActiveNavigationTab { get; init; }

    /// <summary>The main window's last normal (not maximized) bounds, or null to let the OS place it.</summary>
    public DialogBounds? MainWindow { get; init; }

    public bool MainWindowMaximized { get; init; }

    /// <summary>The document tabs open in each recent project and the one in front, by project folder (SH-18).</summary>
    public IReadOnlyDictionary<string, ProjectTabSet> ProjectTabs { get; init; } = NoProjectTabs;

    public const double DefaultLeftColumnWidth = 320;

    public const double MinLeftColumnWidth = 200;
    public const double MaxLeftColumnWidth = 480;

    public const double DefaultRightColumnWidth = 340;

    public const double MinRightColumnWidth = 240;
    public const double MaxRightColumnWidth = 480;

    internal static IReadOnlyDictionary<string, ProjectTabSet> NoProjectTabs { get; } =
        System.Collections.Immutable.ImmutableDictionary.Create<string, ProjectTabSet>(StringComparer.OrdinalIgnoreCase);

    /// <summary>The last size and position of each resizable dialog, by dialog type (docs/ui SH-20).</summary>
    public IReadOnlyDictionary<string, DialogBounds> Dialogs { get; init; } = NoDialogs;

    /// <summary>What modules and plugins keep between runs (D-71, <c>IUiHost.Settings</c>), by their own keys.</summary>
    public IReadOnlyDictionary<string, string> Modules { get; init; } = NoModules;

    internal static IReadOnlyDictionary<string, string> NoModules { get; } = System.Collections.Immutable.ImmutableDictionary.Create<string, string>(StringComparer.Ordinal);

    /// <summary>The one empty <see cref="Dialogs"/>, shared so default settings stay equal to each other.</summary>
    internal static IReadOnlyDictionary<string, DialogBounds> NoDialogs { get; } = System.Collections.Immutable.ImmutableDictionary.Create<string, DialogBounds>(StringComparer.Ordinal);
}

/// <summary>The document tabs a project had open, in tab order, and the one in front.</summary>
public sealed record ProjectTabSet(IReadOnlyList<OpenDocument> Documents, OpenDocument? Active);

/// <summary>An open document tab: its document kind, item key (null for a single-instance kind) and what its kind wants
/// remembered of its view (a page's zoom and centre, docs/ui CV-14).</summary>
public sealed record OpenDocument(string Kind, string? Key, string? View = null);

/// <summary>A dialog's last position (screen pixels) and client size (logical pixels).</summary>
public sealed record DialogBounds(int X, int Y, double Width, double Height);

/// <summary>CR-23, CR-24: a new project's defaults as the settings file keeps them (<see cref="Dcad.Core.Model.NewProjectDefaults"/>).</summary>
public sealed record NewProjectSetting(IReadOnlyList<LocationSetting>? Locations = null, IReadOnlyDictionary<string, string>? Units = null, Dcad.Core.Model.WireSizeDisplay? WireSize = null, string? PlotFrame = null)
{
    public Dcad.Core.Model.NewProjectDefaults ToDefaults() => new()
    {
        Locations = Locations is null ? null : Dcad.Core.Collections.ValueList.From(Locations.Where(l => l is { Code.Length: > 0 }).Select(l => new Dcad.Core.Model.Location(l.Code, l.Name ?? string.Empty))),
        Units = Units is null ? null : Dcad.Core.Collections.ValueDictionary.Create(Units),
        WireSizeDisplay = WireSize,
        PlotFrameId = string.IsNullOrWhiteSpace(PlotFrame) ? null : PlotFrame,
    };

    public static NewProjectSetting? Of(Dcad.Core.Model.NewProjectDefaults defaults)
    {
        ArgumentNullException.ThrowIfNull(defaults);
        return defaults == Dcad.Core.Model.NewProjectDefaults.BuiltIn
            ? null
            : new NewProjectSetting(
                defaults.Locations?.Select(l => new LocationSetting(l.Code, l.Name)).ToList(),
                defaults.Units?.ToDictionary(u => u.Key, u => u.Value),
                defaults.WireSizeDisplay,
                defaults.PlotFrameId);
    }
}

/// <summary>One location of <see cref="NewProjectSetting"/>.</summary>
public sealed record LocationSetting(string Code, string? Name);

/// <summary>LB-01: one user library source - its folder and the user's switches.</summary>
public sealed record LibrarySourceSetting(string Path, bool Enabled = true, bool ReadOnly = false);
