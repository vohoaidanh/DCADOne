// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Validation;

namespace Dcad.Core.Tests;

/// <summary>LB-02, CORE-F5: one catalog object whose content is swapped; caches see the swap through its revision.</summary>
public sealed class LivePartCatalogTests
{
    private static readonly Part Lamp = BuiltInParts.All.First(p => p.Id == BuiltInParts.Generic2Pin) with { Id = PartId.Parse("test/lamp"), Mpn = "lamp" };

    private static ProjectDocument WithLamp()
    {
        var document = ProjectDocument.Create("Test", new DateTimeOffset(2026, 11, 14, 0, 0, 0, TimeSpan.Zero));
        var id = new DeviceId(Guid.Parse("00000000-0000-7000-8000-000000000001"));
        return document with { Devices = document.Devices.Add(id, new Device { Id = id, Tag = "E1", Parts = DeviceParts.Only(Lamp.Id) }) };
    }

    [Fact]
    public void ASwap_ChangesWhatIsRead_ButNotTheObject()
    {
        var live = new LivePartCatalog(InMemoryPartCatalog.Empty);
        var before = live.Revision;

        live.Swap(new InMemoryPartCatalog([Lamp]));

        Assert.True(live.TryGetPart(Lamp.Id, out _));
        Assert.NotSame(before, live.Revision);
        Assert.Single(live.Parts);
    }

    [Fact]
    public void AFixedCatalog_IsItsOwnRevision()
    {
        var fixedCatalog = new InMemoryPartCatalog([Lamp]);

        Assert.Same(fixedCatalog, ((IPartCatalog)fixedCatalog).Revision);
    }

    [Fact]
    public void TheValidatorsCache_IsNotReused_AfterASwap()
    {
        var document = WithLamp();
        var live = new LivePartCatalog(InMemoryPartCatalog.Empty);
        var missing = DocumentValidator.Validate(document, live);

        live.Swap(new InMemoryPartCatalog([Lamp]));

        Assert.NotEmpty(missing);
        Assert.Empty(DocumentValidator.Validate(document, live));
    }

    [Fact]
    public void ACatalogCannotHoldItself()
    {
        var live = new LivePartCatalog(InMemoryPartCatalog.Empty);

        Assert.Throws<ArgumentException>(() => live.Swap(live));
    }
}
