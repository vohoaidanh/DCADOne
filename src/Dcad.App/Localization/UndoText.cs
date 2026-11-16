// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Resources;
using Dcad.Core.Commands;

namespace Dcad.App.Localization;

/// <summary>
/// DP-G4: the words of an undo step in the UI language. Core commands keep English descriptions and say their
/// <see cref="IDocumentCommand.DescriptionKey"/> and <see cref="IDocumentCommand.DescriptionArguments"/>; this table
/// (Resources/UndoDescriptions.resx) turns them into words. A command with no entry - a plugin's, or a module's
/// transaction, which is named in the user's language already - keeps its own <see cref="IDocumentCommand.Description"/>.
/// </summary>
public static class UndoText
{
    private static readonly ResourceManager Resources = new("Dcad.App.Resources.UndoDescriptions", typeof(UndoText).Assembly);

    /// <summary>The words for <paramref name="command"/>, or null for its own description.</summary>
    public static string? Of(IDocumentCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (string.IsNullOrEmpty(command.DescriptionKey) || Resources.GetString(command.DescriptionKey, CultureInfo.CurrentUICulture) is not { } template)
        {
            return null;
        }

        var arguments = command.DescriptionArguments;
        for (var i = 0; i < arguments.Count; i++)
        {
            template = template.Replace("{" + i.ToString(CultureInfo.InvariantCulture) + "}", arguments[i], StringComparison.Ordinal);
        }

        return template;
    }

    /// <summary>Whether the table has words for <paramref name="key"/> (tests).</summary>
    public static bool Has(string key, CultureInfo culture) => Resources.GetString(key, culture) is not null;
}
