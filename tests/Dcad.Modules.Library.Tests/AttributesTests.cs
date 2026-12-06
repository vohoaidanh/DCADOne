// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.Tests;

/// <summary>CR-14 slice S4 g: attributes by the category's definitions (PE-09, CORE-B7, D-79) - K-01's last steps.</summary>
public sealed class AttributesTests
{
    private static AttributeDef Def(string key, AttributeKind kind, string en, ProductGroupId category, bool required, string? unit = null) =>
        new(key, kind) { Quantity = Quantities.TryGetByUnit(unit, out var quantity) ? quantity.Id : null, Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", en)]), Categories = [category], Required = required };

    private static PartEditorViewModel Editor(string type, ProductGroupId category)
    {
        var library = Samples.Service();
        library.AttributeDefs =
        [
            Def("coilVoltage", AttributeKind.Text, "Coil voltage", ProductGroupId.Relay, true),
            Def("contactRating", AttributeKind.Text, "Contact rating", ProductGroupId.Relay, true),
            Def("ratingA", AttributeKind.Number, "Rated current", ProductGroupId.Fuse, true, "A"),
        ];
        var host = new TestHost(library);
        var draft = PartStarts.All.Single(s => s.Id == type).CreateDraft(new PartStartInput("Hella", "4RA 933 332", category));
        var session = new PartEditSession(draft, PartEditorOpening.TargetOf(host, "user.local"), isNew: true, PartEditorOpening.CheckSources(host));
        return new PartEditorViewModel(host, session);
    }

    private static EditorField Field(PartEditorViewModel editor, string key) =>
        Assert.IsType<AttributesSection>(editor.VisibleSections.Single(s => s is AttributesSection)).Fields.Single(f => f.Key == key);

    [Fact]
    public void K01_ARelay_SaysItsEmptyAttributes_AndTypingThemClearsTheChecks()
    {
        var editor = Editor("relay", ProductGroupId.Relay);
        editor.Select(EditorSelection.Component);

        Assert.Equal(
            [LibraryStrings.Format(LibraryStrings.CheckAttributeEmpty, "Coil voltage"), LibraryStrings.Format(LibraryStrings.CheckAttributeEmpty, "Contact rating")],
            editor.Session.Checks.Where(c => c.Code == "ATTR_EMPTY").Select(c => c.Message));

        Field(editor, "attr:coilVoltage").Value = "12 V";
        Field(editor, "attr:contactRating").Value = "40 A";

        Assert.Equal("12 V", editor.Session.Draft.Attributes["coilVoltage"]);
        Assert.DoesNotContain(editor.Session.Checks, c => c.Code == "ATTR_EMPTY");
        Assert.Equal("40 A", Field(editor, "attr:contactRating").Value);
    }

    [Fact]
    public void ANumberAttribute_KeepsTheNumber_WithoutItsUnit_AndRefusesText()
    {
        var editor = Editor("fuse", ProductGroupId.Fuse);
        editor.Select(EditorSelection.Component);

        Field(editor, "attr:ratingA").Value = "7,5 A";
        Assert.Equal("7.5", editor.Session.Draft.Attributes["ratingA"]);

        Field(editor, "attr:ratingA").Value = "ten";
        Assert.Equal("7.5", editor.Session.Draft.Attributes["ratingA"]);
    }

    [Fact]
    public void CR19_AnAttributeAddedByNameAndValue_IsANumberOfItsQuantity_ShownOnThePageWhenAsked_AndRemovedWhole()
    {
        var editor = Editor("fuse", ProductGroupId.Fuse);
        editor.Select(EditorSelection.Component);

        Field(editor, AttributesSection.AddKey).Value = "Coil resistance = 7,2 Ω";

        var own = Assert.Single(editor.Session.Draft.OwnAttributes);
        Assert.Equal(("coil-resistance", "resistance", "7.2"), (own.Key, own.Quantity, editor.Session.Draft.Attributes[own.Key]));
        Assert.Equal("7.2 Ω", Field(editor, "attr:coil-resistance").Value);
        Assert.Contains(editor.PropertyTextChoices, c => c == "label.attr:coil-resistance"); // K can place it on the drawing

        var shown = Assert.IsType<ShownTextsSection>(editor.VisibleSections.Single(s => s is ShownTextsSection)).Fields.Single(f => f.Key == "shown:attr:coil-resistance");
        shown.IsOn = true;
        Assert.Equal(["attr:coil-resistance"], editor.Session.Draft.ShownTexts);

        Field(editor, "attr:coil-resistance").Value = string.Empty;
        Assert.Empty(editor.Session.Draft.OwnAttributes);
        Assert.False(editor.Session.Draft.Attributes.ContainsKey("coil-resistance"));
        Assert.Empty(editor.Session.Draft.ShownTexts);
    }

    [Fact]
    public void OtherAttributes_AreAddedAsKeyEqualsValue_AndRemovedByEmptyingThem()
    {
        var editor = Editor("fuse", ProductGroupId.Fuse);
        editor.Select(EditorSelection.Component);

        Field(editor, AttributesSection.AddKey).Value = "colour = black";
        Assert.Equal("black", editor.Session.Draft.Attributes["colour"]);
        Assert.Equal("colour", Field(editor, "attr:colour").Label);

        Field(editor, "attr:colour").Value = string.Empty;
        Assert.False(editor.Session.Draft.Attributes.ContainsKey("colour"));
        Assert.DoesNotContain(Assert.IsType<AttributesSection>(editor.VisibleSections.Single(s => s is AttributesSection)).Fields, f => f.Key == "attr:colour");
    }

    [Fact]
    public void CR21_TheTextStylesSection_SetsTheHeightAndColourOfAKindOfText_AndDefaultRemovesIt()
    {
        var editor = Editor("fuse", ProductGroupId.Fuse);
        editor.Select(EditorSelection.Component);
        EditorField StyleField(string key) =>
            Assert.IsType<TextStylesSection>(editor.VisibleSections.Single(s => s is TextStylesSection)).Fields.Single(f => f.Key == key);

        StyleField("style:pin.number:height").Value = "1.8";
        StyleField("style:pin.number:color").Value = "#C00000";
        Assert.Equal(new Dcad.Core.Model.TextStyle { HeightMm = 1.8, Color = 0xC00000 }, editor.Session.Draft.TextStyles["pin.number"]);

        StyleField("style:pin.number:height").Value = TextStylesSection.Default;
        StyleField("style:pin.number:color").Value = TextStylesSection.Default;
        Assert.False(editor.Session.Draft.TextStyles.ContainsKey("pin.number"));
    }

    private static EditorField TemplateField(PartEditorViewModel editor, string key) =>
        Assert.IsType<TemplateSection>(editor.VisibleSections.Single(s => s is TemplateSection)).Fields.Single(f => f.Key == key);

    [Fact]
    public void PE04_TheTemplateFields_MakeAFuseATemplate_WithItsValueAttributeUnitPresetsAndPinRating()
    {
        var editor = Editor("fuse", ProductGroupId.Fuse);
        editor.Select(EditorSelection.Component);
        Assert.Single(Assert.IsType<TemplateSection>(editor.VisibleSections.Single(s => s is TemplateSection)).Fields); // off: the switch only

        TemplateField(editor, "template").IsOn = true;
        Assert.False(TemplateField(editor, "pinRating").IsEnabled); // no value in amperes yet
        TemplateField(editor, "valueAttribute").Value = "ratingA";
        TemplateField(editor, "presets").Value = "5 7.5A 10 5";
        TemplateField(editor, "presets").Value = "5 x"; // refused: one is not a value
        TemplateField(editor, "pinRating").IsOn = true;
        TemplateField(editor, "defaultFor:dcad.iec/fuse").IsOn = true;

        var part = editor.Session.Draft;
        Assert.Equal(("ratingA", "current", true), (part.Template!.ValueAttribute, part.Template.Quantity, part.Template.PinRating));
        Assert.Equal(["5", "7.5", "10"], part.Template.Presets);
        Assert.Equal([SymbolRef.Parse("dcad.iec/fuse")], part.DefaultFor);
        Assert.Empty(PartValidator.Validate(part).Errors);

        TemplateField(editor, "template").IsOn = false;
        Assert.Null(editor.Session.Draft.Template);
    }
}
