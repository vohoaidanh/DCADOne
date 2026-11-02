// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Sdk.Ui;

/// <summary>How a line of the Output panel reads (SH-12: info grey, success green, warning orange, error red). An error
/// also opens the panel.</summary>
public enum MessageSeverity
{
    Info,
    Success,
    Warning,
    Error,
}
