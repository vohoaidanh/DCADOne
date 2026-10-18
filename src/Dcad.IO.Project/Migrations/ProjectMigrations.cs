// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.IO.Project.Migrations;

/// <summary>All built-in migrations, oldest first. Format 1 is the first version, so there are none yet.</summary>
public static class ProjectMigrations
{
    public static IReadOnlyList<IMigration> All { get; } = [];
}
