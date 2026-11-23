// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Sdk.Ui;

// UI contribution points (docs/15-extensibility.md section 2, M5-T13). The SDK stays UI-framework neutral: content is
// returned as an object that the host places in its UI - in the desktop app an Avalonia control (a plugin with
// desktop UI references Avalonia itself) - and is created lazily, when the view/panel/page is first shown.

/// <summary>
/// A command for the command line (and optionally the Tools menu), docs/07-ui-ux.md section 4. A one-step command
/// implements <see cref="Execute"/> (after an optional <see cref="Prompt"/>); a command that asks several questions
/// (pick a pin, then confirm...) implements <see cref="CreateSession"/> instead.
/// </summary>
public interface ICommandContribution
{
    /// <summary>Upper-case command name, e.g. "HELLO"; names and aliases are unique across the app.</summary>
    string Name { get; }

    IReadOnlyList<string> Aliases { get; }

    /// <summary>Asked when the command is started without arguments; null = run at once with no arguments.</summary>
    string? Prompt => null;

    /// <summary>A Tools menu item running the command; null = command line only.</summary>
    string? MenuHeader => null;

    /// <summary>Id of the workspace the command can be typed in (docs/ui SH-25), or null for every workspace. A
    /// workspace-scoped name or alias may be reused by another workspace, never by a global command.</summary>
    string? Scope => null;

    /// <summary>One letter that runs the command at once when typed on a drawing, with no Enter (CR-05). Resolved like an
    /// alias, in the active workspace first: two commands of one workspace may not share a letter. Null = none.</summary>
    string? Hotkey => null;

    /// <summary>A command that can run while another one waits for input, from a button or a key (NEXTPAGE: the page
    /// changes and the waiting command stays). It must finish at once when started that way; if it asks for input
    /// instead, it takes over like any other command. Typed text still answers the waiting command.</summary>
    bool IsTransparent => false;

    /// <summary>Runs the command; <paramref name="arguments"/> is the text typed after the name or at the prompt. Returns feedback for the command line, or null.</summary>
    string? Execute(IUiHost host, string arguments) => null;

    /// <summary>CR-30: the values the command's argument or question takes that the project already has (device tags, signal
    /// names, pages), offered in a list to pick from instead of typing them; the user may still type another. Asked each
    /// time the list shows; empty = nothing to offer.</summary>
    IReadOnlyList<CommandValue> Values(IUiHost host) => [];

    /// <summary>Starts one run of the command, each time it is typed or picked. The default asks <see cref="Prompt"/>
    /// and runs <see cref="Execute"/> once.</summary>
    ICommandSession CreateSession(IUiHost host) => new PromptedCommandSession(this, host);
}

/// <summary>CR-30: one value offered for a command's argument or question - what is typed (<see cref="Value"/>, "GND1")
/// and what it is (<see cref="Detail"/>, "Chassis ground, 3 symbols").</summary>
public sealed record CommandValue(string Value, string? Detail = null);

public enum PanelPlacement
{
    Left,
    Right,
    Bottom,
}

/// <summary>A dock panel (tool window), added beside the built-in panels at <see cref="Placement"/>.</summary>
public interface IPanelContribution
{
    string Id { get; }

    string Title { get; }

    PanelPlacement Placement { get; }

    object CreateContent(IUiHost host);
}

/// <summary>
/// A page of the Settings dialog (docs/ui SH-21), listed on the dialog's left. A change applies at once where it can;
/// otherwise the page says when it does ("applies at restart / to new pages").
/// </summary>
public interface ISettingsPage
{
    string Id { get; }

    string Title { get; }

    /// <summary>CR-25: what the page sets - the application (kept for every project) or the open project (saved in it); the
    /// Settings dialog lists them in two groups.</summary>
    SettingsScope Scope => SettingsScope.Application;

    /// <summary>CR-25: words the Settings search finds the page by, besides its title (its settings' labels).</summary>
    IReadOnlyList<string> SearchTerms(IUiHost host) => [];

    /// <summary>Creates the page's content each time the dialog shows it, and again after a reset so it shows the
    /// defaults. Content that is <see cref="IDisposable"/> is disposed when it is replaced or the dialog closes.</summary>
    object CreateContent(IUiHost host);

    /// <summary>Whether <see cref="Reset"/> does anything: <i>Reset this page</i> is enabled for it and <i>Reset all</i>
    /// includes it.</summary>
    bool CanReset => false;

    /// <summary>Puts this page's settings back to their defaults and saves them. A failure is reported and leaves the
    /// other pages' reset to run.</summary>
    void Reset(IUiHost host)
    {
    }
}

/// <summary>CR-25: what a settings page sets.</summary>
public enum SettingsScope
{
    /// <summary>The application: kept for every project.</summary>
    Application,

    /// <summary>The open project: saved in its file.</summary>
    Project,
}

/// <summary>An editor shown in the Properties panel below the built-in fields, for selections it applies to.</summary>
public interface IPropertyEditorContribution
{
    string Id { get; }

    string Title { get; }

    bool AppliesTo(IUiSelection selection);

    /// <summary>Created each time the selection changes to one this editor applies to.</summary>
    object CreateContent(IUiHost host);
}
