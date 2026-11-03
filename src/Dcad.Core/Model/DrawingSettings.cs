// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>
/// How this project draws (CORE-D1). Project data, not a user setting, because PDF and reports must match the
/// screen on every machine.
/// </summary>
public sealed record DrawingSettings
{
    public const string TagOnly = "{tag}";
    public const string DashTag = "-{tag}";
    public const string LocationTag = "+{location}-{tag}";

    /// <summary>How a device tag is shown: <see cref="TagOnly"/>, <see cref="DashTag"/> or <see cref="LocationTag"/> (D-23).</summary>
    public string TagFormat { get; init; } = TagOnly;

    /// <summary>What draws a part with no symbol of its own, by category (REP-03); its pins go in order (ADR 0018).</summary>
    public ValueDictionary<PartCategory, ValueList<DefaultSymbol>> DefaultSymbols { get; init; } = ValueDictionary<PartCategory, ValueList<DefaultSymbol>>.Empty;

    public static bool IsValidTagFormat(string format) => format is TagOnly or DashTag or LocationTag;

    /// <summary>The tag as shown. A device with no location shows no location part.</summary>
    public string FormatTag(string tag, string? location) => TagFormat switch
    {
        DashTag => $"-{tag}",
        LocationTag when !string.IsNullOrEmpty(location) => $"+{location}-{tag}",
        LocationTag => $"-{tag}",
        _ => tag,
    };
}
