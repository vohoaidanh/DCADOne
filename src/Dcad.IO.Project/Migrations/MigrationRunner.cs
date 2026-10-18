// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json;
using System.Text.Json.Nodes;
using Dcad.Core.Model;

namespace Dcad.IO.Project.Migrations;

/// <summary>Upgrades older files in memory and refuses files from a newer dcad.</summary>
public sealed class MigrationRunner
{
    private const string VersionProperty = "formatVersion";
    private readonly Dictionary<int, IMigration> _byFrom = [];

    public MigrationRunner(IEnumerable<IMigration> migrations, int currentVersion)
    {
        ArgumentNullException.ThrowIfNull(migrations);
        foreach (var migration in migrations)
        {
            if (migration.ToVersion <= migration.FromVersion)
            {
                throw new ArgumentException($"Migration {migration.FromVersion}->{migration.ToVersion} does not move forward.", nameof(migrations));
            }

            if (!_byFrom.TryAdd(migration.FromVersion, migration))
            {
                throw new ArgumentException($"Two migrations start at format version {migration.FromVersion}.", nameof(migrations));
            }
        }

        CurrentVersion = currentVersion;
    }

    public static MigrationRunner Default { get; } = new(ProjectMigrations.All, ProjectDocument.CurrentFormatVersion);

    public int CurrentVersion { get; }

    /// <summary>
    /// Brings every file to <see cref="CurrentVersion"/>. All files must share one <c>formatVersion</c>; the reference is
    /// <c>project.json</c> when present. Returns the version found before migrating.
    /// </summary>
    /// <exception cref="ProjectVersionException">The files are newer than this dcad.</exception>
    /// <exception cref="ProjectFormatException">A version is missing or inconsistent, or no migration path exists.</exception>
    public int Migrate(IDictionary<string, JsonNode> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        if (files.Count == 0)
        {
            return CurrentVersion;
        }

        var reference = files.ContainsKey(ProjectLayout.ProjectFile)
            ? ProjectLayout.ProjectFile
            : files.Keys.Order(StringComparer.Ordinal).First();
        var version = VersionOf(reference, files[reference]);
        foreach (var (path, node) in files.OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            var fileVersion = VersionOf(path, node);
            if (fileVersion != version)
            {
                throw new ProjectFormatException(path, $"formatVersion {fileVersion} differs from {version} in {reference}.", null);
            }
        }

        if (version > CurrentVersion)
        {
            throw new ProjectVersionException(reference, version, CurrentVersion);
        }

        var current = version;
        while (current < CurrentVersion)
        {
            if (!_byFrom.TryGetValue(current, out var migration))
            {
                throw new ProjectFormatException(reference, $"No migration from format version {current} to {CurrentVersion}.", null);
            }

            migration.Apply(files);
            current = migration.ToVersion;
            foreach (var node in files.Values.OfType<JsonObject>())
            {
                node[VersionProperty] = current;
            }
        }

        return version;
    }

    private static int VersionOf(string path, JsonNode node)
    {
        if (node is JsonObject obj && obj[VersionProperty] is JsonValue value && value.GetValueKind() == JsonValueKind.Number
            && value.TryGetValue<int>(out var version))
        {
            return version;
        }

        throw new ProjectFormatException(path, $"'{VersionProperty}' (integer) is missing.", null) { JsonPath = "$." + VersionProperty };
    }
}
