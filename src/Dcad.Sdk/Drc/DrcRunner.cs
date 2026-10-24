// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;
using Dcad.Core.Collections;

namespace Dcad.Sdk.Drc;

/// <summary>
/// Runs every registered IDrcRule over one DrcContext and aggregates the result deterministically. Each rule runs behind
/// a fault barrier: a rule that throws (typically a plugin bug) yields one <see cref="RuleFailedKey"/> error naming it,
/// its partial results are dropped, and every other rule still runs - one broken plugin never stops the check or the app.
/// </summary>
public static class DrcRunner
{
    /// <summary>Message key of the issue reported for a rule that failed.</summary>
    public const string RuleFailedKey = "drc.ruleFailed";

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

    [SuppressMessage("Design", "CA1031", Justification = "Fault barrier around third-party rules: any failure becomes a reported issue.")]
    private static List<DrcIssue> Checked(IDrcRule rule, DrcContext context)
    {
        try
        {
            var issues = new List<DrcIssue>();
            foreach (var issue in rule.Check(context))
            {
                if (issue.RuleId != rule.Id)
                {
                    throw new InvalidOperationException($"Rule \"{rule.Id}\" returned an issue for rule \"{issue.RuleId}\".");
                }

                issues.Add(issue);
            }

            return issues;
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            return
            [
                new DrcIssue(rule.Id, DrcSeverity.Error, RuleFailedKey, $"Rule \"{rule.Id}\" failed and was skipped: {ex.Message}")
                {
                    Args = ValueDictionary<string, string>.Empty.Add("rule", rule.Id).Add("error", ex.GetType().Name),
                },
            ];
        }
    }
}
