// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.Tests;

/// <summary>CR-53: the channels of an ECU or a PLC are lines of a table, added by the run and changed together.</summary>
public sealed class NewPartChannelsTests
{
    private static FunctionDefinition Io(string id, IoKind kind, string[] points, string[]? optional = null, string[]? properties = null) =>
        new() { Id = FunctionTypeId.Parse("dcad/" + id), Io = kind, Points = [.. points], Optional = [.. optional ?? []], Properties = [.. properties ?? []] };

    private static readonly FunctionDefinition DigitalIn = Io("io-di", IoKind.DigitalIn, ["I"]);
    private static readonly FunctionDefinition AnalogIn = Io("io-ai", IoKind.AnalogInVoltage, ["I"]);
    private static readonly FunctionDefinition Pwm = Io("io-pwm", IoKind.PwmOut, ["Q"], properties: ["maxCurrent", "pwmMaxFrequency"]);
    private static readonly FunctionDefinition HighSide = Io("io-do-hs", IoKind.HighSideOut, ["Q"], properties: ["maxCurrent"]);
    private static readonly FunctionDefinition Can = Io("io-can", IoKind.Can, ["H", "L"]);
    private static readonly FunctionDefinition Power = Io("io-power", IoKind.PowerIn, ["L+", "M"], ["M"]);

    private static (TestHost Host, FakeLibraryService Library) Host()
    {
        var library = Samples.Service();
        library.Catalog = new InMemoryPartCatalog(
            library.Catalog.Parts, [], functionTypes: [.. Samples.Blocks, Pwm, DigitalIn, AnalogIn, HighSide, Can, Power],
            productGroups:
            [
                new ProductGroup { Id = ProductGroupId.Parse("electrical"), Kind = PartKind.Device },
                new ProductGroup { Id = ProductGroupId.Parse("electrical/control"), Functions = [FunctionTypes.BlackBox] },
                new ProductGroup { Id = ProductGroupId.Ecu },
                new ProductGroup { Id = ProductGroupId.Controller, Names = ValueDictionary<string, string>.Empty.SetItem("en", "Controller") },
            ]);
        library.AttributeDefs = [new AttributeDef("maxCurrent", AttributeKind.Number) { Quantity = Quantities.Current.Id }];
        return (new TestHost(library), library);
    }

    private static NewPartViewModel Ecu(TestHost host) => new(host, startId: "module");

    private static void Add(NewPartViewModel dialog, FunctionDefinition type, int count, string? name = null, string? pins = null, string? current = null)
    {
        var line = dialog.NewChannels;
        line.Type = line.Types.Single(t => t.Type.Id == type.Id);
        line.Count = count.ToString(System.Globalization.CultureInfo.InvariantCulture);
        line.FirstName = name ?? line.FirstName;
        line.PinsText = pins ?? line.PinsText;
        line.MaxCurrent = current ?? line.MaxCurrent;
        Assert.True(line.CanAdd, line.Preview);
        line.AddCommand.Execute(null);
    }

    private static async Task<Part> Saved(NewPartViewModel dialog, FakeLibraryService library)
    {
        (dialog.Maker, dialog.PartNumber) = ("Acme", "C50");
        Assert.Null(dialog.ToDo);
        await dialog.SaveCommand.ExecuteAsync(null);
        Assert.True(dialog.IsSaved, dialog.Error ?? dialog.ToDo);
        var part = library.SavedParts.Single().Part;
        Assert.Empty(PartValidator.Validate(part).Errors);
        Assert.Empty(FunctionTypes.CheckPart(part, id => FunctionTypes.Find(library.Catalog, id), library.AttributeDefs));
        return part;
    }

    [Theory]
    [InlineData("DI1", 16, 15, "DI16")]
    [InlineData("IN0100", 4, 3, "IN0103")]
    [InlineData("IN", 2, 1, "IN2")]
    [InlineData("IGN", 1, 0, "IGN")]
    [InlineData("X1.9", 4, 1, "X1.10")]
    public void NamesCountUp(string first, int count, int index, string expected) => Assert.Equal(expected, ChannelSeries.At(first, index, count));

