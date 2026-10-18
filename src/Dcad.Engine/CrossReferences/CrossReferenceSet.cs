// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Engine.CrossReferences;

/// <summary>Output of <see cref="CrossReferenceBuilder.Build"/>: device and off-sheet cross-references.</summary>
public sealed class CrossReferenceSet
{
    public required ValueList<DeviceCrossReference> DeviceReferences { get; init; }

    public required ValueList<OffSheetCrossReference> OffSheetReferences { get; init; }
}
