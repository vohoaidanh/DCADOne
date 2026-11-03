// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Tests;

/// <summary>CORE-B1: a library symbol's id is safe as a file path.</summary>
public sealed class SymbolRefTests
{
    [Fact]
    public void Parse_SplitsNamespaceAndId()
    {
        var symbol = SymbolRef.Parse("dcad.iec/relay-coil");
        Assert.Equal("dcad.iec", symbol.Namespace);
        Assert.Equal("relay-coil", symbol.Id);
        Assert.Equal("dcad.iec/relay-coil", symbol.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("coil")]
    [InlineData("/coil")]
    [InlineData("dcad/")]
    [InlineData("a/b/c")]
    [InlineData("Dcad/coil")]
    [InlineData("dcad/co il")]
    [InlineData("../coil")]
    [InlineData("dcad/..")]
    [InlineData("dcad/coil.")]
    public void TryParse_RejectsAnythingElse(string? text) => Assert.False(SymbolRef.TryParse(text, out _));

    [Fact]
    public void Default_HasEmptyParts()
    {
        Assert.Empty(default(SymbolRef).Namespace);
        Assert.Empty(default(SymbolRef).Id);
    }
}
