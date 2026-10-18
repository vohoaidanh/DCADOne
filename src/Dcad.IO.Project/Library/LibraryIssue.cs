// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.IO.Project.Library;

/// <summary>A problem found while loading libraries; the affected part or library is skipped, others still load.</summary>
/// <param name="Code">Stable machine-readable code.</param>
/// <param name="Message">English description.</param>
/// <param name="File">File or folder concerned.</param>
public sealed record LibraryIssue(string Code, string Message, string? File)
{
    public override string ToString() => $"{Code} {File}: {Message}";
}
