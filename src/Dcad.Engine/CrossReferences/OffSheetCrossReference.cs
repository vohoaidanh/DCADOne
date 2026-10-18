// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.Engine.CrossReferences;

/// <summary>
/// One off-sheet break of a wire drawing and the matching break on the other sheet, if any
/// (docs/06-harness-engine.md section 3; docs/04-domain-model.md <c>WireGraphic</c>).
/// </summary>
public sealed record OffSheetCrossReference
{
    public required SheetId Sheet { get; init; }

    public required WireGraphicId Graphic { get; init; }

    /// <summary>True when the off-sheet anchor is <see cref="WireGraphic.Start"/>, false when it is <see cref="WireGraphic.End"/>.</summary>
    public required bool AtStart { get; init; }

    public required SheetZone Location { get; init; }

    /// <summary>Where the wire continues; null when no single matching off-sheet break was found.</summary>
    public SheetZone? Target { get; init; }
}
