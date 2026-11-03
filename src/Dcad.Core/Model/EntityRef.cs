// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>Points to an entity of a given kind (used by generic commands).</summary>
public readonly record struct EntityRef(EntityKind Kind, Guid Id)
{
    public static EntityRef Of(DeviceId id) => new(EntityKind.Device, id.Value);

    public static EntityRef Of(WireId id) => new(EntityKind.Wire, id.Value);

    public static EntityRef Of(CableId id) => new(EntityKind.Cable, id.Value);

    public static EntityRef Of(HarnessId id) => new(EntityKind.Harness, id.Value);

    public static EntityRef Of(SheetId id) => new(EntityKind.Sheet, id.Value);

    public static EntityRef Of(NetworkId id) => new(EntityKind.Network, id.Value);

    public static EntityRef Of(SymbolInstanceId id) => new(EntityKind.Symbol, id.Value);

    public override string ToString() => $"{Kind.ToString().ToLowerInvariant()}:{Id:D}";
}
