// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text.Json.Nodes;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.IO.Project.Tests;

/// <summary>
/// Seeded random documents that fill every field the file format stores (they need not be valid projects).
/// Numbers have at most 4 decimals, the precision the format keeps.
/// </summary>
internal sealed class RandomDocuments(int seed)
{
    private static readonly ProductGroupId[] Categories = [.. ProductGroupId.BuiltIn, ProductGroupId.Parse("dcad.panel/din-rail")];

    private static readonly string[] Words = ["K3", "Đèn pha", "x\"y", "a/b", "<&>", "tab\tnew\nline", "ü", "🚗", "1000", "z"];

    private readonly Random _r = new(seed);

    public static ProjectDocument Create(int seed) => new RandomDocuments(seed).Document();

    private ProjectDocument Document()
    {
        var harnesses = Many(3, Harness);
        var topologies = harnesses.Select(h => Topology(h.TopologyId)).ToList();
        return new ProjectDocument
        {
            Meta = new ProjectMeta { Name = Text(), Description = Maybe(Text) ?? string.Empty, Author = Maybe(Text) ?? string.Empty, CreatedAt = Date() },
            Settings = Bool() ? new ProjectSettings() : Settings(),
            Locations = ValueDictionary.FromValues(Many(4, () => new Location(Key(), Text()) { HarnessId = MaybeId(h => new HarnessId(h)) }).DistinctBy(l => l.Code), l => l.Code),
            ColorTable = ValueDictionary.FromValues(Many(4, () => new ColorDefinition(Key(), (uint)_r.Next(0, 0x1000000)) { Names = Strings() }).DistinctBy(c => c.Code), c => c.Code),
            PlotFrames = ValueDictionary.FromValues(Many(2, Template).DistinctBy(t => t.Id), t => t.Id),
            Options = ValueDictionary.FromValues(Many(3, () => new VariantOption(Key(), Maybe(Text) ?? string.Empty)).DistinctBy(o => o.Code), o => o.Code),
            Configurations = ValueDictionary.FromValues(Many(2, () => new VariantConfiguration(Key()) { OptionCodes = List(3, Key) }).DistinctBy(c => c.Name), c => c.Name),
            Revisions = List(3, () => new Revision(Text(), Date(), Maybe(Text) ?? string.Empty, Maybe(Text) ?? string.Empty) { ReleasedHarnessIds = List(2, () => new HarnessId(Id())) }),
            Devices = ValueDictionary.FromValues(Many(5, Device), d => d.Id),
            Wires = ValueDictionary.FromValues(Many(6, Wire), w => w.Id),
            Cables = ValueDictionary.FromValues(Many(2, Cable), c => c.Id),
            Networks = ValueDictionary.FromValues(Many(2, Network), n => n.Id),
            Sheets = ValueDictionary.FromValues(Many(3, Sheet), s => s.Id),
            Harnesses = ValueDictionary.FromValues(harnesses, h => h.Id),
            Topologies = ValueDictionary.FromValues(topologies, t => t.Id),
            LocalParts = ValueDictionary.FromValues(Many(3, Part).Append(Part() with { Id = PartId.Parse("nul/con.x") }).DistinctBy(p => p.Id), p => p.Id),
            LocalSymbols = ValueDictionary.FromValues(Many(2, LibrarySymbolOf).Append(LibrarySymbolOf() with { Id = SymbolRef.Parse("nul/con.x") }).DistinctBy(s => s.Id), s => s.Id),
            LocalFunctionTypes = ValueDictionary.FromValues(Many(2, () => new FunctionDefinition { Id = FunctionTypeId.Parse($"dcad/t{_r.Next(5)}"), Points = ["1", Key()], Group = Key() }).DistinctBy(t => t.Id), t => t.Id),
            LocalProductGroups = ValueDictionary.FromValues(Many(2, () => new ProductGroup { Id = ProductGroupId.Parse($"electrical/g{_r.Next(5)}"), Kind = PartKind.Device, TagPrefix = Maybe(() => "K") }).DistinctBy(g => g.Id), g => g.Id),
            ExtFiles = ValueDictionary.Create(Many(2, () => new KeyValuePair<string, string>($"plugin-{_r.Next(3)}.x/{Key().ToLowerInvariant()}.json", Json())).DistinctBy(p => p.Key)),
        };
    }

