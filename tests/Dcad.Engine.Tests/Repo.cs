// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Engine.Tests;

/// <summary>Repository paths for tests that exercise the bundled library and headlamp sample.</summary>
internal static class Repo
{
    public static string Root { get; } = FindRoot();

    public static string Library => Path.Combine(Root, "library");

    /// <summary>ADR 0023 P3: the parts the tests are built from; load it before <see cref="Library"/>.</summary>
    public static string TestLibrary => Path.Combine(Root, "tests", "TestLibrary");

    public static string[] Libraries => [TestLibrary, Library];

    public static string HeadlampSample => Path.Combine(Root, "samples", "headlamp.dcad");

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
