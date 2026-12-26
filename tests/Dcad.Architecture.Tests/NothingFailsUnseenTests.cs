// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.RegularExpressions;

namespace Dcad.Architecture.Tests;

/// <summary>CR-57: a task that is started and not waited for says when it fails - it is given to <c>BackgroundTask.Run</c>, never discarded.</summary>
public sealed partial class NothingFailsUnseenTests
{
    [Fact]
    public void NoTask_IsDiscarded()
    {
        var found = new List<string>();
        foreach (var file in RepoLayout.Sources())
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                if (Discarded().IsMatch(lines[i]) && !lines[i].Contains("never throws", StringComparison.Ordinal))
                {
                    found.Add($"{Path.GetRelativePath(RepoLayout.Root, file)}:{i + 1}: {lines[i].Trim()}");
                }
            }
        }

        Assert.True(found.Count == 0, "Give the task to BackgroundTask.Run, so what goes wrong in it is seen (or say on the line that it never throws):"
            + Environment.NewLine + string.Join(Environment.NewLine, found));
    }

    [GeneratedRegex(@"(?<![\w.])_ = [^;]*Async\(")]
    private static partial Regex Discarded();
}
