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

    [Fact]
    public void Run_ReportsAFailingRule_AndKeepsRunningTheOthers()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([NewDevice(1, "E1", TestParts.Lamp.Id), NewDevice(2, "E1", TestParts.Lamp.Id)], d => d.Id),
        };
        var context = new DrcContext(doc, DerivedModel.For(doc, Context.Parts), Context.Parts);

        var issues = DrcRunner.Run(context, [new ThrowingRule(), .. BasicDrcRules.All, new MislabellingRule()]);

        var failed = issues.Where(i => i.MessageKey == DrcRunner.RuleFailedKey).ToList();
        Assert.Equal(["PLUG001", "PLUG002"], failed.Select(i => i.RuleId));
        Assert.All(failed, i => Assert.Equal(DrcSeverity.Error, i.Severity));
        Assert.DoesNotContain(issues, i => i.RuleId == "PLUG001" && i.MessageKey != DrcRunner.RuleFailedKey); // partial results dropped
        Assert.Contains(issues, i => i.RuleId == "DATA001"); // the built-in rules still ran
    }

    /// <summary>Yields one issue, then fails - like a buggy plugin rule.</summary>
    private sealed class ThrowingRule : IDrcRule
    {
        public string Id => "PLUG001";

        public IEnumerable<DrcIssue> Check(DrcContext context)
        {
            yield return new DrcIssue(Id, DrcSeverity.Warning, "plug.partial", "partial");
            throw new InvalidOperationException("bug in plugin");
        }
    }

    /// <summary>Breaks the contract: returns an issue under another rule's id.</summary>
    private sealed class MislabellingRule : IDrcRule
    {
        public string Id => "PLUG002";

        public IEnumerable<DrcIssue> Check(DrcContext context) => [new DrcIssue("DATA001", DrcSeverity.Error, "x", "x")];
    }
}
