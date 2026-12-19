// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Sdk.Ui;

namespace Dcad.App.Commands;

/// <summary>What the shell's own typed commands act on (implemented by the main window's view model); the schematic
/// commands are the Schematic module's.</summary>
public interface IShellCommands
{
    /// <summary>Runs DRC on the open project and shows the issue list; returns the summary line and how it reads in Output.</summary>
    (string Summary, MessageSeverity Severity) RunDrc();

    /// <summary>PROPERTIES (Ctrl+E): shows the Properties of the selection.</summary>
    void ShowProperties();

    /// <summary>EXPORTPDF (RP-01) or PRINT (RP-02, Ctrl+P): the Export PDF dialog over the open project's pages; never
    /// throws (a failure is reported).</summary>
    Task ExportPdfAsync(bool print);

    /// <summary>EXPORTTABLES (RP-05): the Export tables dialog over the open project; <paramref name="only"/> = a report id
    /// ticks only that table (a table's *Export…*). Never throws (a failure is reported).</summary>
    Task ExportTablesAsync(string? only);

    /// <summary>RELEASE (CR-48): checks the project and shows the Release revision dialog.</summary>
    Task ReleaseAsync();
}
