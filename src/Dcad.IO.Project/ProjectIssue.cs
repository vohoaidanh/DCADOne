// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.IO.Project;

/// <summary>Something the user should know about a loaded project; loading still succeeded.</summary>
/// <param name="Severity">How serious the issue is.</param>
/// <param name="Code">Stable machine-readable code.</param>
/// <param name="Message">English description.</param>
/// <param name="Subject">Entity or file concerned (<c>device:…</c>, <c>sheets/x.json</c>, a plugin id).</param>
public sealed record ProjectIssue(ProjectIssueSeverity Severity, string Code, string Message, string? Subject = null)
{
    public override string ToString() => $"{Severity} {Code} {Subject}: {Message}";
}
