// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Tests;

/// <summary>A point of a placed symbol's own drawing on the page and back: what belongs to the symbol turns with it.</summary>
public sealed class SymbolFrameTests
{
    [Theory]
    [InlineData(Rotation.R0, false, 13, 22)]
    [InlineData(Rotation.R90, false, 8, 23)]
    [InlineData(Rotation.R180, false, 7, 18)]
    [InlineData(Rotation.R270, false, 12, 17)]
    [InlineData(Rotation.R0, true, 7, 22)]
    [InlineData(Rotation.R90, true, 8, 17)]
    public void APoint_IsMirroredTurnedAndPlaced_AndComesBack(Rotation rotation, bool mirrored, double x, double y)
    {
        var symbol = new SymbolInstance { Id = new SymbolInstanceId(Guid.NewGuid()), DeviceId = new DeviceId(Guid.NewGuid()), Position = new Point2(10, 20), Rotation = rotation, Mirrored = mirrored };

        var page = symbol.ToPage(new Point2(3, 2));

        Assert.Equal(new Point2(x, y), page);
        Assert.Equal(new Point2(3, 2), symbol.ToSymbol(page));
    }
}
