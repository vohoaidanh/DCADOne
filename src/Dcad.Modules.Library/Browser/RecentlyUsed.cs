// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Modules.Library.Catalog;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Browser;

/// <summary>
/// D-100 *Recently used*: the items placed from the Library pages (Place, a card dragged onto a page, *Save and place*,
/// *Create and place*), newest first, at most <see cref="Max"/>, kept in the module's settings (D-71) by item, not by copy.
/// </summary>
public sealed class RecentlyUsed
{
    public const string SettingsKey = "library.recent";

    public const int Max = 20;

    private readonly IModuleSettings _settings;

    public RecentlyUsed(IModuleSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
    }

    public event EventHandler? Changed;

    /// <summary>Newest first, read from the settings each time (the part editor records through its own instance).</summary>
    public IReadOnlyList<string> Keys => [.. _settings.Get(SettingsKey, Array.Empty<string>()).Distinct(StringComparer.Ordinal).Take(Max)];

    public bool Contains(LibraryEntry entry) => entry is not null && Keys.Contains(entry.ItemKey, StringComparer.Ordinal);

    /// <summary>0 for the newest; <see cref="int.MaxValue"/> for an item not used.</summary>
    public int RankOf(LibraryEntry entry)
    {
        var keys = Keys;
        for (var i = 0; entry is not null && i < keys.Count; i++)
        {
            if (string.Equals(keys[i], entry.ItemKey, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return int.MaxValue;
    }

    public void Record(LibraryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Record(entry.ItemKey);
    }

    public void Record(string itemKey)
    {
        ArgumentException.ThrowIfNullOrEmpty(itemKey);
        string[] keys = [itemKey, .. Keys.Where(k => !string.Equals(k, itemKey, StringComparison.Ordinal))];
        _settings.Set(SettingsKey, keys.Take(Max).ToArray());
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Records a use from elsewhere in the module (the part editor's place) in the same settings.</summary>
    public static void Record(IModuleSettings settings, EntryKind kind, string id) =>
        new RecentlyUsed(settings).Record(LibraryEntry.ItemKeyOf(kind, id));
}
