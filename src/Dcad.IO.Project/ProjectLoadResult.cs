// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.IO.Project;

/// <param name="Document">The loaded document (possibly with invariant violations, reported in <paramref name="Issues"/>).</param>
/// <param name="Issues">Ignored files, migrations, invariant violations and plugin data, in that order.</param>
/// <param name="OriginalFormatVersion">Format version found on disk before migrations.</param>
/// <param name="ExtensionPluginIds">Plugins whose data the project carries (entity <c>ext</c> keys and <c>ext/</c> folders).</param>
public sealed record ProjectLoadResult(
    ProjectDocument Document,
    IReadOnlyList<ProjectIssue> Issues,
    int OriginalFormatVersion,
    IReadOnlyList<string> ExtensionPluginIds)
{
    /// <summary>Set when the previous save was interrupted; the project may mix old and new files.</summary>
    public SaveRecovery? InterruptedSave { get; init; }

    /// <summary>Plugins whose data is kept but not understood because they are not installed.</summary>
    public IReadOnlyList<string> MissingPlugins(IEnumerable<string> installedPluginIds)
    {
        var installed = installedPluginIds.ToHashSet(StringComparer.Ordinal);
        return ExtensionPluginIds.Where(id => !installed.Contains(id)).ToList();
    }
}
