// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.IO.Project.Tests;

/// <summary>Repository paths and golden-file support. Set <c>DCAD_UPDATE_GOLDEN=1</c> to rewrite golden files deliberately.</summary>
internal static class Repo
{
    public static string Root { get; } = FindRoot();

    public static string Library => Path.Combine(Root, "library");

    /// <summary>ADR 0023 P3: the parts the tests are built from; load it before <see cref="Library"/>.</summary>
    public static string TestLibrary => Path.Combine(Root, "tests", "TestLibrary");

    public static string[] Libraries => [TestLibrary, Library];

    public static string HeadlampSample => Path.Combine(Root, "samples", "headlamp.dcad");

    public static string MachineSample => Path.Combine(Root, "samples", "machine-24v.dcad");

    public static string Schemas => Path.Combine(Root, "schemas", "v1");

    public static bool UpdateGolden => Environment.GetEnvironmentVariable("DCAD_UPDATE_GOLDEN") == "1";

    /// <summary>All files below <paramref name="folder"/>, keyed by relative path with '/'.</summary>
    public static Dictionary<string, byte[]> ReadTree(string folder) =>
        Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .ToDictionary(f => Path.GetRelativePath(folder, f).Replace(Path.DirectorySeparatorChar, '/'), File.ReadAllBytes, StringComparer.Ordinal);

    /// <summary>
    /// The files of a committed project such as the golden sample: <see cref="ReadTree"/> without the local recovery
    /// data the app writes next to a project it saves (<c>.gitignore</c>, <c>.backup/</c>, <c>.autosave/</c>…) - every
    /// path segment starting with '.', the same rule <see cref="ProjectLayout.Classify"/> uses. Any other stray file
    /// still shows up, so a misplaced project file is not silently skipped.
    /// </summary>
    public static Dictionary<string, byte[]> ReadCommittedTree(string folder) =>
        ReadTree(folder).Where(f => !f.Key.Split('/').Any(s => s.StartsWith('.'))).ToDictionary(StringComparer.Ordinal);

    /// <summary>Makes <paramref name="folder"/> contain exactly <paramref name="files"/>.</summary>
    public static void WriteTree(string folder, IReadOnlyDictionary<string, byte[]> files)
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }

        foreach (var (path, bytes) in files)
        {
            var target = Path.Combine(folder, path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, bytes);
        }
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "dcad.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("dcad.slnx not found above " + AppContext.BaseDirectory);
    }
}
