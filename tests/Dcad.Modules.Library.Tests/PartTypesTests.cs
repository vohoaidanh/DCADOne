// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.Tests;

/// <summary>CR-14 slice S4 g: New component asks the type first (D-88, K-01, K-04, K-05); PE-10's numbering.</summary>
public sealed class PartTypesTests
{
    private static IPartStart Type(string id) => PartStarts.All.Single(s => s.Id == id);

    private static PartStartInput Input(ProductGroupId category, params (string Key, string Value)[] options) =>
        new("Hella", "4RA 933 332", category) { Options = options.ToDictionary(o => o.Key, o => o.Value) };

    [Fact]
    public void K01_TheRelayType_MakesTheIsoChangeoverRelay_CoilAndContactDrawnByTheBundledSymbols()
    {
        var relay = Type("relay").Create(Input(ProductGroupId.Relay));

        Assert.Equal(PartId.Parse("hella/4ra-933-332"), relay.Id);
        Assert.Equal(["30", "85", "86", "87", "87a"], relay.ConnectionPoints.Single().Pins.Select(p => p.Id));
        Assert.Equal([InternalLinkKind.Coil, InternalLinkKind.ContactNO, InternalLinkKind.ContactNC], relay.InternalLinks.Select(l => l.Kind));
        Assert.Equal([("coil", "dcad.iec/relay-coil"), ("contact", "dcad.iec/contact-changeover")], relay.Functions.Select(m => (m.Id, m.Symbol.Value)));
        Assert.Equal(new LocalPinRef("P", "87a"), relay.Functions[1].Points["12"]);
        Assert.Empty(PartValidator.Validate(relay).Errors);
    }

    [Fact]
    public void D100_TheGalleryGroupsTheTypes_DrawsThem_AndThePreviewSaysWhatYouGet()
    {
        var library = Samples.Service();
        library.AttributeDefs =
        [
            new AttributeDef("coilVoltage", AttributeKind.Text) { Categories = [ProductGroupId.Relay], Required = true },
            new AttributeDef("contactRating", AttributeKind.Text) { Categories = [ProductGroupId.Relay], Required = true },
        ];
        var dialog = new NewPartViewModel(new TestHost(library));

        Assert.Equal([LibraryStrings.GroupSwitching, LibraryStrings.GroupLoads, LibraryStrings.GroupWiring, LibraryStrings.GroupElectronics, LibraryStrings.GroupOtherWays],
            dialog.StartGroups.Select(g => g.Title));
        Assert.True(dialog.Starts.Single(s => s.Start.Id == "relay").HasThumbnail); // what it draws
        Assert.False(dialog.Starts.Single(s => s.Start.Id == "module").HasThumbnail); // an empty drawing: its glyph
        Assert.False(dialog.Starts.Single(s => s.Start.Id == "symbol").HasThumbnail); // nothing to draw before a symbol is chosen

        dialog.SelectStartCommand.Execute(dialog.Starts.Single(s => s.Start.Id == "relay"));

        Assert.True(dialog.Starts.Single(s => s.Start.Id == "relay").IsSelected);
        Assert.Single(dialog.Starts, s => s.IsSelected);
        Assert.True(dialog.HasPreview); // before Create, with no maker or number yet
        Assert.Equal("coil  ·  contact", dialog.PreviewRoles);
        Assert.Equal(LibraryStrings.Format(LibraryStrings.NewPartYouGet, 2, 5, 3) + "  ·  " + LibraryStrings.Format(LibraryStrings.NewPartToFill, 2), dialog.YouGet);

        dialog.SelectStartCommand.Execute(dialog.Starts.Single(s => s.Start.Id == "symbol"));
        Assert.False(dialog.HasPreview);
        Assert.Equal(LibraryStrings.NewPartNoPreview, dialog.YouGet);
    }

    [Fact]
    public void TheRelayType_WithAMakeContact_HasNo87a()
    {
        var relay = Type("relay").Create(Input(ProductGroupId.Relay, (RelayType.ContactsKey, "make")));

        Assert.Equal(["30", "85", "86", "87"], relay.ConnectionPoints.Single().Pins.Select(p => p.Id));
        Assert.Equal("dcad.iec/contact-no", relay.Functions[1].Symbol.Value);
        Assert.Equal(2, relay.InternalLinks.Count);
    }

    [Theory]
    [InlineData("relay")]
    [InlineData("fuse")]
    [InlineData("lamp")]
    [InlineData("motor")]
    [InlineData("switch")]
    [InlineData("connector")]
    [InlineData("module")]
    [InlineData("splice")]
    [InlineData("ground")]
    [InlineData("blank")]
    public void EveryType_MakesAValidPart_InItsCategory(string id)
    {
        var type = Type(id);
        var category = type.Category ?? ProductGroupId.Generic;

        var draft = type.CreateDraft(Input(category));

        Assert.Empty(PartValidator.Validate(draft.Part).Errors);
        Assert.Equal(category, draft.Part.Group);
    }

