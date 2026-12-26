// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Architecture.Tests;

/// <summary>
/// CR-57: a file that holds everything is touched by everything, and one change breaks another. A file stays under <see cref="Most"/> lines; those
/// that were longer already may not grow past what they are. When one reaches its number, move a part of it into a class of its own (as
/// <c>SchematicPages</c> was) and lower the number; do not raise it.
/// </summary>
public sealed class FileSizeTests
{
    private const int Most = 800;

    private static readonly Dictionary<string, int> Longer = new(StringComparer.Ordinal)
    {
        ["src/Dcad.Modules.Schematic/Pages/SheetEditorViewModel.cs"] = 2600,
        ["src/Dcad.App/ViewModels/MainWindowViewModel.cs"] = 2034,
        ["src/Dcad.Canvas/Rendering/Renderer.cs"] = 1408,
        ["src/Dcad.Modules.Schematic/Pages/PageCommands.cs"] = 1171,
        ["src/Dcad.App/Parts/LibraryService.cs"] = 1070,
        ["src/Dcad.Core/Validation/DocumentValidator.cs"] = 1017,
        ["src/Dcad.App/Views/MainWindow.axaml.cs"] = 924,
        ["src/Dcad.Modules.Schematic/Navigation/DesignTabViewModel.cs"] = 841,
        ["src/Dcad.Canvas/Rendering/SceneBuilder.cs"] = 803,
    };

    [Fact]
    public void AFile_StaysOfASizeOneCanRead()
    {
        var lines = RepoLayout.Sources()
            .Where(f => !f.EndsWith("Strings.cs", StringComparison.Ordinal)) // a property for each text, nothing to split
            .ToDictionary(f => Path.GetRelativePath(RepoLayout.Root, f).Replace('\\', '/'), f => File.ReadLines(f).Count(), StringComparer.Ordinal);
        var grown = lines.Where(f => f.Value > Longer.GetValueOrDefault(f.Key, Most)).Select(f => $"{f.Key}: {f.Value} lines, at most {Longer.GetValueOrDefault(f.Key, Most)}").ToList();
        Assert.True(grown.Count == 0, "Move a part of it into a class of its own:" + Environment.NewLine + string.Join(Environment.NewLine, grown));
        var shorter = Longer.Keys.Where(f => lines.GetValueOrDefault(f) <= Most).ToList();
        Assert.True(shorter.Count == 0, "Take these off the list, they are short now: " + string.Join(", ", shorter));
    }
}
