// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json.Nodes;

namespace Dcad.IO.Project.Migrations;

/// <summary>
/// One format upgrade step (docs/05-file-format.md section 4). It edits the parsed files of a project in memory,
/// keyed by relative path; the runner then stamps <c>formatVersion</c> = <see cref="ToVersion"/> on every versioned file.
/// </summary>
public interface IMigration
{
    int FromVersion { get; }

    int ToVersion { get; }

    void Apply(IDictionary<string, JsonNode> files);
}
