// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;
using Dcad.IO.Project.Migrations;

namespace Dcad.IO.Project;

public sealed record ProjectReadOptions
{
    public static ProjectReadOptions Default { get; } = new();

    /// <summary>Library parts used to validate references not embedded in the project.</summary>
    public IPartCatalog Catalog { get; init; } = InMemoryPartCatalog.Empty;

    public MigrationRunner Migrations { get; init; } = MigrationRunner.Default;
}
