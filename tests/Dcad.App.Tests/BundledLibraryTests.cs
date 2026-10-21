// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Parts;
using Dcad.Core;

namespace Dcad.App.Tests;

/// <summary>M5-T6: the shipped library is copied next to the app and loaded as its part catalog.</summary>
public sealed class BundledLibraryTests
{
    [Fact]
    public void Load_FromTheDefaultRoot_FindsTheShippedParts()
    {
        var library = BundledLibrary.Load();

        Assert.True(library.TryGetPart(PartId.Parse("generic/micro-relay-5pin"), out var relay));
        Assert.Equal("dcad.base", relay.SourceLibrary);
    }

    [Fact]
    public void Load_FromAMissingFolder_ReturnsAnEmptyCatalog()
    {
        var library = BundledLibrary.Load(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()));

        Assert.Empty(library.Parts);
    }
}
