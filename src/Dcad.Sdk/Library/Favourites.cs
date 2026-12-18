// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Runtime.CompilerServices;
using Dcad.Sdk.Ui;

namespace Dcad.Sdk.Library;

/// <summary>LB-05's star, CR-40 d: the parts and symbols marked as favourites (<see cref="CatalogItemKey"/>), kept in the module
/// settings (D-71). One instance per settings (<see cref="For"/>), so the Library page and the Insert dialog share it.</summary>
public sealed class Favourites
{
    public const string SettingsKey = "library.favourites";

    private static readonly ConditionalWeakTable<IModuleSettings, Favourites> Shared = [];

    private readonly IModuleSettings _settings;
    private readonly HashSet<string> _keys;

    private Favourites(IModuleSettings settings)
    {
        _settings = settings;
        _keys = new HashSet<string>(settings.Get(SettingsKey, Array.Empty<string>()), StringComparer.Ordinal);
    }

    public event EventHandler? Changed;

    /// <summary>The one list of these settings.</summary>
    public static Favourites For(IModuleSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return Shared.GetValue(settings, s => new Favourites(s));
    }

    public bool Contains(string itemKey) => _keys.Contains(itemKey);

    public void Toggle(string itemKey)
    {
        ArgumentException.ThrowIfNullOrEmpty(itemKey);
        if (!_keys.Remove(itemKey))
        {
            _keys.Add(itemKey);
        }

        _settings.Set(SettingsKey, _keys.Order(StringComparer.Ordinal).ToArray());
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
