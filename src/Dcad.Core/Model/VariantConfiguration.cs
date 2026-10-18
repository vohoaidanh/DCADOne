// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>A buildable vehicle configuration: a named set of enabled options.</summary>
public sealed record VariantConfiguration(string Name)
{
    public ValueList<string> OptionCodes { get; init; } = [];
}