    private ProjectSettings Settings() => new()
    {
        Drawing = Bool() ? new DrawingSettings() : Drawing(),
        ColorPreset = Text(),
        WireNumbering = new WireNumbering { Scheme = Pick<WireNumberingScheme>(), Start = _r.Next(0, 5000), Prefix = Maybe(Text) ?? string.Empty },
        WireSizeDisplay = Pick<WireSizeDisplay>(),
        DefaultWireEndAllowanceMm = Number(),
        BundleFactor = Number(),
        DefaultSegmentToleranceMm = Number(),
        Print = new PrintSettings { Language = Text(), Paper = Text(), TileOverlapMm = Number() },
        DefaultPlotFrameId = Text(),
    };

    private PlotFrame Template() => new()
    {
        Id = Key(),
        Description = Maybe(Text) ?? string.Empty,
        Format = new PageFormat
        {
            Paper = Text(),
            Orientation = Pick<PaperOrientation>(),
            WidthMm = Number(),
            HeightMm = Number(),
            MarginLeftMm = Number(),
            MarginTopMm = Number(),
            MarginRightMm = Number(),
            MarginBottomMm = Number(),
            Grid = new ReferenceGrid { Columns = _r.Next(1, 20), Rows = _r.Next(1, 20), StripWidthMm = Number() },
        },
        TitleBlocks = List(2, () => new TitleBlockPlacement { Block = RandomTitleBlock(), Corner = Pick<PlacementCorner>(), OffsetXMm = Number(), OffsetYMm = Number() }),
        Elements = RandomElements(),
    };

    private TitleBlock RandomTitleBlock() => new()
    {
        Id = Key(),
        Description = Maybe(Text) ?? string.Empty,
        WidthMm = Number(),
        HeightMm = Number(),
        Elements = RandomElements(),
        Fields = List(3, Text),
    };

    private ValueList<FrameElement> RandomElements() => ValueList.From(new FrameElement[]
    {
        new LineElement { Id = Key(), X1 = Number(), Y1 = Number(), X2 = Number(), Y2 = Number(), Pen = RandomPen() },
        new RectangleElement { Id = Key() + "r", X = Number(), Y = Number(), Width = Number(), Height = Number(), Pen = RandomPen(), Filled = _r.Next(2) == 0 },
        new TextElement
        {
            Id = Key() + "t",
            X = Number(),
            Y = Number(),
            Text = Text(),
            Anchor = Pick<TextAnchor>(),
            HeightMm = Number(),
            RotationDeg = Number(),
            MaxWidthMm = Number(),
            Role = Pick<PenRole>(),
        },
        new PolylineElement
        {
            Id = Key() + "p",
            Points = [new Point2(Number(), Number()), new Point2(Number(), Number()), new Point2(Number(), Number())],
            Closed = _r.Next(2) == 0,
            Filled = _r.Next(2) == 0,
            Pen = RandomPen(),
        },
        new CircleElement { Id = Key() + "c", X = Number(), Y = Number(), Radius = Number(), Filled = _r.Next(2) == 0, Pen = RandomPen() },
        new ArcElement { Id = Key() + "a", X = Number(), Y = Number(), Radius = Number(), StartDeg = Number(), SweepDeg = Number(), Pen = RandomPen() },
    });

    private FramePen RandomPen() => new() { WidthMm = Number(), Role = Pick<PenRole>() };

    private Device Device() => new()
    {
        Id = new DeviceId(Id()),
        Tag = Text(),
        Parts = [.. Many(2, () => new DevicePart(PartRef(), _r.Next(1, 4))).DistinctBy(p => p.PartId)],
        Functions = ValueDictionary.Create(Many(2, () => new KeyValuePair<string, DeviceFunction>(Key(), new DeviceFunction
        {
            Type = FunctionTypeId.Parse($"dcad/t{_r.Next(3)}"),
            Points = ValueDictionary.Create(Many(2, () => new KeyValuePair<string, LocalPinRef>(Key(), Local())).DistinctBy(e => e.Key)),
            PartFunction = Maybe(Key),
            Values = ValueDictionary.Create(Many(2, () => new KeyValuePair<string, string>(Key(), Text())).DistinctBy(e => e.Key)),
            Signal = Maybe(Text) ?? string.Empty,
            Load = MaybeId(g => new DeviceId(g)),
            Notes = Maybe(Text) ?? string.Empty,
        })).DistinctBy(e => e.Key)),
        Values = ValueDictionary.Create(Many(2, () => new KeyValuePair<string, string>(Key(), Text())).DistinctBy(e => e.Key)),
        Description = Maybe(Text) ?? string.Empty,
        Location = Maybe(Key),
        ParentId = MaybeId(g => new DeviceId(g)),
        VariantExpr = Maybe(Text),
        PinNotes = ValueDictionary.Create(Many(2, () => new KeyValuePair<LocalPinRef, string>(Local(), Text())).DistinctBy(p => p.Key)),
        HarnessConnectors = ValueDictionary.FromValues(Many(2, Connector).DistinctBy(c => c.PortId), c => c.PortId),
        DynamicPinCount = _r.Next(0, 3),
        IoAssignments = ValueDictionary.FromValues(Many(2, Io).DistinctBy(a => a.Pin), a => a.Pin),
        Ext = Ext(),
    };

