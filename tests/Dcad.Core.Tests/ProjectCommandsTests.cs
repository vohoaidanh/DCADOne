// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Project;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Validation;
using static Dcad.Core.Tests.Fixture;
using static Dcad.Core.Tests.SampleProject;

namespace Dcad.Core.Tests;

public sealed class ProjectCommandsTests
{
    [Fact]
    public void Create_HasIsoAndIecDefaults()
    {
        var doc = Empty();

        Assert.Equal(9, doc.Locations.Count);
        Assert.True(doc.Locations.ContainsKey("front_L"));
        Assert.Equal(14, doc.ColorTable.Count);
        Assert.Equal("Đen", doc.ColorTable["BK"].Names["vi"]);
        Assert.Equal(4, doc.SheetTemplates.Count);
        var a3 = doc.SheetTemplates[SheetTemplateDefaults.A3LandscapeId];
        Assert.Equal((420.0, 297.0, 8, 6), (a3.WidthMm, a3.HeightMm, a3.ZoneColumns, a3.ZoneRows));
        Assert.Equal(11, a3.TitleBlockFields.Count);
        Assert.Equal(ProjectDocument.CurrentFormatVersion, doc.Meta.FormatVersion);
        Assert.Equal("vi", doc.Settings.Print.Language);
        AssertValid(doc);
    }

    [Fact]
    public void RenameLocation_UpdatesDevicesInOneUndoStep()
    {
        var store = new DocumentStore(Build(), Context);

        Assert.True(store.Execute(new RenameLocation("front_L", "headlamp_L")).Succeeded);

        Assert.Equal("headlamp_L", store.Current.Devices[D(Lamp1)].Location);
        Assert.False(store.Current.Locations.ContainsKey("front_L"));
        store.Undo();
        Assert.Equal("front_L", store.Current.Devices[D(Lamp1)].Location);
        Assert.Same(Build().Locations, Build().Locations);
    }

    [Fact]
    public void LocationCommands_Preconditions()
    {
        var doc = Build();

        doc.Fails(new RenameLocation("nowhere", "x"), "LOCATION_NOT_FOUND");
        doc.Fails(new RenameLocation("front_L", "front_R"), "LOCATION_ALREADY_EXISTS");
        doc.Fails(new RenameLocation("front_L", " "), "LOCATION_CODE_EMPTY");
        Assert.Same(doc, doc.Run(new RenameLocation("front_L", "front_L")));
        doc.Fails(new RemoveLocation("front_L"), "LOCATION_IN_USE");
        doc.Fails(new RemoveLocation("nowhere"), "LOCATION_NOT_FOUND");
        doc.Fails(new AddLocation(new Location("roof", "Roof")), "LOCATION_ALREADY_EXISTS");
        doc.Fails(new UpdateLocation(new Location("nowhere", "x")), "LOCATION_NOT_FOUND");
        doc.Fails(new UpdateLocation(new Location("roof", "Roof") { HarnessId = H(9) }), "LOCATION_HARNESS_MISSING");
        doc = doc.Run(new AddLocation(new Location("trailer", "Trailer"))).Run(new RemoveLocation("trailer"));
        Assert.False(doc.Locations.ContainsKey("trailer"));
    }

    [Fact]
    public void ColorTable_SetRemoveAndPresets()
    {
        var doc = Build().Run(new SetColor(new ColorDefinition("LB", 0x87CEEB)));
        Assert.True(doc.ColorTable.ContainsKey("LB"));
        doc.Fails(new SetColor(new ColorDefinition("XX", 0x1000000)), "COLOR_RGB_INVALID");
        doc.Fails(new SetColor(new ColorDefinition(" ", 0)), "COLOR_CODE_EMPTY");
        doc = doc.Run(new RemoveColor("LB"));
        doc.Fails(new RemoveColor("LB"), "COLOR_NOT_FOUND");

        var jis = doc.Run(new ApplyColorPreset(ColorPresets.JisName, ReplaceExisting: true));
        Assert.Equal(ColorPresets.Jis, jis.ColorTable);
        Assert.Equal(ColorPresets.JisName, jis.Settings.ColorPreset);

        var merged = doc.Run(new ApplyColorPreset(ColorPresets.SaeWordsName, ReplaceExisting: false));
        Assert.Equal(ColorPresets.Iec60757.Count + ColorPresets.SaeWords.Count, merged.ColorTable.Count);
        doc.Fails(new ApplyColorPreset("din", true), "PRESET_UNKNOWN");
        Assert.Null(ColorPresets.Find("din"));
        Assert.Same(ColorPresets.Iec60757, ColorPresets.Find(ColorPresets.Iec60757Name));
    }

    [Fact]
    public void SheetTemplates_CannotRemoveUsedOrDefault()
    {
        var doc = Build();

        doc.Fails(new RemoveSheetTemplate(SheetTemplateDefaults.A3LandscapeId), "TEMPLATE_IN_USE");
        doc = doc.Run(new UpdateSettings(doc.Settings with { DefaultSheetTemplateId = SheetTemplateDefaults.A2LandscapeId }));
        doc.Fails(new RemoveSheetTemplate(SheetTemplateDefaults.A2LandscapeId), "TEMPLATE_IS_DEFAULT");
        doc = doc.Run(new RemoveSheetTemplate(SheetTemplateDefaults.A1LandscapeId));
        Assert.Equal(3, doc.SheetTemplates.Count);
        doc.Fails(new RemoveSheetTemplate(SheetTemplateDefaults.A1LandscapeId), "TEMPLATE_NOT_FOUND");
        doc.Fails(new SetSheetTemplate(doc.SheetTemplates[SheetTemplateDefaults.A4LandscapeId] with { ZoneRows = 0 }), "TEMPLATE_INVALID");
        doc.Fails(new UpdateSettings(doc.Settings with { DefaultSheetTemplateId = "none" }), "SETTINGS_TEMPLATE_MISSING");
    }

    [Fact]
    public void RevisionsAndMeta()
    {
        var doc = Build().Run(new AddRevision(new Revision("A", Now, "dcad", "First release") { ReleasedHarnessIds = [H(1)] }));

        Assert.Single(doc.Revisions);
        doc.Fails(new AddRevision(new Revision("a", Now, "dcad", "again")), "REVISION_DUPLICATE");

        doc = doc.Run(new UpdateMeta(new ProjectMeta { Name = "Bus 12m", Author = "A", FormatVersion = 99 }));
        Assert.Equal("Bus 12m", doc.Meta.Name);
        Assert.Equal(ProjectDocument.CurrentFormatVersion, doc.Meta.FormatVersion);
        doc.Fails(new UpdateMeta(new ProjectMeta { Name = " " }), "PROJECT_NAME_EMPTY");
    }
}
