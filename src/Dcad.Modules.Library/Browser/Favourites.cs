// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Modules.Library.Catalog;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Browser;

/// <summary>LB-05's ★: the items marked as favourites, kept in the module's settings (D-71) by item, not by copy.</summary>
public sealed class Favourites
{
    public const string SettingsKey = "library.favourites";

    private readonly IModuleSettings _settings;
    private readonly HashSet<string> _keys;

    public Favourites(IModuleSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        _keys = new HashSet<string>(settings.Get(SettingsKey, Array.Empty<string>()), StringComparer.Ordinal);
    }

    public event EventHandler? Changed;

    public bool Contains(LibraryEntry entry) => entry is not null && _keys.Contains(entry.ItemKey);

    public void Toggle(LibraryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (!_keys.Remove(entry.ItemKey))
        {
            _keys.Add(entry.ItemKey);
        }

        _settings.Set(SettingsKey, _keys.Order(StringComparer.Ordinal).ToArray());
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
