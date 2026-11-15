// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Sdk.Plugins;

namespace Dcad.Plugins.Excel;

/// <summary>The Excel plugin: adds the xlsx format to Export tables (RP-05). Left out, Export tables offers CSV only.</summary>
public sealed class ExcelPlugin : IDcadPlugin
{
    public string Id => "dcad.plugins.excel";

    public void Register(IPluginRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.ReportRenderers.Add(new ExcelReportRenderer());
    }
}
