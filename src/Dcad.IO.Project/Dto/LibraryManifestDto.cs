// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.IO.Project.Dto;

/// <summary><c>library.json</c> at the root of a part library (docs/14-library-sharing.md).</summary>
internal sealed class LibraryManifestDto : FileDto
{
    public required string Id { get; set; }

    public required string Name { get; set; }

    public string? Version { get; set; }

    public string? Author { get; set; }

    public string? License { get; set; }
}