    private HarnessConnector Connector() => new()
    {
        PortId = Key(),
        Tag = Text(),
        HousingPartId = Maybe(PartRef),
        HarnessId = MaybeId(g => new HarnessId(g)),
        NodeId = MaybeId(g => new NodeId(g)),
        Cavities = ValueDictionary.Create(Many(2, () => new KeyValuePair<string, CavityAssignment>(
            Key(),
            new CavityAssignment { CavityId = Key(), TerminalPartId = Maybe(PartRef), SealPartId = Maybe(PartRef) })).DistinctBy(p => p.Key)),
        Ext = Ext(),
    };

    private IoAssignment Io() => new()
    {
        Pin = Local(),
        SignalName = Maybe(Text) ?? string.Empty,
        ConfiguredKind = Pick<IoKind>(),
        LoadDeviceId = MaybeId(g => new DeviceId(g)),
        LoadCurrentA = MaybeNumber(),
        Notes = Maybe(Text) ?? string.Empty,
    };

    private Wire Wire() => new()
    {
        Id = new WireId(Id()),
        Number = Text(),
        NumberLocked = Bool(),
        A = PinRef(),
        B = PinRef(),
        CsaMm2 = Number(),
        Color = Text(),
        WireTypePartId = Maybe(PartRef),
        SignalName = Maybe(Text),
        HarnessId = MaybeId(g => new HarnessId(g)),
        TwistGroup = Maybe(Text),
        ShieldGroup = Maybe(Text),
        CableId = MaybeId(g => new CableId(g)),
        CoreId = Maybe(Key),
        RouteViaSegments = List(3, () => new SegmentId(Id())),
        LengthOverrideMm = MaybeNumber(),
        MarkerText = Maybe(Text),
        VariantExpr = Maybe(Text),
        Ext = Ext(),
    };

    private Cable Cable() => new()
    {
        Id = new CableId(Id()),
        Tag = Text(),
        CablePartId = PartRef(),
        Cores = ValueDictionary.Create(Many(3, () => new KeyValuePair<string, WireId>(Key(), new WireId(Id()))).DistinctBy(p => p.Key)),
        ShieldA = Bool() ? PinRef() : null,
        ShieldB = Bool() ? PinRef() : null,
        HarnessId = MaybeId(g => new HarnessId(g)),
        VariantExpr = Maybe(Text),
        Ext = Ext(),
    };

    private BusNetwork Network() => new()
    {
        Id = new NetworkId(Id()),
        Name = Text(),
        Kind = Pick<BusKind>(),
        BitrateKbps = Bool() ? 500 : _r.Next(1, 10000),
        DataBitrateKbps = Bool() ? _r.Next(1, 10000) : null,
        Members = List(3, () => new BusMember(new DeviceId(Id()), Local(), Bool() ? Local() : null)),
        Terminations = List(2, () => new BusTermination(MaybeId(g => new DeviceId(g)), Number())),
        MaxStubLengthMm = MaybeNumber(),
        Ext = Ext(),
    };

