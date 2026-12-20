// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using static Dcad.Canvas.Tests.Fixture;

namespace Dcad.Canvas.Tests;

/// <summary>CR-50: a channel box on the page.</summary>
public sealed class ChannelBoxSceneTests
{
    private static readonly FunctionDefinition Input = new() { Id = FunctionTypeId.Parse("dcad/io-di"), Points = ["I"], Io = IoKind.DigitalIn };

    private static readonly FunctionDefinition Output = new() { Id = FunctionTypeId.Parse("dcad/io-do-hs"), Points = ["Q"], Io = IoKind.HighSideOut };

    private static readonly FunctionDefinition Supply = new() { Id = FunctionTypeId.Parse("dcad/io-power"), Points = ["L+", "M"], Io = IoKind.PowerIn };

    private static readonly FunctionDefinition Ground = new() { Id = FunctionTypeId.Parse("dcad/io-ground"), Points = ["M"], Io = IoKind.GroundIn };

    private static readonly Part Controller = new()
    {
        Id = PartId.Parse("test/plc"),
        Manufacturer = "Test",
        Mpn = "PLC-1",
        Group = ProductGroupId.Controller,
        ConnectionPoints = [new PortDef { Id = "A", Pins = [.. Enumerable.Range(1, 23).Select(n => new PinDef { Id = $"{n}", Role = n >= 22 ? PinRole.Ground : PinRole.Signal })] }],
        Functions =
        [
            .. Enumerable.Range(1, 10).Select(n => Function($"in{n}", Input, $"IN{n:0000}", ("I", n))),
            .. Enumerable.Range(11, 10).Select(n => Function($"out{n}", Output, $"OUT{n:0000}", ("Q", n))),
            Function("gnd", Ground, "GND1", ("M", 23)),
            Function("supply", Supply, "VBB30", ("L+", 21), ("M", 22)),
        ],
    };

    private static readonly InMemoryPartCatalog Catalog = new([Controller], functionTypes: [Input, Output, Supply, Ground]);

    private static PartFunction Function(string id, FunctionDefinition block, string name, params (string Point, int Pin)[] points) => new()
    {
        Id = id,
        Type = block.Id,
        Name = name,
        Points = ValueDictionary.Create(points.Select(p => new KeyValuePair<string, LocalPinRef>(p.Point, new("A", $"{p.Pin}")))),
    };

    [Fact]
    public void ItsTexts_StandInsideTheBox_AndNoneCoversAnother()
    {
        var texts = TextsOf([.. Controller.Functions.Select(f => new BoxFunction(f.Id))], pins: 23);
        Assert.Contains(texts, t => t is { Field: TextField.Part, Text: "PLC-1" });
        Assert.Contains(texts, t => t.Text == "IN0001");
        Assert.Contains(texts, t => t.Text == "VBB30");
        Assert.Contains(texts, t => t.Text == "DI");
        Assert.Contains(texts, t => t.Text.StartsWith("Main hydraulic", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("in1", null)]
    [InlineData("in1", BoxSide.Left)]
    [InlineData("out11", BoxSide.Right)]
    [InlineData("out11", BoxSide.Top)]
    [InlineData("supply", null)]
    [InlineData("supply", BoxSide.Left)]
    [InlineData("supply", BoxSide.Top)]
    public void ACard_SaysWhatItsChannelIs_AndNoTextCoversAnother(string function, BoxSide? side)
    {
        var texts = TextsOf([new BoxFunction(function, side)], pins: function == "supply" ? 2 : 1);
        Assert.Contains(texts, t => t.Text == "A1");
        Assert.Contains(texts, t => t.Text == function switch { "in1" => "DI", "out11" => "HS", _ => "PWR" });
        Assert.Equal(function != "supply", texts.Any(t => t.Text.StartsWith("Main hydraulic", StringComparison.Ordinal)));
    }

    /// <summary>The texts of a box on a page, where each channel but the supply has a signal and a load; none is outside, none covers another.</summary>
    private static List<SymbolTextRenderItem> TextsOf(ValueList<BoxFunction> functions, int pins)
    {
        var device = NewDevice(1, "A1", Controller.Id) with { Description = "Machine controller in the cabin" };
        var document = Empty();
        void Run(Core.Commands.IDocumentCommand command)
        {
            var result = command.Apply(document, new Core.Commands.CommandContext(Catalog));
            Assert.True(result.Succeeded, result.ToString());
            document = result.Document;
        }

        Run(new AddSheet(NewSheet(1, 1)));
        Run(new AddDevice(device));
        foreach (var (id, made) in document.Devices[D(1)].Functions.Where(f => f.Key != "supply"))
        {
            Run(new SetFunction(D(1), id, made with { Signal = "Main hydraulic pump pressure, rear", Load = D(1) }));
        }

        Run(new PlaceBox(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(100, 250), Box = functions }));

        var scene = SceneBuilder.Build(document.Sheets[S(1)], document, Catalog);
        var item = Assert.Single(scene.Items.OfType<SymbolRefRenderItem>());
        var box = item;
        var texts = scene.Items.OfType<SymbolTextRenderItem>().ToList();
        Assert.Equal(pins, scene.Items.OfType<PinMarkerRenderItem>().Count());
        Assert.All(texts, t => Assert.True(t.Bounds.MinX >= box.Bounds.MinX && t.Bounds.MaxX <= box.Bounds.MaxX && t.Bounds.MinY >= box.Bounds.MinY && t.Bounds.MaxY <= box.Bounds.MaxY, $"{t.Text} is outside"));
        foreach (var (text, i) in texts.Select((t, i) => (t, i)))
        {
            Assert.All(texts.Skip(i + 1), other => Assert.False(Overlap(text.Bounds, other.Bounds), $"'{text.Text}' covers '{other.Text}'"));
        }

        // Nor do the words of the drawing itself (INPUT, OUTPUT).
        foreach (var word in item.Symbol.Graphics.OfType<TextPrimitive>())
        {
            var (x, y, width) = (100 + word.Position.X, 250 + word.Position.Y, word.Text.Length * word.HeightMm * 0.7);
            var bounds = word.HAlign == HorizontalAlign.Right ? new Rect2(x - width, y, x, y + word.HeightMm) : new Rect2(x, y, x + width, y + word.HeightMm);
            Assert.All(texts, t => Assert.False(Overlap(bounds, t.Bounds), $"'{t.Text}' covers '{word.Text}'"));
        }

        return texts;
    }

    private static bool Overlap(Rect2 a, Rect2 b) =>
        a.MinX < b.MaxX - 0.01 && b.MinX < a.MaxX - 0.01 && a.MinY < b.MaxY - 0.01 && b.MinY < a.MaxY - 0.01;
}
