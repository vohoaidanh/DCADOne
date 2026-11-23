// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.RegularExpressions;

namespace Dcad.Architecture.Tests;

/// <summary>
/// CR-26 (D-111): the look of the app changes in its style files only - <c>Styles/ShellTokens.axaml</c> (sizes),
/// <c>ShellTheme.axaml</c> (colours), <c>ShellStyles.axaml</c> (classes) and <c>DialogTheme.axaml</c> (every dialog's frame).
/// A view takes a class (<c>Classes="hint"</c>) or a token (<c>{DynamicResource ShFontSizeSmall}</c>), never a size, an
/// opacity or a colour of its own; a dialog window is a <c>DialogFrame</c>. The shell's chrome (main window, ribbon,
/// welcome page) and the Library module's studio look (CR-17, its own StudioStyles) are outside this rule for now.
/// </summary>
public sealed partial class NoHardCodedStyleTests
{
    private static readonly string[] Folders = ["src/Dcad.App/Views", "src/Dcad.App/Output", "src/Dcad.Modules.Schematic"];

    private static readonly string[] Chrome = ["MainWindow.axaml", "RibbonView.axaml", "WelcomeView.axaml"];

    private static IEnumerable<string> Views() =>
        Folders.Select(f => Path.Combine(RepoLayout.Root, f))
            .SelectMany(f => Directory.EnumerateFiles(f, "*.axaml", SearchOption.AllDirectories))
            .Where(f => Path.GetRelativePath(RepoLayout.Root, f).Replace('\\', '/') is var path
                        && !path.Contains("/obj/", StringComparison.Ordinal) && !path.Contains("/bin/", StringComparison.Ordinal))
            .Where(f => !Chrome.Contains(Path.GetFileName(f)));

    [GeneratedRegex("""(?:Foreground|Background|BorderBrush|Fill|Stroke)="(?:#[0-9A-Fa-f]{3,8}|Red|Green|Blue|Gray|Grey|White|Black|Orange|Yellow)"|\bFontSize="[0-9.]+"|\bOpacity="0?\.[0-9]+"|Property="(?:FontSize|Opacity)" Value="[0-9.]+"|Property="(?:Foreground|Background)" Value="#""")]
    private static partial Regex HardCodedStyle();

    [Fact]
    public void Views_TakeSizesOpacitiesAndColours_FromTheStyleFiles()
    {
        var found = new List<string>();
        foreach (var file in Views())
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                foreach (Match match in HardCodedStyle().Matches(lines[i]))
                {
                    found.Add($"{Path.GetRelativePath(RepoLayout.Root, file)}:{i + 1}: {match.Value}");
                }
            }
        }

        Assert.True(found.Count == 0, "Use a class from ShellStyles.axaml or a token from ShellTokens.axaml / ShellTheme.axaml:\n" + string.Join('\n', found));
    }

    [Fact]
    public void EveryDialogWindow_IsADialogFrame()
    {
        var bare = Views()
            .Where(f => File.ReadAllText(f) is var text && text.TrimStart().StartsWith("<Window ", StringComparison.Ordinal) && !text.Contains(":DialogFrame", StringComparison.Ordinal))
            .Select(f => Path.GetRelativePath(RepoLayout.Root, f))
            .ToList();

        Assert.True(bare.Count == 0, "A dialog lays out no header or footer of its own - wrap it in DialogFrame:\n" + string.Join('\n', bare));
    }
}
