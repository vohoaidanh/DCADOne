// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.ViewModels;

namespace Dcad.App.Commands;

/// <summary>What the command line's schematic commands act on: the shell's active sheet and its dialogs (implemented by <see cref="MainWindowViewModel"/>).</summary>
public interface ISchematicHost
{
    /// <summary>The sheet tab the user is working in, or null when no sheet is open.</summary>
    SheetEditorViewModel? ActiveSheet { get; }

    void NewDevice();

    void NewSheet();

    /// <summary>Runs DRC on the open project and shows the issue list; returns the summary line.</summary>
    string RunDrc();
}
