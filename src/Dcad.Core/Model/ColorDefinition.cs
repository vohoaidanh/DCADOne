// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>A wire color code. <see cref="Rgb"/> is 0xRRGGBB; names are per language (<c>en</c>, <c>vi</c>).</summary>
public sealed record ColorDefinition(string Code, uint Rgb)
{
    public ValueDictionary<string, string> Names { get; init; } = ValueDictionary<string, string>.Empty;
}
