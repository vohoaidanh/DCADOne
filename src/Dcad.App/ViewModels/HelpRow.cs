// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.App.ViewModels;

/// <summary>One row of a Help sheet (SH-17): a group, the keys or command, and what it does.</summary>
public sealed record HelpRow(string Group, string Keys, string Label)
{
    /// <summary>Lower-case text the sheet's filter searches.</summary>
    public string SearchText { get; } = $"{Group} {Keys} {Label}".ToLowerInvariant();
}
