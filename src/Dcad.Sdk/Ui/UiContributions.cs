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

    /// <summary>A command that can run while another one waits for input, from a button or a key (NEXTPAGE: the page
    /// changes and the waiting command stays). It must finish at once when started that way; if it asks for input
    /// instead, it takes over like any other command. Typed text still answers the waiting command.</summary>
    bool IsTransparent => false;

    /// <summary>Runs the command; <paramref name="arguments"/> is the text typed after the name or at the prompt. Returns feedback for the command line, or null.</summary>
    string? Execute(IUiHost host, string arguments) => null;

    /// <summary>Starts one run of the command, each time it is typed or picked. The default asks <see cref="Prompt"/>
    /// and runs <see cref="Execute"/> once.</summary>
    ICommandSession CreateSession(IUiHost host) => new PromptedCommandSession(this, host);
}

/// <summary>A document type shown as a tab (sheet, devices grid, wire list, a plugin's diagram...).</summary>
public interface IViewContribution
{
    string Id { get; }

    string Title { get; }

    /// <summary>Single-instance views open from the View menu and take a null key; per-item views (one tab per sheet) are opened by the host with the item's key.</summary>
    bool IsPerItem { get; }

    /// <summary>Opened when the app starts (e.g. the Devices grid).</summary>
    bool OpenOnStart { get; }

    /// <summary>Creates the tab's content once per open tab. Content that is <see cref="IDisposable"/> is disposed when
    /// its tab closes - release subscriptions to the host or the document store there; its data context is not
    /// disposed, so a view given a view model of its own disposes it in its own <c>Dispose</c>.</summary>
    object CreateContent(IUiHost host, string? key);
}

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

/// <summary>An editor shown in the Properties panel below the built-in fields, for selections it applies to.</summary>
public interface IPropertyEditorContribution
{
    string Id { get; }

    string Title { get; }

    bool AppliesTo(IUiSelection selection);

    /// <summary>Created each time the selection changes to one this editor applies to.</summary>
    object CreateContent(IUiHost host);
}
