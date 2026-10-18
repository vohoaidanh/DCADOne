// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Validation;

/// <summary>
/// A violated rule. <paramref name="Code"/> is stable (used for localization and tests);
/// <paramref name="Subject"/> identifies the entity, e.g. <c>device:{id}</c>.
/// </summary>
public sealed record ValidationError(string Code, string Message, string Subject)
{
    public override string ToString() => $"{Code} [{Subject}] {Message}";
}
