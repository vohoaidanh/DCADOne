// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Commands;

/// <summary>What the command line's schematic commands act on: the shell's active sheet and its dialogs (implemented by <see cref="MainWindowViewModel"/>).</summary>
public interface ISchematicHost
{
    /// <summary>The sheet tab the user is working in, or null when no sheet is open.</summary>
    SheetEditorViewModel? ActiveSheet { get; }

    void NewDevice();

    void NewSheet();

    /// <summary>NEXTPAGE (+1) / PREVPAGE (-1): the next / previous page by number, opening its tab.</summary>
    void StepSheet(int offset);

    /// <summary>Runs DRC on the open project and shows the issue list; returns the summary line.</summary>
    string RunDrc();

    /// <summary>OFFSHEET + Enter: breaks the wire being drawn on the active sheet; it completes on the next sheet activated. False when no wire is being drawn.</summary>
    bool BeginPendingWire();

    /// <summary>OFFSHEET + L: shows the pin list; <paramref name="picked"/> runs with the chosen pin (not when cancelled).</summary>
    void PickPin(Action<PinRef> picked);
}
