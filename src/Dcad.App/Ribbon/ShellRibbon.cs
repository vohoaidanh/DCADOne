// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.App.Localization;
using Dcad.Sdk.Ui;

namespace Dcad.App.Ribbon;

/// <summary>The shell's own part of the ribbon, contributed like a module's (REP-12): its View groups at the end of the
/// workspace's View tab and the Help tab shown in every workspace (<see cref="ShellRibbonLayout"/>).</summary>
internal sealed class ShellRibbon : IRibbonContribution
{
    public IReadOnlyList<RibbonTabSpec> Tabs { get; } = [ShellRibbonLayout.HelpTab];

    public IReadOnlyList<RibbonGroupAddition> GroupAdditions { get; } =
        [.. ShellRibbonLayout.ViewGroups.Select(g => new RibbonGroupAddition(ShellRibbonLayout.ViewTabId, g))];

    public string? Label(string labelKey, CultureInfo culture) => RibbonLabels.Find(RibbonStrings.Resources, labelKey, culture);
}
