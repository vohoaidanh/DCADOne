// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.App.Commands;

/// <summary>What the shell's own typed commands act on (implemented by the main window's view model); the schematic
/// commands are the Schematic module's.</summary>
public interface IShellCommands
{
    /// <summary>NEWDEVICE: the New device dialog.</summary>
    void NewDevice();

    /// <summary>Runs DRC on the open project and shows the issue list; returns the summary line.</summary>
    string RunDrc();

    /// <summary>PROPERTIES (Ctrl+E): shows the Properties of the selection.</summary>
    void ShowProperties();
}