    private Sheet Sheet() => new()
    {
        Id = new SheetId(Id()),
        Number = _r.Next(1, 100),
        Title = Maybe(Text) ?? string.Empty,
        PlotFrameId = Key(),
        TitleBlock = Strings(),
        Symbols = ValueDictionary.FromValues(Many(3, () => new SymbolInstance
        {
            Id = new SymbolInstanceId(Id()),
            DeviceId = new DeviceId(Id()),
            Function = Maybe(Key),
            PinSubset = List(2, Local),
            Position = Point(),
            Rotation = Pick<Rotation>(),
            Mirrored = Bool(),
            Ext = Ext(),
        }), s => s.Id),
        WireGraphics = ValueDictionary.FromValues(Many(3, () => new WireGraphic
        {
            Id = new WireGraphicId(Id()),
            WireId = new WireId(Id()),
            Start = Anchor(),
            End = Anchor(),
            Routing = WireRouting.Manual, // with or without vertices: both must come back
            Vertices = List(3, Point),
            Ext = Ext(),
        }), g => g.Id),
        Labels = ValueDictionary.FromValues(Many(2, () => new SignalLabel
        {
            Id = new SignalLabelId(Id()),
            SignalName = Text(),
            Position = Point(),
            AttachedWireId = MaybeId(g => new WireId(g)),
            Rotation = Pick<Rotation>(),
            HeightMm = Bool() ? 2.5 : Number(),
            Ext = Ext(),
        }), l => l.Id),
        Texts = ValueDictionary.FromValues(Many(2, () => new TextNote
        {
            Id = new TextNoteId(Id()),
            Text = Text(),
            Position = Point(),
            HeightMm = Bool() ? 2.5 : Number(),
            Rotation = Pick<Rotation>(),
            HAlign = Pick<HorizontalAlign>(),
            VAlign = Pick<VerticalAlign>(),
            Bold = Bool(),
            Italic = Bool(),
            Framed = Bool(),
            Ext = Ext(),
        }), t => t.Id),
        Graphics = ValueDictionary.FromValues(Many(2, () => new SheetGraphic
        {
            Id = new SheetGraphicId(Id()),
            Primitive = Primitive(),
            AssetHash = Maybe(Text),
            Ext = Ext(),
        }), g => g.Id),
        Ext = Ext(),
    };

    private GraphicAnchor Anchor() =>
        Bool() ? new PinGraphicAnchor(new SymbolInstanceId(Id()), Local()) : new OffSheetAnchor(Point(), Pick<Direction>());

    private Harness Harness() => new()
    {
        Id = new HarnessId(Id()),
        Tag = Text(),
        Name = Maybe(Text) ?? string.Empty,
        PartNumber = Maybe(Text),
        TopologyId = new TopologyId(Id()),
        VariantExpr = Maybe(Text),
        Ext = Ext(),
    };

    private Topology Topology(TopologyId id) => new()
    {
        Id = id,
        Nodes = ValueDictionary.FromValues(Many(3, () => new TopologyNode
        {
            Id = new NodeId(Id()),
            Name = Maybe(Text) ?? string.Empty,
            Kind = Pick<NodeKind>(),
            Position = Point(),
            PartId = Maybe(PartRef),
            Ext = Ext(),
        }), n => n.Id),
        Segments = ValueDictionary.FromValues(Many(3, () => new Segment
        {
            Id = new SegmentId(Id()),
            NodeA = new NodeId(Id()),
            NodeB = new NodeId(Id()),
            LengthMm = Number(),
            ToleranceMm = MaybeNumber(),
            Protections = List(2, () => new Protection(Pick<ProtectionKind>())
            {
                PartId = Maybe(PartRef),
                Coverage = Maybe(Text),
                StartOffsetMm = MaybeNumber(),
                EndOffsetMm = MaybeNumber(),
            }),
            Ext = Ext(),
        }), s => s.Id),
    };

    private DrawingSettings Drawing() => new()
    {
        TagFormat = _r.Next(3) switch { 0 => DrawingSettings.TagOnly, 1 => DrawingSettings.DashTag, _ => DrawingSettings.LocationTag },
        ShowPinNumbers = Bool(),
        ShowWireNumbers = Bool(),
        ShowSignalNames = Bool(),
        ShowWireColours = Bool(),
        ShowWireSpecs = Bool(),
        GroundSymbol = GroundStyle.All[_r.Next(GroundStyle.All.Count)],
    };

    private SymbolRef SymbolRefOf() => SymbolRef.Parse($"ns{_r.Next(3)}/s{_r.Next(30)}");

    private ValueList<SymbolAnchor> Anchors() => List(2, () => new SymbolAnchor(Key(), Point(), Pick<HorizontalAlign>()));

