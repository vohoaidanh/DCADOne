// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Runtime.CompilerServices;
using Dcad.Modules.Library.Catalog;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Browser;

/// <summary>
/// D-100 *Recently used*: the items placed from the Library pages (Place, a card dropped on a page, *Save and place*,
/// *Create and place*), newest first, at most <see cref="Max"/>, kept in the module's settings (D-71) by item, not by copy.
/// One instance per settings (<see cref="For"/>), so every Library page and part editor of a host share it and hear
/// <see cref="Changed"/>; the settings are read once and written on each use, never read per lookup.
/// </summary>
public sealed class RecentlyUsed
{
    public const string SettingsKey = "library.recent";

    public const int Max = 20;

    private static readonly ConditionalWeakTable<IModuleSettings, RecentlyUsed> Shared = [];

    private readonly IModuleSettings _settings;
    private string[] _keys;
    private Dictionary<string, int> _rank;

    private RecentlyUsed(IModuleSettings settings)
    {
        _settings = settings;
        _keys = [.. settings.Get(SettingsKey, Array.Empty<string>()).Where(k => !string.IsNullOrEmpty(k)).Distinct(StringComparer.Ordinal).Take(Max)];
        _rank = RankOfKeys(_keys);
    }

    public event EventHandler? Changed;

    /// <summary>Newest first.</summary>
    public IReadOnlyList<string> Keys => _keys;

    /// <summary>The one list of these settings.</summary>
    public static RecentlyUsed For(IModuleSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return Shared.GetValue(settings, s => new RecentlyUsed(s));
    }

    public bool Contains(LibraryEntry entry) => entry is not null && _rank.ContainsKey(entry.ItemKey);

    /// <summary>0 for the newest; <see cref="int.MaxValue"/> for an item not used.</summary>
    public int RankOf(LibraryEntry entry) => entry is not null && _rank.TryGetValue(entry.ItemKey, out var rank) ? rank : int.MaxValue;

    public void Record(LibraryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Record(entry.ItemKey);
    }

    public void Record(EntryKind kind, string id)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        Record(LibraryEntry.ItemKeyOf(kind, id));
    }

    public void Record(string itemKey)
    {
        ArgumentException.ThrowIfNullOrEmpty(itemKey);
        if (_keys.Length > 0 && string.Equals(_keys[0], itemKey, StringComparison.Ordinal))
        {
            return; // already the newest: nothing to write or show again
        }

        _keys = [itemKey, .. _keys.Where(k => !string.Equals(k, itemKey, StringComparison.Ordinal)).Take(Max - 1)];
        _rank = RankOfKeys(_keys);
        _settings.Set(SettingsKey, _keys);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static Dictionary<string, int> RankOfKeys(string[] keys)
    {
        var rank = new Dictionary<string, int>(keys.Length, StringComparer.Ordinal);
        for (var i = 0; i < keys.Length; i++)
        {
            rank.TryAdd(keys[i], i);
        }

        return rank;
    }
}
