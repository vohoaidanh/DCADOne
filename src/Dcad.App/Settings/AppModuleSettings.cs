// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Sdk.Ui;

namespace Dcad.App.Settings;

/// <summary>D-71: modules' values in <see cref="AppSettings.Modules"/>, written load-then-with like every other setting.</summary>
public sealed class AppModuleSettings(AppSettingsStore store) : IModuleSettings
{
    public string? Read(string key) => store.Load().Modules.GetValueOrDefault(key);

    public void Write(string key, string? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        store.TryUpdate(settings =>
        {
            var modules = new Dictionary<string, string>(settings.Modules, StringComparer.Ordinal);
            if (value is null)
            {
                modules.Remove(key);
            }
            else
            {
                modules[key] = value;
            }

            return settings with { Modules = modules };
        });
    }
}
