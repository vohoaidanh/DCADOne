// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Validation;

namespace Dcad.Core.Library;

/// <summary>Result of <see cref="PartValidator.Validate"/>.</summary>
public sealed record PartValidationReport(ValueList<ValidationError> Errors, Completeness Completeness, ValueList<string> Missing)
{
    public bool IsValid => Errors.Count == 0;
}