    [Fact]
    public void APinList_HasRanges_WithLettersToo()
    {
        Assert.Equal(["1", "2", "3", "A7", "A8", "GND"], ChannelSeries.Pins("1..3, A7 .. A8; GND")!);
        Assert.Equal(["A1", "A2"], ChannelSeries.Pins("A1..2")!);
        Assert.Null(ChannelSeries.Pins("A1..B4"));
        Assert.Null(ChannelSeries.Pins("8..1"));
        Assert.Null(ChannelSeries.Pins("1.."));
    }

    [Fact]
    public async Task FiftyChannels_AreFourAdds()
    {
        var (host, library) = Host();
        var dialog = Ecu(host);
        Assert.True(dialog.ShowsChannels);
        Assert.Equal(LibraryStrings.PartToDoChannels, dialog.ToDo);
        Assert.Equal((DigitalIn.Id, "DI1", "1"), (dialog.NewChannels.Type!.Type.Id, dialog.NewChannels.FirstName, dialog.NewChannels.PinsText));

        Add(dialog, DigitalIn, 24);
        Assert.Equal(("DI25", "25"), (dialog.NewChannels.FirstName, dialog.NewChannels.PinsText)); // it goes on from there
        Add(dialog, AnalogIn, 8, "IN0100");
        Add(dialog, Pwm, 18, current: "2,5 A");
        Add(dialog, Can, 2, "CAN0");

        Assert.Equal(52, dialog.Channels.Count);
        Assert.Equal(54, dialog.Channels.SelectMany(c => c.Pins).Distinct().Count());
        Assert.Empty(dialog.Pieces);

        var part = await Saved(dialog, library);
        Assert.Equal((52, 54), (part.Functions.Count, part.ConnectionPoints.Single().Pins.Count));
        Assert.Equal(("in0107", "IN0107", new LocalPinRef("X1", "32")), part.Functions[31] is var f ? (f.Id, f.Name, f.Points["I"]) : default);
        Assert.All(part.Functions.Where(p => p.Type == Pwm.Id), p => Assert.Equal("2.5", p.Values["maxCurrent"]));
        Assert.Equal([("CAN1_H", PinRole.CanH), ("CAN1_L", PinRole.CanL)], part.ConnectionPoints.Single().Pins.TakeLast(2).Select(p => (p.Name, p.Role)));
        Assert.Empty(dialog.Values); // a channel's values are typed in its line
    }

    [Fact]
    public void TheLine_SaysWhatItAdds_OrWhyNot()
    {
        var (host, _) = Host();
        var dialog = Ecu(host);
        var line = dialog.NewChannels;
        Add(dialog, DigitalIn, 4);
        (line.Count, line.FirstName, line.PinsText) = ("8", "DI5", "11");
        Assert.Equal(LibraryStrings.Format(LibraryStrings.ChannelsPreview, "DI5", "DI12", "11", "18"), line.Preview);

        line.PinsText = "3";
        Assert.Equal((false, LibraryStrings.Format(LibraryStrings.ChannelsPinTaken, "3")), (line.CanAdd, line.Preview));
        line.PinsText = "11..14";
        Assert.Equal(LibraryStrings.Format(LibraryStrings.ChannelsPinCount, 8, 4), line.Preview);
        line.PinsText = "11..14, A1..A4";
        Assert.True(line.CanAdd);
        line.Count = "many";
        Assert.False(line.CanAdd);

        // A supply is on one pin, or on two with its ground.
        line.Type = line.Types.Single(t => t.Type.Id == Power.Id);
        (line.Count, line.PinsText) = ("1", "30");
        Assert.True(line.CanAdd);
        line.PinsText = "30, 29";
        line.AddCommand.Execute(null);
        Assert.Equal([("L+", new LocalPinRef("X1", "30"), null), ("M", new LocalPinRef("X1", "29"), null)], dialog.Channels[^1].Map);
    }

