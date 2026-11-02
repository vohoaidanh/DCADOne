// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>What a page editor tells the Output panel: a rejected command is an error, a tool used wrongly a warning.</summary>
public readonly record struct EditorMessage(string Text, MessageSeverity Severity);
