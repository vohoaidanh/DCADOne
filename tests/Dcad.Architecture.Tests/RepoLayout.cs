// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Xml.Linq;

namespace Dcad.Architecture.Tests;

/// <summary>Locates the repository and reads project files (csproj) without any third-party library.</summary>
internal static class RepoLayout
{
    public static string Root { get; } = FindRoot();

    private static readonly string[] SourceFolders = ["src", "plugins"];

    public static IReadOnlyList<ProjectInfo> SourceProjects { get; } = Load("src", "plugins");

    public static IReadOnlyList<ProjectInfo> AllProjects { get; } = Load("src", "plugins", "tests");

    public static IReadOnlyList<string> PackageVersionIds { get; } = LoadPackageVersions();

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "dcad.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("dcad.slnx not found above " + AppContext.BaseDirectory);
    }

    private static List<ProjectInfo> Load(params string[] folders) =>
        folders
            .Select(f => Path.Combine(Root, f))
            .Where(Directory.Exists)
            .SelectMany(f => Directory.EnumerateFiles(f, "*.csproj", SearchOption.AllDirectories))
            .Where(p => !IsBuildOutput(p))
            .Select(ProjectInfo.Read)
            .OrderBy(p => p.Name, StringComparer.Ordinal)
            .ToList();

    /// <summary>The code of the application and its plugins, without what tools write.</summary>
    public static IEnumerable<string> Sources(string pattern = "*.cs") => SourceFolders
        .Select(f => Path.Combine(Root, f))
        .Where(Directory.Exists)
        .SelectMany(f => Directory.EnumerateFiles(f, pattern, SearchOption.AllDirectories))
        .Where(f => !IsBuildOutput(f) && !f.EndsWith(".g.cs", StringComparison.Ordinal));

    private static bool IsBuildOutput(string path)
    {
        var sep = Path.DirectorySeparatorChar;
        return path.Contains($"{sep}bin{sep}", StringComparison.Ordinal)
               || path.Contains($"{sep}obj{sep}", StringComparison.Ordinal);
    }

    private static List<string> LoadPackageVersions() =>
        XDocument.Load(Path.Combine(Root, "Directory.Packages.props"))
            .Descendants("PackageVersion")
            .Select(e => (string?)e.Attribute("Include") ?? string.Empty)
            .Where(id => id.Length > 0)
            .ToList();
}

internal sealed record ProjectInfo(
    string Name,
    string Path,
    IReadOnlyList<string> ProjectReferences,
    IReadOnlyList<string> PackageReferences)
{
    public static ProjectInfo Read(string path)
    {
        var doc = XDocument.Load(path);
        return new ProjectInfo(
            System.IO.Path.GetFileNameWithoutExtension(path),
            path,
            doc.Descendants("ProjectReference")
                .Select(e => System.IO.Path.GetFileNameWithoutExtension(((string?)e.Attribute("Include") ?? string.Empty).Replace('\\', '/')))
                .ToList(),
            doc.Descendants("PackageReference")
                .Select(e => (string?)e.Attribute("Include") ?? string.Empty)
                .ToList());
    }
}
