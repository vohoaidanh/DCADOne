// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>A free geometric shape or image graphic placed on a sheet (CORE-A4).</summary>
public sealed record SheetGraphic
{
    public required SheetGraphicId Id { get; init; }

    public required Primitive Primitive { get; init; }

    /// <summary>Optional sha256 hash of an image asset if this graphic renders an image (D-38, CORE-B6).</summary>
    public string? AssetHash { get; init; }

    public ValueDictionary<string, string> Ext { get; init; } = ValueDictionary<string, string>.Empty;
}

