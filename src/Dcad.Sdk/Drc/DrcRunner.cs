// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Sdk.Drc;

/// <summary>Runs every registered IDrcRule over one DrcContext and aggregates the result deterministically.</summary>
public static class DrcRunner
{
    public static IReadOnlyList<DrcIssue> Run(DrcContext context, IEnumerable<IDrcRule> rules)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(rules);

        return rules
            .SelectMany(rule => Checked(rule, context))
            .OrderBy(i => i.RuleId, StringComparer.Ordinal)
            .ThenBy(i => i.Subjects.Count > 0 ? i.Subjects[0] : string.Empty, StringComparer.Ordinal)
            .ThenBy(i => i.Message, StringComparer.Ordinal)
            .ToList();
    }

    private static IEnumerable<DrcIssue> Checked(IDrcRule rule, DrcContext context)
    {
        foreach (var issue in rule.Check(context))
        {
            if (issue.RuleId != rule.Id)
            {
                throw new InvalidOperationException($"Rule \"{rule.Id}\" returned an issue for rule \"{issue.RuleId}\".");
            }

            yield return issue;
        }
    }
}
