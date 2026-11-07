// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>Project metadata: core fields and open-ended properties (CORE-A7, PR-02).</summary>
public sealed record ProjectMeta
{
    public required string Name { get; init; }

    public string Description { get; init; } = string.Empty;

    public string Author { get; init; } = string.Empty;

    public DateTimeOffset CreatedAt { get; init; }

    public ValueDictionary<string, string> Properties { get; init; } = ValueDictionary<string, string>.Empty;

    public int FormatVersion { get; init; } = ProjectDocument.CurrentFormatVersion;
}