    private LibrarySymbol LibrarySymbolOf() => new()
    {
        Id = SymbolRefOf(),
        Description = Maybe(Text) ?? string.Empty,
        Graphics = ValueList.From(Primitives().Select(g => Bool() ? g with { Pin = Key() } : g)),
        Pins = List(2, () => new LibrarySymbolPin(Key(), Point(), Pick<Direction>(), Bool())),
        Anchors = Anchors(),
        Revision = _r.Next(1, 9),
        SourceLibrary = Maybe(Text),
    };

    private Part Part() => new()
    {
        Id = PartRef(),
        Manufacturer = Text(),
        Mpn = Text(),
        Description = Maybe(Text) ?? string.Empty,
        Group = Categories[_r.Next(Categories.Length)],
        Properties = Strings(),
        ConnectionPoints = List(3, () => new PortDef
        {
            Id = Key(),
            Kind = Pick<PortKind>(),
            Pins = List(3, () => new PinDef
            {
                Id = Key(),
                Name = Maybe(Text) ?? string.Empty,
                Role = Pick<PinRole>(),
                Direction = Pick<PinDirection>(),
                MaxCurrentA = MaybeNumber(),
                RecommendedCsaMm2 = MaybeNumber(),
                Io = Bool()
                    ? new IoChannel
                    {
                        Kind = Pick<IoKind>(),
                        AltKinds = List(2, Pick<IoKind>),
                        MaxCurrentA = MaybeNumber(),
                        PeakCurrentA = MaybeNumber(),
                        PwmMaxHz = MaybeNumber(),
                        RangeMin = MaybeNumber(),
                        RangeMax = MaybeNumber(),
                        Unit = Maybe(Text),
                        ChannelName = Maybe(Text) ?? string.Empty,
                    }
                    : null,
            }),
            IsDynamic = Bool(),
            MatingPartIds = List(2, PartRef),
        }),
        InternalLinks = List(2, () => new InternalLink(Local(), Local(), Pick<InternalLinkKind>())),
        DynamicLinks = Pick<DynamicLinkRule>(),
        Functions = List(2, () => new PartFunction
        {
            Id = Key(),
            Type = FunctionTypes.BlackBox,
            Symbol = SymbolRefOf(),
            Points = ValueDictionary.Create(Many(2, () => new KeyValuePair<string, LocalPinRef>(Key(), Local())).DistinctBy(p => p.Key)),
        }),
        Provenance = Bool() ? new Provenance(Text()) { File = Maybe(Text), ImportedAt = Bool() ? Date() : null, License = Maybe(Text) } : null,
        Completeness = Pick<Completeness>(),
        Revision = _r.Next(1, 9),
        SourceLibrary = Maybe(Text),
        Housing = Bool()
            ? new ConnectorHousingData
            {
                Cavities = List(3, () => new CavityDef { Id = Key(), CompatibleTerminalIds = List(2, PartRef), Position = Bool() ? Point() : null, SizeMm = MaybeNumber() }),
                Gender = Pick<HousingGender>(),
                Sealed = Bool(),
                MatingHousingIds = List(2, PartRef),
                FaceOutline = Primitives(),
                FaceViewDirection = Pick<FaceViewDirection>(),
                CavityPlugPartId = Maybe(PartRef),
            }
            : null,
        Terminal = Bool()
            ? new TerminalData
            {
                Kind = Pick<TerminalKind>(),
                CsaMinMm2 = Number(),
                CsaMaxMm2 = Number(),
                InsulationDiaMinMm = MaybeNumber(),
                InsulationDiaMaxMm = MaybeNumber(),
                StripLengthMm = MaybeNumber(),
                StudSize = Maybe(Text),
                CompatibleSealIds = List(2, PartRef),
            }
            : null,
        Seal = Bool() ? new SealData(Number(), Number()) : null,
        WireType = Bool()
            ? new WireTypeData { CsaMm2 = Number(), Awg = Bool() ? _r.Next(10, 30) : null, OuterDiaMm = Number(), Standard = Maybe(Text) ?? string.Empty, Designation = Maybe(Text) ?? string.Empty, TempClass = Maybe(Text) }
            : null,
        Cable = Bool()
            ? new CableData { Cores = List(3, () => new CableCoreDef(Key(), Text(), Number())), Shielded = Bool(), OuterDiaMm = Bool() ? 0 : Number(), TwistedPairs = List(2, Local) }
            : null,
        Mechanical = Bool()
            ? new MechanicalData
            {
                WidthMm = Number(),
                HeightMm = Bool() ? 0 : Number(),
                DepthMm = Number(),
                Mounting = Pick<MountingKind>(),
                FrontView = Primitives(),
                MountingHoles = List(2, Point),
                Cutout = Primitives(),
            }
            : null,
        Ext = Ext(),
    };

