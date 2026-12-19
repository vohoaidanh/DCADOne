// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.RegularExpressions;

namespace Dcad.Architecture.Tests;

/// <summary>
/// S7 DP-G4: what a module tells the user comes from its .resx (en, vi). No message (<c>Report(</c>), question
/// (<c>Ask(</c>, its prompt), editor message, typed-command prompt (<c>Asking</c>, <c>WithProjectAsking</c>) or undo
/// step name (<c>new Transaction(</c>), error shown (<c>Error = </c>) or design rule text (<c>new DrcIssue(</c>) in <c>Dcad.Modules.*</c>,
/// the shell and the bundled plugins is a string literal, or an interpolated string with a
/// letter outside its holes; the command name prefix ("FIND: ") is added by <c>SchematicStrings.Said</c>.
/// </summary>
public sealed partial class NoUserLiteralsTests
{
    private const string Text = """(\$?)"((?:[^"\\]|\\.)*)" """;

    private static readonly (string Name, Regex Rule)[] Rules =
    [
        ("Report", new Regex(@"\bReport\(\s*" + Text.Trim(), RegexOptions.Compiled)),
        ("Ask", new Regex(@"\bAsk\(\s*""[^""]*""\s*,\s*" + Text.Trim(), RegexOptions.Compiled)),
        ("EditorMessage", new Regex(@"new EditorMessage\(\s*" + Text.Trim(), RegexOptions.Compiled)),
        ("Asking", new Regex(@"\bAsking\(\s*""[^""]*""\s*,\s*\[[^\]]*\]\s*,\s*" + Text.Trim(), RegexOptions.Compiled)),
        ("WithProjectAsking", new Regex(@"\bWithProjectAsking\(\s*""[^""]*""\s*,\s*\w+\s*=>\s*" + Text.Trim(), RegexOptions.Compiled)),
        ("ReportChoice", new Regex(@"\bReport\([^;""]*\?\s*(\$?)""([^""]* [^""]*)""", RegexOptions.Compiled)),
        ("Error", new Regex(@"\b\w*Error\s*=\s*" + Text.Trim(), RegexOptions.Compiled)),
        ("DrcIssue", new Regex(@"new DrcIssue\([^;""]*""[^""]*""\s*,\s*" + Text.Trim(), RegexOptions.Compiled)),
        ("Transaction", new Regex(@"new Transaction\(\s*" + Text.Trim(), RegexOptions.Compiled)),
    ];

    [Fact]
    public void Modules_SayNothingToTheUserInALiteral()
    {
        var found = new List<string>();
        foreach (var file in Directory.EnumerateFiles(RepoLayout.Root, "*.cs", SearchOption.AllDirectories)
            .Where(f => Path.GetRelativePath(RepoLayout.Root, f).Replace('\\', '/') is var path
                && (path.StartsWith("src/Dcad.Modules.", StringComparison.Ordinal) || path.StartsWith("src/Dcad.App/", StringComparison.Ordinal) || path.StartsWith("plugins/", StringComparison.Ordinal)) && !path.Contains("/obj/", StringComparison.Ordinal)
                && !path.Contains("/bin/", StringComparison.Ordinal) && !path.EndsWith(".g.cs", StringComparison.Ordinal)))
        {
            var source = File.ReadAllText(file);
            foreach (var (name, rule) in Rules)
            {
                foreach (Match match in rule.Matches(source))
                {
                    if (HasWords(match.Groups[2].Value))
                    {
                        var line = source.AsSpan(0, match.Index).Count('\n') + 1;
                        found.Add($"{name}: {Path.GetRelativePath(RepoLayout.Root, file)}:{line}: {match.Value}");
                    }
                }
            }
        }

        Assert.True(found.Count == 0, "User-visible literals (put them in the module's .resx):" + Environment.NewLine + string.Join(Environment.NewLine, found));
    }

    [Theory]
    [InlineData("FIND: no match.", true)]
    [InlineData("{0}: {1}", false)]
    [InlineData("{name}: {string.Join(", false)] // a hole the rule cut at a quote inside it
    [InlineData("... and {count}", true)]
    public void Words_AreLettersOutsideTheHoles(string text, bool words) => Assert.Equal(words, HasWords(text));

    /// <summary>Letters outside <c>{}</c>; an unclosed hole (the regex stops at a quote inside an interpolation) counts
    /// as a hole to the end.</summary>
    private static bool HasWords(string text)
    {
        var outside = Holes().Replace(text, string.Empty);
        var open = outside.IndexOf('{', StringComparison.Ordinal);
        return (open < 0 ? outside : outside[..open]).Any(char.IsAsciiLetter);
    }

    [GeneratedRegex(@"\{[^{}]*\}")]
    private static partial Regex Holes();
}