    [Fact]
    public void K05_TheConnectorType_NumbersTheCells_InThePort()
    {
        var connector = Type("connector").Create(Input(ProductGroupId.InlineConnector, ("rows", "2"), ("columns", "6"), ("order", "Snake"), ("pattern", "{r}{c}"), ("port", "X4")));

        var port = connector.ConnectionPoints.Single();
        Assert.Equal("X4", port.Id);
        Assert.Equal(["A1", "A2", "A3", "A4", "A5", "A6", "B6", "B5", "B4", "B3", "B2", "B1"], port.Pins.Select(p => p.Id));
    }

    [Fact]
    public void Numbering_TheThreeOrders_AndTheLimits()
    {
        Assert.Equal(["A1", "A2", "A3", "B1", "B2", "B3"], ConnectorNumbering.Ids(2, 3, ConnectorOrder.RowByRow, 1, "{r}{c}").Ids);
        Assert.Equal(["A1", "B1", "A2", "B2", "A3", "B3"], ConnectorNumbering.Ids(2, 3, ConnectorOrder.ColumnByColumn, 1, "{r}{c}").Ids);
        Assert.Equal(["1", "2", "3", "4", "5", "6"], ConnectorNumbering.Ids(2, 3, ConnectorOrder.Snake, 1, "{n}").Ids);
        Assert.Equal(["X10", "X11"], ConnectorNumbering.Ids(1, 2, ConnectorOrder.RowByRow, 10, "X{n}").Ids);
        Assert.Equal(LibraryStrings.ConnectorPatternRepeats, ConnectorNumbering.Ids(2, 2, ConnectorOrder.RowByRow, 1, "{r}").Error);
        Assert.Equal(LibraryStrings.ConnectorSizeInvalid, ConnectorNumbering.Ids(41, 1, ConnectorOrder.RowByRow, 1, "{n}").Error);
        Assert.Equal(LibraryStrings.ConnectorSizeInvalid, ConnectorNumbering.Ids(21, 20, ConnectorOrder.RowByRow, 1, "{n}").Error);
    }

    [Fact]
    public void K04_TheModuleType_StartsWithAnOwnEmptyDrawing_ThatTheBoxFills()
    {
        var host = new TestHost(Samples.Service());
        var draft = Type("module").CreateDraft(new PartStartInput("Bosch", "ME7-48", ProductGroupId.Ecu));
        var editor = new PartEditorViewModel(host, new PartEditSession(draft, PartEditorOpening.TargetOf(host, "user.local"), isNew: true));

        Assert.Equal("module", editor.CurrentFunction!.Role);
        Assert.True(editor.CurrentFunction.CanDraw);
        editor.PastePins("1\tKL30\tPower\n2\tGND\tGround\n3\tOUT1");
        editor.GenerateBox();

        Assert.Equal(3, editor.CurrentFunction!.Symbol!.Pins.Count);
        Assert.DoesNotContain(editor.Session.Checks, c => c.Severity == PartCheckSeverity.Error);
    }

    [Fact]
    public void NewConnector_OpensTheDialogOnTheConnectorType_ItsGridOptionsAsked()
    {
        var dialog = new NewPartViewModel(new TestHost(Samples.Service()), startId: "connector");

        Assert.Equal("connector", dialog.Start!.Start.Id);
        Assert.Contains(dialog.Options, o => o.Option.Key == "rows");
        Assert.Equal("blank", new NewPartViewModel(new TestHost(Samples.Service()), startId: "no-such-type").Start!.Start.Id);
    }

    [Fact]
    public void TheDialog_AsksTheTypeFirst_ItsOptionsAndCategoryFollow_AndABadPatternBlocksCreate()
    {
        var host = new TestHost(Samples.Service());
        var dialog = new NewPartViewModel(host) { Maker = "ACME", PartNumber = "X-12" };

        dialog.Starts.Single(s => s.Start.Id == "relay").IsSelected = true;
        Assert.Equal(ProductGroupId.Relay.Value, dialog.SelectedCategory!.Value);
        Assert.Equal([RelayType.ContactsKey], dialog.Options.Select(o => o.Option.Key));

        dialog.Starts.Single(s => s.Start.Id == "connector").IsSelected = true;
        dialog.Options.Single(o => o.Option.Key == "pattern").Value = "X";
        Assert.Equal(LibraryStrings.ConnectorPatternRepeats, dialog.StartError);
        Assert.False(dialog.CreateCommand.CanExecute(null));

        dialog.Options.Single(o => o.Option.Key == "pattern").Value = "{n}";
        dialog.CreateCommand.Execute(null);
        Assert.Equal(12, dialog.Draft!.Part.ConnectionPoints.Single().Pins.Count);
    }
}