    private Primitive Primitive()
    {
        Primitive p = _r.Next(8) switch
        {
            0 => new LinePrimitive(Point(), Point()),
            1 => new PolylinePrimitive(List(3, Point), Bool()),
            2 => new ArcPrimitive(Point(), Number(), Number(), Number()),
            3 => new CirclePrimitive(Point(), Number()),
            4 => new RectanglePrimitive(Point(), Point()),
            5 => new PathPrimitive(Text()),
            6 => new EllipsePrimitive(Point(), Number(), Number()),
            _ => new TextPrimitive(Point(), Text(), Number(), Pick<HorizontalAlign>(), Pick<VerticalAlign>(), Pick<Rotation>()),
        };

        if (Bool())
        {
            p = p with
            {
                Style = new PrimitiveStyle
                {
                    Stroke = Bool() ? (uint)_r.Next(0x1000000) : null,
                    StrokeWidthMm = Bool() ? Number() : null,
                    Fill = Bool() ? (uint)_r.Next(0x1000000) : null,
                    Dash = Bool() ? Pick<DashStyle>() : null,
                },
            };
        }

        return p;
    }

    private ValueList<Primitive> Primitives() => List(4, Primitive);

    private ValueDictionary<string, string> Ext() =>
        ValueDictionary.Create(Many(2, () => new KeyValuePair<string, string>($"plugin-{_r.Next(3)}.x.type{_r.Next(3)}", Json())).DistinctBy(p => p.Key));

    private string Json() =>
        JsonNode.Parse(_r.Next(4) switch
        {
            0 => "null",
            1 => """{"schemaVersion":1,"name":"Đèn é","list":[1,2.50,"x",true,null],"nested":{"b":2,"a":1}}""",
            2 => "[1,\"<tag>\",{\"k\":-0.5}]",
            _ => "\"plain\"",
        })?.ToJsonString() ?? "null";

    private ValueDictionary<string, string> Strings() =>
        ValueDictionary.Create(Many(2, () => new KeyValuePair<string, string>(Key(), Text())).DistinctBy(p => p.Key));

    private PinRef PinRef() => new(new DeviceId(Id()), Key(), Key());

    private LocalPinRef Local() => new(Key(), Key());

    private PartId PartRef() => PartId.Parse($"m{_r.Next(5)}/p-{_r.Next(1000)}.{_r.Next(10)}");

    private Point2 Point() => new(Number(), Number());

    private double Number() => _r.Next(-10_000_000, 10_000_000) / 1e4;

    private double? MaybeNumber() => Bool() ? Number() : null;

    private DateTimeOffset Date() =>
        new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero).AddTicks(_r.NextInt64(0, TimeSpan.TicksPerDay * 3650)).ToOffset(TimeSpan.FromHours(_r.Next(-12, 13)));

    private Guid Id()
    {
        Span<byte> bytes = stackalloc byte[16];
        _r.NextBytes(bytes);
        return new Guid(bytes);
    }

    private T? MaybeId<T>(Func<Guid, T> create)
        where T : struct =>
        Bool() ? create(Id()) : null;

    private string Text() => Words[_r.Next(Words.Length)] + _r.Next(100).ToString(CultureInfo.InvariantCulture);

    private string Key() => "K" + _r.Next(100_000).ToString(CultureInfo.InvariantCulture);

    private string? Maybe(Func<string> value) => Bool() ? value() : null;

    private T? Maybe<T>(Func<T> value)
        where T : struct =>
        Bool() ? value() : null;

    private bool Bool() => _r.Next(2) == 0;

    private T Pick<T>()
        where T : struct, Enum
    {
        var values = Enum.GetValues<T>();
        return values[_r.Next(values.Length)];
    }

    private List<T> Many<T>(int max, Func<T> create) => Enumerable.Range(0, _r.Next(max + 1)).Select(_ => create()).ToList();

    private ValueList<T> List<T>(int max, Func<T> create) => ValueList.From(Many(max, create));
}