    [Fact]
    public void SelectedLines_ChangeTogether_AndGoTogether()
    {
        var (host, _) = Host();
        var dialog = Ecu(host);
        Add(dialog, DigitalIn, 4);
        Add(dialog, Pwm, 4, current: "2 A");
        Assert.Equal(4, dialog.PickedChannels.Count); // the run just added
        Assert.Equal((Pwm.Id, "2 A"), (dialog.PickedType!.Type.Id, dialog.PickedMaxCurrent));

        dialog.PickedType = dialog.ChannelTypes.Single(t => t.Type.Id == HighSide.Id);
        dialog.PickedMaxCurrent = "4";
        Assert.All(dialog.Channels.Skip(4), c => Assert.Equal((HighSide.Id, "4"), (c.Type.Type.Id, c.MaxCurrent)));
        dialog.PickedChannels.Insert(0, dialog.Channels[0]);
        Assert.Null(dialog.PickedType); // they differ
        dialog.PickedMaxCurrent = "lots";
        Assert.Equal(string.Empty, dialog.Channels[0].MaxCurrent);
        Assert.NotNull(dialog.ToDo);

        dialog.RemovePickedCommand.Execute(null);
        Assert.Equal(["DI2", "DI3", "DI4"], dialog.Channels.Select(c => c.Name));
        Assert.Empty(dialog.PickedChannels);
        Assert.Equal(LibraryStrings.PartToDoMaker, dialog.ToDo);
        dialog.RemoveChannelCommand.Execute(dialog.Channels[0]);
        Assert.Equal(2, dialog.Channels.Count);
    }

    [Fact]
    public async Task ThePinsOfThePlug_TypedFirst_AreGivenToTheChannels()
    {
        var (host, library) = Host();
        var dialog = Ecu(host);
        dialog.PinsText = "1..10";
        Add(dialog, DigitalIn, 8, pins: "1");
        Assert.Equal("9", dialog.NewChannels.PinsText);

        var part = await Saved(dialog, library);
        Assert.Equal((10, 8), (part.ConnectionPoints.Single().Pins.Count, part.Functions.Count));
    }

    [Fact]
    public void ALine_SaysItsMissingPin_AndAPinUsedTwice()
    {
        var (host, _) = Host();
        var dialog = Ecu(host);
        Add(dialog, Can, 1);
        Add(dialog, DigitalIn, 1);

        dialog.Channels[0].PinsText = "1";
        Assert.Equal(LibraryStrings.Format(LibraryStrings.ChannelPinsMissing, "CAN1", "H, L"), dialog.ToDo);
        dialog.Channels[0].PinsText = "1, 3";
        Assert.Equal(LibraryStrings.Format(LibraryStrings.PiecePinTwice, "3"), dialog.ToDo);
        dialog.Channels[0].PinsText = "2 1";
        Assert.Equal(LibraryStrings.PartToDoMaker, dialog.ToDo);
        Assert.Equal("2", dialog.Channels[0].Map[0].Pin.Pin);
    }

    [Fact]
    public async Task ACopiedController_KeepsWhatTheTableDoesNotShow()
    {
        var (host, library) = Host();
        var source = Samples.Part("acme/c1", "C1", "ACME", ProductGroupId.Controller, 2) with
        {
            ConnectionPoints = [new PortDef { Id = "A", Pins = [new PinDef { Id = "1", Name = "OUT01", MaxCurrentA = 2 }, new PinDef { Id = "2", Name = "plug side" }] }],
            Functions =
            [
                new PartFunction
                {
                    Id = "out-a", Type = Pwm.Id, Name = "OUT01", Points = ValueDictionary<string, LocalPinRef>.Empty.SetItem("Q", new("A", "1")), Alternatives = [HighSide.Id],
                    Values = ValueDictionary<string, string>.Empty.SetItem("maxCurrent", "2").SetItem("pwmMaxFrequency", "2000"),
                },
                new PartFunction { Id = "in-a", Type = DigitalIn.Id, Name = "IN01", Points = ValueDictionary<string, LocalPinRef>.Empty.SetItem("I", new("A", "2")) },
            ],
        };
        var dialog = new NewPartViewModel(host, source);
        Assert.Equal([("OUT01", "1", "2 A"), ("IN01", "2", "")], dialog.Channels.Select(c => (c.Name, c.PinsText, c.MaxCurrent)));

        dialog.Channels[0].Name = "Q1";
        dialog.Channels[0].PinsText = "7";
        dialog.Channels[1].Name = "S1";
        var part = await Saved(dialog, library);

        Assert.Equal(("out-a", "Q1", "2000", HighSide.Id), part.Functions[0] is var f ? (f.Id, f.Name, f.Values["pwmMaxFrequency"], f.Alternatives.Single()) : default);
        Assert.Equal([("7", "Q1", (double?)2), ("2", "plug side", null)], part.ConnectionPoints.Single().Pins.Select(p => (p.Id, p.Name, p.MaxCurrentA)));
    }

