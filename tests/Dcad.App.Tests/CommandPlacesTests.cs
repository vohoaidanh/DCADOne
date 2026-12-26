// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.RegularExpressions;
using Avalonia.Headless.XUnit;

namespace Dcad.App.Tests;

/// <summary>
/// CR-57: a button may be moved, but what it did does not get lost, and what a screen runs exists. The screens name commands as text, so this
/// reads the code: every command is named by something the user can press, or is on the list of those that are only typed; and every name
/// something runs is a command.
/// </summary>
[Collection(nameof(AppLanguage))]
public sealed partial class CommandPlacesTests
{
    /// <summary>Only typed, or run by a key alone; each with the reason. A command that loses its last button does not go here without the owner.</summary>
    private static readonly Dictionary<string, string> TypedOnly = new(StringComparer.Ordinal)
    {
        // A screen does the same without the command.
        ["LIBSOURCES"] = "Library page, More: Library folders",
        ["LIBRELOAD"] = "Library page, More: Reload",
        ["WHEREUSED"] = "Library page: the tab Used in",
        ["NEWCONNECTOR"] = "New component, Connector",
        ["NEWPAGEDLG"] = "Pages: + New page",
        ["NEWPLOTFRAME"] = "Plot frames: New",
        ["NEWTITLEBLOCK"] = "Plot frames, Title blocks: New",
        ["EDITTITLEBLOCK"] = "Plot frames, Title blocks: Edit",
        ["REPLACE"] = "FINDREPLACE (Ctrl+H) is its dialog",
        ["FRAMEEDIT"] = "the frame editor's ribbon tab, whose items are made from its actions",
        ["PARTEDIT"] = "the component editor's ribbon tab, the same",

        // Nothing on the screen does it: the owner decides whether it gets a place (CR-57).
        ["NAVIGATEBACK"] = "no place yet",
        ["NAVIGATEFORWARD"] = "no place yet",
        ["PASTEMULTIPLE"] = "no place yet",
        ["SELFILTER"] = "no place yet",
        ["SHIELD"] = "no place yet",
        ["WIRESPECS"] = "no place yet",
    };

    [AvaloniaFact]
    public void EveryCommand_HasAPlaceToPress_OrIsKnownToBeTypedOnly()
    {
        using var app = new WholeAppRun("en", "places");
        var pressed = Named().Select(n => n.Command).ToHashSet(StringComparer.Ordinal);
        var commands = app.Shell.CommandLine.Registry.Commands;
        var lost = commands.Where(c => !pressed.Contains(c.Name) && !c.Aliases.Any(pressed.Contains) && c.Hotkey is null).Select(c => c.Name).Distinct().Order(StringComparer.Ordinal).ToList();
        Assert.True(lost.All(TypedOnly.ContainsKey), "No button, menu or link runs: " + string.Join(", ", lost.Where(c => !TypedOnly.ContainsKey(c))));
        Assert.True(TypedOnly.Keys.All(lost.Contains), "These have a place again, take them off the list: " + string.Join(", ", TypedOnly.Keys.Where(c => !lost.Contains(c))));
    }

    [AvaloniaFact]
    public void EveryCommandAScreenRuns_Exists()
    {
        using var app = new WholeAppRun("en", "names");
        var known = app.Shell.CommandLine.Registry.Commands.SelectMany(c => c.Aliases.Append(c.Name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unknown = Named().Where(n => !known.Contains(n.Command)).Select(n => $"{n.Command} in {n.File}").Distinct().ToList();
        Assert.True(unknown.Count == 0, "Run by a screen, but no command: " + string.Join("; ", unknown));
    }

    /// <summary>The commands the code of the screens names: the ribbon, menus, links and buttons.</summary>
    private static IEnumerable<(string Command, string File)> Named()
    {
        var root = Path.Combine(WholeAppRun.RepoRoot(), "src");
        foreach (var file in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".axaml", StringComparison.Ordinal)))
        {
            var name = Path.GetRelativePath(root, file).Replace('\\', '/');
            if (name.Contains("/obj/", StringComparison.Ordinal) || name.Contains("/bin/", StringComparison.Ordinal) || name.EndsWith(".g.cs", StringComparison.Ordinal))
            {
                continue;
            }

            var text = File.ReadAllText(file);
            foreach (var rule in file.EndsWith(".axaml", StringComparison.Ordinal) ? Views : Code)
            {
                foreach (Match match in rule.Matches(text))
                {
                    yield return (match.Groups["name"].Value, name);
                }
            }
        }
    }

    private static readonly Regex[] Views = [InAView()];

    private static readonly Regex[] Code = [OfTheRibbon(), Run(), OfAMenu(), OfALink(), OfAKey()];

    [GeneratedRegex("CommandParameter=\"(?<name>[A-Z]{3,})(\"| )")]
    private static partial Regex InAView();

    /// <summary>A ribbon item and its command (<c>["SR-LIB-01"] = "LIBRARY"</c>).</summary>
    [GeneratedRegex("\\[\"[A-Z]{2}-[A-Z]+-\\d+\"\\] = \"(?<name>[A-Z]{2,})(\"| )")]
    private static partial Regex OfTheRibbon();

    [GeneratedRegex("\\b(RunCommand|Invoke|RunHotkey)\\([^\";]*\"(?<name>[A-Z]{3,})(\"| )")]
    private static partial Regex Run();

    [GeneratedRegex("new PageMenuEntry\\([^;]*?, \"(?<name>[A-Z]{3,})(\"| )")]
    private static partial Regex OfAMenu();

    [GeneratedRegex("new PropertyAction\\([^;]*?, \"(?<name>[A-Z]{3,})(\"| )")]
    private static partial Regex OfALink();

    /// <summary>A key of the window (<c>Key.H => "FINDREPLACE"</c>).</summary>
    [GeneratedRegex("\\bKey\\.\\w+[^,;]*? => \"(?<name>[A-Z]{3,})(\"| )")]
    private static partial Regex OfAKey();
}
