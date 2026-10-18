// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Engine;
using Dcad.Sdk.Drc;
using static Dcad.Plugins.DrcBasic.Tests.Fixture;

namespace Dcad.Plugins.DrcBasic.Tests;

/// <summary>M3-T5: DrcRunner aggregates every registered rule and sorts the result deterministically.</summary>
public sealed class DrcRunnerTests
{
    [Fact]
    public void Run_AggregatesIssuesFromEveryRegisteredRule()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([NewDevice(1, "E1", TestParts.Lamp.Id), NewDevice(2, "E1", TestParts.Lamp.Id)], d => d.Id),
        };
        var context = new DrcContext(doc, DerivedModel.For(doc, Context.Parts), Context.Parts);

        var issues = DrcRunner.Run(context, BasicDrcRules.All);

        Assert.Contains(issues, i => i.RuleId == "DATA001");
        Assert.Contains(issues, i => i.RuleId == "CONN001");
    }

    [Fact]
    public void Run_SortsIssuesDeterministicallyByRuleThenSubject()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([NewDevice(1, "E1", TestParts.Lamp.Id), NewDevice(2, "E2", TestParts.Lamp.Id)], d => d.Id),
        };
        var context = new DrcContext(doc, DerivedModel.For(doc, Context.Parts), Context.Parts);

        var first = DrcRunner.Run(context, BasicDrcRules.All);
        var second = DrcRunner.Run(context, BasicDrcRules.All);

        Assert.Equal(first, second);
        Assert.Equal([.. first.Select(i => i.RuleId).OrderBy(id => id, StringComparer.Ordinal)], first.Select(i => i.RuleId));
    }
}
