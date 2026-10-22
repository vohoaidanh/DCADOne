// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Sdk.Plugins;

namespace Dcad.Plugins.DrcBasic;

/// <summary>The basic design rules as a plugin (dogfooding, docs/15-extensibility.md section 2): registers <see cref="BasicDrcRules.All"/>.</summary>
public sealed class BasicDrcPlugin : IDcadPlugin
{
    public string Id => "dcad.drc-basic";

    public void Register(IPluginRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        foreach (var rule in BasicDrcRules.All)
        {
            registry.DrcRules.Add(rule);
        }
    }
}