    [Fact]
    public void ACopiedChannel_SetToAKindItCouldBe_ChangesPlacesWithIt()
    {
        var function = new PartFunction
        {
            Id = "q",
            Type = Pwm.Id,
            Points = ValueDictionary<string, LocalPinRef>.Empty.SetItem("Q", new("A", "1")),
            Alternatives = [HighSide.Id],
            Symbol = SymbolRef.Parse("user.sym/q"),
            Values = ValueDictionary<string, string>.Empty.SetItem("pwmMaxFrequency", "2000"),
        };
        ChannelType[] types = [new(Pwm), new(HighSide), new(DigitalIn)];
        var line = new PartChannelViewModel(function, types[0], types, null, isNew: false, new PinNames(["A"]), () => { }) { Type = types[1] };
        var made = line.Function(null);
        Assert.Equal((HighSide.Id, Pwm.Id, 0, null), (made.Type, made.Alternatives.Single(), made.Values.Count, made.Symbol));
        line.Type = types[2];
        Assert.Empty(line.Function(null).Alternatives); // an input is on another point
    }

    [Fact]
    public async Task AChannelOfSeveralKinds_SaysWhichItMayBeSetTo_ForARunAtOnce()
    {
        var (host, library) = Host();
        var dialog = Ecu(host);
        Add(dialog, Can, 1);
        Assert.False(dialog.PickedCanBeOther); // no other kind is on H and L
        Assert.Equal(string.Empty, dialog.Channels[0].AlsoText);
        Add(dialog, HighSide, 4, current: "2 A");
        Assert.Equal("+", dialog.Channels[1].AlsoText);

        dialog.ReadAlso(null);
        var pwm = Assert.Single(dialog.AlsoChoices); // the kinds on the same point, but its own
        Assert.Equal((new ChannelType(Pwm).Name, false), (pwm.Name, pwm.IsOn));
        pwm.IsOn = true;
        Assert.All(dialog.Channels.Skip(1), c => Assert.Equal("PWM", c.AlsoText));

        // One line by itself, when it is not selected with others.
        dialog.PickedChannels.Clear();
        dialog.ReadAlso(dialog.Channels[1]);
        Assert.Same(dialog.Channels[1], Assert.Single(dialog.PickedChannels));
        dialog.AlsoChoices.Single().IsOn = false;
        dialog.PickedChannels.Add(dialog.Channels[2]);
        dialog.ReadAlso(dialog.Channels[2]);
        Assert.Equal((2, null), (dialog.PickedChannels.Count, dialog.AlsoChoices.Single().IsOn)); // one of the two may

        // Made what it could be anyway, it can be what it was.
        dialog.Channels[4].Type = dialog.ChannelTypes.Single(t => t.Type.Id == Pwm.Id);
        Assert.Equal("HS", dialog.Channels[4].AlsoText);

        var part = await Saved(dialog, library);
        Assert.Equal([[], [], [Pwm.Id], [Pwm.Id], [HighSide.Id]], part.Functions.Select(f => f.Alternatives.ToArray()));
    }

    [Fact]
    public void ADigitalOutput_IsCalledOne()
    {
        var (host, _) = Host();
        var line = Ecu(host).NewChannels;
        line.Type = line.Types.Single(t => t.Type.Id == HighSide.Id);
        Assert.Equal("DO1", line.FirstName);
    }

    [Theory]
    [InlineData("5", "X1", "5")]
    [InlineData("X2.5", "X2", "5")]
    [InlineData(".0", "X1", ".0")]
    [InlineData("M12.a.3", "M12.a", "3")] // a connector the part has
    public void APinSaysItsConnector(string text, string port, string pin)
    {
        var names = new PinNames(["X1", "M12.a"]);
        Assert.Equal(new LocalPinRef(port, pin), names.Read(text));
        Assert.Equal(new LocalPinRef(port, pin), names.Read(names.Write(new LocalPinRef(port, pin))));
        Assert.Equal(new LocalPinRef("X1", "1.1"), new PinNames(["X1"]).Read(new PinNames(["X1"]).Write(new LocalPinRef("X1", "1.1"))));
    }

