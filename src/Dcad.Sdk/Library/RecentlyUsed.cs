// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Runtime.CompilerServices;
using Dcad.Sdk.Ui;

namespace Dcad.Sdk.Library;

/// <summary>
/// D-100, CR-40 d *Recently used*: the parts and symbols taken in hand on a page, whatever took them (the Insert dialog, the Library
/// page, a card dropped, a typed command), newest first, at most <see cref="Max"/>, by <see cref="CatalogItemKey"/>, kept in the module
/// settings (D-71). The Schematic module records; everyone reads. One instance per settings (<see cref="For"/>), so all who show it
/// hear <see cref="Changed"/>; the settings are read once and written on each use, never read per lookup.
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

    public bool Contains(string itemKey) => _rank.ContainsKey(itemKey);

    /// <summary>0 for the newest; <see cref="int.MaxValue"/> for an item not used.</summary>
    public int RankOf(string itemKey) => _rank.TryGetValue(itemKey, out var rank) ? rank : int.MaxValue;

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
