// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Sdk.Drc;
using static Dcad.Plugins.DrcBasic.Tests.Fixture;

namespace Dcad.Plugins.DrcBasic.Tests;

/// <summary>M3-T6: DATA001-005 (docs/06-harness-engine.md section 8, ADR 0012).</summary>
public sealed class DataRulesTests
{
    [Fact]
    public void Data001_DuplicateDeviceTag_IsReported()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([NewDevice(1, "E1", TestParts.Lamp.Id), NewDevice(2, "E1", TestParts.Lamp.Id)], d => d.Id),
        };

        var issues = Check(doc, "DATA001");

        Assert.Contains(issues, i => i.RuleId == "DATA001");
    }

    [Fact]
    public void Data001_UniqueDeviceTags_AreNotReported()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([NewDevice(1, "E1", TestParts.Lamp.Id), NewDevice(2, "E2", TestParts.Lamp.Id)], d => d.Id),
        };

        var issues = Check(doc, "DATA001");

        Assert.Empty(issues);
    }

    [Fact]
    public void Data002_DeviceNotOnAnySheet_IsReported()
    {
        var doc = Empty() with { Devices = ValueDictionary.FromValues([NewDevice(1, "E1", TestParts.Lamp.Id)], d => d.Id) };

        var issues = Check(doc, "DATA002");

        Assert.Contains(issues, i => i.RuleId == "DATA002");
    }

    [Fact]
    public void Data002_DevicePlacedOnSheet_IsNotReported()
    {
        var sheet = NewSheet(1, 1) with
        {
            Symbols = ValueDictionary.FromValues([new SymbolInstance { Id = Sym(1), DeviceId = D(1) }], s => s.Id),
        };
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([NewDevice(1, "E1", TestParts.Lamp.Id)], d => d.Id),
            Sheets = ValueDictionary.FromValues([sheet], s => s.Id),
        };

        var issues = Check(doc, "DATA002");

        Assert.Empty(issues);
    }

    [Fact]
    public void Data003_UnknownWireColor_IsReported()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([NewDevice(1, "E1", TestParts.Lamp.Id), NewDevice(2, "E2", TestParts.Lamp.Id)], d => d.Id),
            Wires = ValueDictionary.FromValues([NewWire(1, "1", Pin(1, "X1", "1"), Pin(2, "X1", "1")) with { Color = "ZZ" }], w => w.Id),
        };

        var issues = Check(doc, "DATA003");

        Assert.Contains(issues, i => i.RuleId == "DATA003");
    }

    [Fact]
    public void Data003_KnownWireColor_IsNotReported()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([NewDevice(1, "E1", TestParts.Lamp.Id), NewDevice(2, "E2", TestParts.Lamp.Id)], d => d.Id),
            Wires = ValueDictionary.FromValues([NewWire(1, "1", Pin(1, "X1", "1"), Pin(2, "X1", "1")) with { Color = "RD" }], w => w.Id),
        };

        var issues = Check(doc, "DATA003");

        Assert.Empty(issues);
    }

    [Fact]
    public void Data004_UnknownLocation_IsReported()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([NewDevice(1, "E1", TestParts.Lamp.Id) with { Location = "nowhere" }], d => d.Id),
        };

        var issues = Check(doc, "DATA004");

        Assert.Contains(issues, i => i.RuleId == "DATA004");
    }

    [Fact]
    public void Data004_KnownLocation_IsNotReported()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([NewDevice(1, "E1", TestParts.Lamp.Id) with { Location = "engine_bay" }], d => d.Id),
        };

        var issues = Check(doc, "DATA004");

        Assert.Empty(issues);
    }

    [Fact]
    public void Data005_NewerLibraryRevision_IsReported()
    {
        var localPart = TestParts.NewerLibraryPart(TestParts.Lamp.Id, 1) with { SourceLibrary = "acme" };
        var catalog = new Dcad.Core.Library.InMemoryPartCatalog([TestParts.NewerLibraryPart(TestParts.Lamp.Id, 2)]);
        var doc = Empty() with { LocalParts = ValueDictionary.FromValues([localPart], p => p.Id) };

        var rule = BasicDrcRules.All.First(r => r.Id == "DATA005");
        var derived = Dcad.Engine.DerivedModel.For(doc, catalog);
        var issues = rule.Check(new Dcad.Sdk.Drc.DrcContext(doc, derived, catalog)).ToList();

        Assert.Contains(issues, i => i.RuleId == "DATA005");
    }

    [Fact]
    public void Data005_SameRevision_IsNotReported()
    {
        var localPart = TestParts.NewerLibraryPart(TestParts.Lamp.Id, 2) with { SourceLibrary = "acme" };
        var catalog = new Dcad.Core.Library.InMemoryPartCatalog([TestParts.NewerLibraryPart(TestParts.Lamp.Id, 2)]);
        var doc = Empty() with { LocalParts = ValueDictionary.FromValues([localPart], p => p.Id) };

        var rule = BasicDrcRules.All.First(r => r.Id == "DATA005");
        var derived = Dcad.Engine.DerivedModel.For(doc, catalog);
        var issues = rule.Check(new Dcad.Sdk.Drc.DrcContext(doc, derived, catalog)).ToList();

        Assert.Empty(issues);
    }

    private static readonly LibrarySymbol CoilDrawing = new()
    {
        Id = SymbolRef.Parse("test/coil"),
        Pins = [new LibrarySymbolPin("85", Point2.Origin, Direction.Left), new LibrarySymbolPin("86", new Point2(10, 0), Direction.Right)],
    };

    private static ProjectDocument Drawn(Part part, params SymbolInstance[] symbols)
    {
        var sheet1 = NewSheet(1, 1) with { Symbols = ValueDictionary.FromValues(symbols.Where((_, i) => i % 2 == 0), s => s.Id) };
        var sheet2 = NewSheet(2, 2) with { Symbols = ValueDictionary.FromValues(symbols.Where((_, i) => i % 2 == 1), s => s.Id) };
        return Empty() with
        {
            Devices = ValueDictionary.FromValues([NewDevice(1, "K1", part.Id)], d => d.Id),
            Sheets = ValueDictionary.FromValues([sheet1, sheet2], s => s.Id),
            LocalParts = ValueDictionary.FromValues([part], p => p.Id),
            LocalSymbols = ValueDictionary.FromValues([CoilDrawing], s => s.Id),
        };
    }

    [Fact]
    public void Data006_APinShownByTwoBoxes_IsReported_AndOneBoxIsNot()
    {
        var twice = Drawn(TestParts.Ecu,
            new SymbolInstance { Id = Sym(1), DeviceId = D(1) },
            new SymbolInstance { Id = Sym(2), DeviceId = D(1) });
        var once = Drawn(TestParts.Ecu, new SymbolInstance { Id = Sym(1), DeviceId = D(1) });

        Assert.Contains(Check(twice, "DATA006"), i => i.Message.Contains("K1 · X1:5", StringComparison.Ordinal));
        Assert.Empty(Check(once, "DATA006"));
    }

    [Fact]
    public void Data007_ADeviceWithoutALocation_IsANote_OneEach()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([NewDevice(1, "E1", TestParts.Lamp.Id), NewDevice(2, "E2", TestParts.Lamp.Id) with { Location = "engine_bay" }], d => d.Id),
        };

        var issue = Assert.Single(Check(doc, "DATA007"));

        Assert.Equal(DrcSeverity.Info, issue.Severity);
        Assert.Equal([$"device:{D(1)}"], issue.Subjects);
    }

    [Fact]
    public void Data008_ADeviceWithNoPart_IsANote_ButAConnectionDeviceIsNot()
    {
        // P7 (ADR 0023 §3): a device may have no part (EPLAN); the BOM lists it apart, DRC says so once. Splices and ground
        // points never have one.
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([TestParts.PartlessFuse(D(1), "F1", "20"), NewSplice(2, "SP1", 3), NewDevice(3, "E1", TestParts.Lamp.Id)], d => d.Id),
        };

        var issue = Assert.Single(Check(doc, "DATA008"));

        Assert.Equal(DrcSeverity.Info, issue.Severity);
        Assert.Equal([$"device:{D(1)}"], issue.Subjects);
    }

    [Fact]
    public void Data009_AFunctionOfThePart_TheDeviceLacks_IsReported()
    {
        // P7: a part that gained a function after the device took it (a library update) - Change part or Update parts repairs it.
        var full = DeviceParts.WithMain(Empty(), Context.Parts, NewDevice(1, "A1", TestParts.Ecu.Id), TestParts.Ecu);
        var lacking = full with { Id = D(2), Tag = "A2", Functions = full.Functions.Remove(full.Functions.Keys.First()) };
        var doc = Empty() with { Devices = ValueDictionary.FromValues([full, lacking], d => d.Id) };

        var issue = Assert.Single(Check(doc, "DATA009"));

        Assert.Equal(DrcSeverity.Warning, issue.Severity);
        Assert.Equal([$"device:{D(2)}"], issue.Subjects);
        Assert.Contains(full.Functions.Keys.First(), issue.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Data010_ThePageSaysOnceWhatItsTitleBlockLacks_AndADayOnlyOnceSomebodySigned()
    {
        var frame = PlotFrameDefaults.All[PlotFrameDefaults.A3LandscapeId] with
        {
            TitleBlocks = [new TitleBlockPlacement { Block = new TitleBlock { Id = "t", WidthMm = 50, HeightMm = 20, Elements = [new TextElement { Id = "a", X = 1, Y = 1, Text = "{CheckedBy} {CheckedDate} {Sheet.Title} {Customer}" }] } }],
        };
        Sheet Page(int n, params (string, string)[] values) => new()
        {
            Id = SheetId.New(),
            Number = n,
            Title = "x",
            PlotFrameId = frame.Id,
            TitleBlock = ValueDictionary.Create(values.Select(v => new KeyValuePair<string, string>(v.Item1, v.Item2))),
        };
        var pages = new[] { Page(1), Page(2, ("CheckedBy", "An")), Page(3, ("CheckedBy", "An"), ("CheckedDate", "2026-12-19")) };
        var doc = Empty();
        doc = doc with
        {
            PlotFrames = ValueDictionary.FromValues([frame], f => f.Id),
            Sheets = ValueDictionary.FromValues(pages, s => s.Id),
            Meta = doc.Meta with { Properties = ValueDictionary.Create([new KeyValuePair<string, string>("customer", "Fleet")]) },
        };

        var issues = Check(doc, "DATA010").ToList();

        Assert.Equal(["Page 1: the title block has no Checked by.", "Page 2: the title block has no Date checked."], issues.Select(i => i.Message));
        Assert.Equal([$"sheet:{pages[0].Id}"], issues[0].Subjects);
    }
}