    [Fact]
    public async Task ASecondConnector_IsMadeByNamingIt()
    {
        var (host, library) = Host();
        var dialog = Ecu(host);
        Add(dialog, DigitalIn, 4);
        Add(dialog, AnalogIn, 4, pins: "X2.1");
        Assert.Equal(("X2", "5"), (dialog.NewChannels.Connector, dialog.NewChannels.PinsText)); // it stays on the connector it was given
        Assert.Contains("X1 4, X2 4", dialog.ChannelsText, StringComparison.Ordinal);
        dialog.NewChannels.PinsText = "X1.3"; // the same pin as 3
        Assert.False(dialog.NewChannels.CanAdd);
        dialog.PinsText = "5, X2.9..X2.10, X3.1";

        var part = await Saved(dialog, library);
        Assert.Equal([("X1", 5), ("X2", 6), ("X3", 1)], part.ConnectionPoints.Select(p => (p.Id, p.Pins.Count)));
        Assert.Equal(new LocalPinRef("X2", "1"), part.Functions[4].Points["I"]);
        Assert.All(part.ConnectionPoints, p => Assert.Equal(PortKind.Connector, p.Kind));
    }

    [Fact]
    public async Task ACopyWithSeveralConnectors_IsChangedInTheTable_AndItsLinksFollow()
    {
        var (host, library) = Host();
        var source = Samples.Part("acme/c2", "C2", "ACME", ProductGroupId.Controller, 2) with
        {
            ConnectionPoints =
            [
                new PortDef { Id = "A", Pins = [new PinDef { Id = "1" }, new PinDef { Id = "2" }] },
                new PortDef { Id = "B", Kind = PortKind.Blade, Pins = [new PinDef { Id = "1" }, new PinDef { Id = "2", Name = "spare" }] },
            ],
            Functions =
            [
                new PartFunction { Id = "s1", Type = DigitalIn.Id, Name = "S1", Points = ValueDictionary<string, LocalPinRef>.Empty.SetItem("I", new("A", "1")) },
                new PartFunction { Id = "s2", Type = DigitalIn.Id, Name = "S2", Points = ValueDictionary<string, LocalPinRef>.Empty.SetItem("I", new("B", "1")) },
            ],
            InternalLinks = [new InternalLink(new("A", "1"), new("B", "2"), InternalLinkKind.Short)],
        };
        var dialog = new NewPartViewModel(host, source);
        Assert.Equal([("A.1", "S1"), ("B.1", "S2"), ("A.2", ""), ("B.2", "spare")], dialog.Channels.Select(c => (c.PinsText, c.Name))); // every pin is a line (CR-56)
        Assert.Equal(string.Empty, dialog.PinsText);
        Assert.Equal(("A", "2"), (dialog.NewChannels.Connector, dialog.NewChannels.PinsText)); // a pin of the copied part nothing is on

        dialog.RemoveChannelCommand.Execute(dialog.Channels[2]);
        dialog.Channels[0].PinsText = "B.7";
        Add(dialog, DigitalIn, 1, pins: "C.1");
        var part = await Saved(dialog, library);

        Assert.Equal([("B", PortKind.Blade, 3), ("C", source.ConnectionPoints[0].Kind, 1)], part.ConnectionPoints.Select(p => (p.Id, p.Kind, p.Pins.Count)));
        Assert.Equal(new InternalLink(new("B", "7"), new("B", "2"), InternalLinkKind.Short), Assert.Single(part.InternalLinks));
        Assert.Equal("spare", part.ConnectionPoints[0].Pins.Single(p => p.Id == "2").Name);
    }

    [Fact]
    public void AControllerFoundBySearch_HasTheTable_AndNoBox_ARelayHasNone()
    {
        var (host, _) = Host();
        var dialog = new NewPartViewModel(host) { KindSearch = "controller" };
        dialog.ChooseKindCommand.Execute(Assert.Single(dialog.Kinds));
        Assert.True(dialog.ShowsChannels);
        Assert.Empty(dialog.Pieces);
        Assert.Equal(ProductGroupId.Controller.Value, dialog.SelectedCategory!.Value);
        Assert.DoesNotContain(dialog.PieceTypes, t => t.Type.Io is not null);

        var relay = new NewPartViewModel(host) { KindSearch = string.Empty };
        relay.ChooseKindCommand.Execute(relay.Kinds.Single(k => k.Start.Id == "relay"));
        Assert.False(relay.ShowsChannels);
        relay.AddedType = relay.PieceTypes.Single(t => t.Type.Id == Can.Id); // a part with a channel has the table too
        Assert.True(relay.ShowsChannels);
        Assert.Equal((2, 1), (relay.Pieces.Count, relay.Channels.Count));
    }

