// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tests;

/// <summary>Deterministic ids and document helpers shared by the Canvas tests.</summary>
internal static class Fixture
{
    public static readonly DateTimeOffset Now = new(2026, 10, 19, 0, 0, 0, TimeSpan.Zero);

    public static CommandContext Context { get; } = new(TestParts.Catalog);

    public static Guid G(int n) => Guid.Parse($"00000000-0000-7000-8000-{n:D12}");

    public static DeviceId D(int n) => new(G(n));

    public static WireId W(int n) => new(G(1000 + n));

    public static SheetId S(int n) => new(G(2000 + n));

    public static SymbolInstanceId Sym(int n) => new(G(3000 + n));

    public static WireGraphicId Gr(int n) => new(G(4000 + n));

    public static ProjectDocument Empty() => ProjectDocument.Create("Test", Now);

    public static Device NewDevice(int n, string tag, PartId part) =>
        new() { Id = D(n), Tag = tag, Parts = DeviceParts.Only(part) };

    /// <summary>A splice drawn in one place with <paramref name="points"/> points (pins P.1 … P.n).</summary>
    public static Device NewSplice(int n, string tag, int points) => ConnectionDevices.New(D(n), tag, FunctionTypes.Splice, points);

    /// <summary>A ground point drawn in one place with <paramref name="points"/> points (pins P.1 … P.n).</summary>
    public static Device NewGround(int n, string tag, int points) => ConnectionDevices.New(D(n), tag, FunctionTypes.GroundPoint, points);

    public static Wire NewWire(int n, string number, PinRef a, PinRef b) =>
        new() { Id = W(n), Number = number, A = a, B = b, CsaMm2 = 0.5, Color = "RD" };

    public static PinRef Pin(int device, string port, string pin) => new(D(device), port, pin);

    public static Sheet NewSheet(int n, int number) =>
        new() { Id = S(n), Number = number, PlotFrameId = PlotFrameDefaults.A3LandscapeId };

    /// <summary>Applies a command that must succeed.</summary>
    public static ProjectDocument Run(this ProjectDocument document, IDocumentCommand command)
    {
        var result = command.Apply(document, Context);
        Assert.True(result.Succeeded, result.ToString());
        return result.Document;
    }
}
