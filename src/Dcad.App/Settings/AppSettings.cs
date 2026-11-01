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

    public bool ShowProjectPane { get; init; } = true;

    public bool ShowPropertiesPane { get; init; } = true;

    /// <summary>Output panel open (about 140 px) instead of its one-line collapsed state (docs/ui SH-12, default collapsed).</summary>
    public bool OutputOpen { get; init; }

    public bool GridEnabled { get; init; } = true;

    public bool SnapEnabled { get; init; } = true;

    public bool OrthoEnabled { get; init; }

    /// <summary>Minutes between autosaves of unsaved changes to the project's .autosave/ folder; 0 turns autosave off (docs/07-ui-ux.md section 9).</summary>
    public int AutosaveMinutes { get; init; } = 5;

    /// <summary>Undo steps kept per open project (docs/07-ui-ux.md section 9).</summary>
    public int UndoLimit { get; init; } = 200;

    /// <summary>Opened project folders, most recent first, capped at <see cref="ProjectSessionViewModel.MaxRecentProjects"/>.</summary>
    public IReadOnlyList<string> RecentProjects { get; init; } = [];

    /// <summary>The last size and position of each resizable dialog, by dialog type (docs/ui SH-20).</summary>
    public IReadOnlyDictionary<string, DialogBounds> Dialogs { get; init; } = NoDialogs;

    /// <summary>The one empty <see cref="Dialogs"/>, shared so default settings stay equal to each other.</summary>
    internal static IReadOnlyDictionary<string, DialogBounds> NoDialogs { get; } = System.Collections.Immutable.ImmutableDictionary.Create<string, DialogBounds>(StringComparer.Ordinal);
}

/// <summary>A dialog's last position (screen pixels) and client size (logical pixels).</summary>
public sealed record DialogBounds(int X, int Y, double Width, double Height);