    /// <summary>CR-56: the pin table of a datasheet pasted.</summary>
    [Fact]
    public async Task ThePinTable_IsPasted_EveryPinALine_AndWhatIsNotSaidIsAskedOnce()
    {
        var (host, library) = Host();
        var dialog = Ecu(host);
        dialog.PastePins("Pin\tName\tMax current\n1\tVBAT\t\n2\tCAN0_L\t\n3\tCAN0_H\t\n4\tDIN/AIN\t\n5\tPWM1\t2,5 A\n6\tn.c.\t\n7\tLamp left\t\n8\tHorn\t");

        Assert.Equal([("1", "VBAT"), ("3, 2", "CAN0"), ("4", "DIN/AIN"), ("5", "PWM1"), ("6", "n.c."), ("7", "Lamp left"), ("8", "Horn")], dialog.Channels.Select(c => (c.PinsText, c.Name)));
        Assert.Equal([Power.Id, Can.Id, DigitalIn.Id, Pwm.Id, PartChannels.PlainPin, PartChannels.PlainPin, PartChannels.PlainPin], dialog.Channels.Select(c => c.Type.Type.Id));
        Assert.Equal("2,5 A", dialog.Channels[3].MaxCurrent);
        Assert.Equal(["Lamp left", "Horn"], dialog.PickedChannels.Select(c => c.Name)); // the two that did not say, ready for one choice
        Assert.Equal(LibraryStrings.Format(LibraryStrings.ChannelsPastedUnknown, 8, 2), dialog.PasteText);

        Assert.Equal("6", dialog.NewChannels.PinsText); // eight in a row fit from there on: only spare pins, then new ones

        dialog.PickedType = dialog.ChannelTypes.Single(t => t.Type.Id == HighSide.Id);
        Assert.Equal("6", dialog.NewChannels.PinsText);
        dialog.PastePins("7\tLamp right\n2\tother"); // a line is changed; a pin of the bus is not taken out of it
        Assert.Equal("Lamp right", dialog.Channels[5].Name);
        Assert.Equal(LibraryStrings.Format(LibraryStrings.ChannelsPastedKept, 1, 1), dialog.PasteText);

        var part = await Saved(dialog, library);
        Assert.Equal((6, 8), (part.Functions.Count, part.ConnectionPoints.Single().Pins.Count));
        Assert.Equal([AnalogIn.Id], part.Functions.Single(f => f.Type == DigitalIn.Id).Alternatives);
        Assert.Equal("n.c.", part.ConnectionPoints.Single().Pins.Single(p => p.Id == "6").Name);
        Assert.Equal(HighSide.Id, part.Functions.Single(f => f.Name == "Lamp right").Type);
        dialog.PastePins(null);
        Assert.Equal(LibraryStrings.ChannelsPasteNothing, dialog.PasteText);
    }

    [Fact]
    public async Task ASparePin_IsALine_GivenToAChannelWhenOneIsPutOnIt()
    {
        var (host, library) = Host();
        var dialog = Ecu(host);
        var line = dialog.NewChannels;
        line.Type = line.Types.Single(t => t.IsPlain);
        (line.Connector, line.Count, line.PinsText) = ("X2", "4", "1");
        Assert.Equal((string.Empty, true), (line.FirstName, line.CanAdd));
        line.AddCommand.Execute(null);
        Assert.Equal(["X2.1", "X2.2", "X2.3", "X2.4"], dialog.Channels.Select(c => c.PinsText));

        line.PinsText = "2";
        line.Type = line.Types.Single(t => t.Type.Id == DigitalIn.Id);
        line.Count = "2";
        line.AddCommand.Execute(null);
        Assert.Equal([("X2.1", ""), ("X2.4", ""), ("X2.2", "DI1"), ("X2.3", "DI2")], dialog.Channels.Select(c => (c.PinsText, c.Name)));

        dialog.Channels[0].Type = dialog.ChannelTypes.Single(t => t.Type.Id == HighSide.Id); // or it is made one in its line
        dialog.Channels[0].Name = "Q1";
        var part = await Saved(dialog, library);
        Assert.Equal(["q1", "di1", "di2"], part.Functions.Select(f => f.Id));
        Assert.Equal(("X2", 4), (part.ConnectionPoints.Single().Id, part.ConnectionPoints.Single().Pins.Count));
    }
}
