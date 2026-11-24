// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Windows.Input;

namespace Dcad.App.Ribbon;

/// <summary>What a ribbon item does when it is available: run a command, or show and change an on/off
/// state of the shell. Items without an action are shown disabled with the plan step that delivers them.</summary>
public abstract record RibbonAction
{
    private RibbonAction()
    {
    }

    /// <summary>Runs <paramref name="Run"/> (a view-model command, or the command line for typed commands). A tool
    /// item names its typed command in <paramref name="CommandName"/> so the ribbon shows it pressed while it runs. An item that
    /// runs the command with an option (<c>ZOOM W</c>) gives the whole <paramref name="Line"/>: it is pressed for that tool only, not
    /// for every item of the same command.</summary>
    public sealed record Command(ICommand Run, string? CommandName = null, string? Line = null) : RibbonAction;

    /// <summary>An on/off item: <paramref name="Get"/> / <paramref name="Set"/> read and write the state; the
    /// item refreshes when the state source raises PropertyChanged for one of <paramref name="PropertyNames"/>.</summary>
    public sealed record Toggle(IReadOnlyList<string> PropertyNames, Func<bool> Get, Action<bool> Set) : RibbonAction;

    /// <summary>A combo with fixed options (Theme, Language): the box shows <paramref name="Current"/>, clicking opens
    /// <paramref name="Options"/>; refreshed when the state source changes one of <paramref name="PropertyNames"/>.</summary>
    public sealed record Choice(IReadOnlyList<string> PropertyNames, Func<string> Current, IReadOnlyList<RibbonChoice> Options) : RibbonAction;

    /// <summary>A combo whose value and options a module or plugin supplies (<see cref="Dcad.Sdk.Ui.IRibbonChoices"/>,
    /// already behind the fault barrier); refreshed when it raises Changed.</summary>
    public sealed record Source(Dcad.Sdk.Ui.IRibbonChoices Choices) : RibbonAction;

    /// <summary>A typed command shown pressed while <paramref name="State"/> is on (D-104; already behind the fault
    /// barrier): a click runs the command, which flips the state; refreshed when the state raises Changed.</summary>
    public sealed record Pressed(ICommand Run, string CommandName, Dcad.Sdk.Ui.IRibbonToggle State) : RibbonAction;
}
