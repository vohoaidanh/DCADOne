// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>Settings for shop-floor documents. The print language is independent of the UI language.</summary>
public sealed record PrintSettings
{
    public string Language { get; init; } = "vi";

    public string Paper { get; init; } = "A3";

    public double TileOverlapMm { get; init; } = 10;
}
