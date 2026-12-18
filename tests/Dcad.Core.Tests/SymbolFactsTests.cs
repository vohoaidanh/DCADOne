// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Core.Tests;

public sealed class SymbolFactsTests
{
    private static LibrarySymbol Symbol(string id, string? function = null) =>
        new() { Id = SymbolRef.Parse(id), Function = function is null ? null : FunctionTypeId.Parse(function) };

    [Fact]
    public void TheSymbolsOfOneType_AreLetteredInTheOrderOfTheirIds()
    {
        var letters = SymbolFacts.Variants(
            [Symbol("b/lamp", "dcad/lamp"), Symbol("a/lamp", "dcad/lamp"), Symbol("a/fuse", "dcad/fuse"), Symbol("a/lamp", "dcad/lamp"), Symbol("a/box"), Symbol("b/box")]);

        Assert.Equal("a/box A, a/fuse A, a/lamp A, b/box A, b/lamp B", string.Join(", ", letters.OrderBy(l => l.Key).Select(l => $"{l.Key} {l.Value}")));
    }

    [Fact]
    public void OnlyDcadsOwnSymbols_NameAStandard()
    {
        Assert.Equal("IEC 60617", SymbolFacts.StandardOf(SymbolRef.Parse("dcad.iec/lamp")));
        Assert.Null(SymbolFacts.StandardOf(SymbolRef.Parse("user.sym/lamp")));
    }
}
