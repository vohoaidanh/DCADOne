// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Sdk.Drc;

/// <summary>
/// One design rule check result (docs/04-domain-model.md section 4; docs/06-harness-engine.md section 8).
/// Subjects use the same "kind:id" convention as Dcad.Core.Validation.ValidationError.
/// </summary>
public sealed record DrcIssue(string RuleId, DrcSeverity Severity, string MessageKey, string Message)
{
    public ValueDictionary<string, string> Args { get; init; } = ValueDictionary<string, string>.Empty;

    public ValueList<string> Subjects { get; init; } = [];

    public override string ToString() => $"{RuleId} [{Severity}] {Message}";
}
