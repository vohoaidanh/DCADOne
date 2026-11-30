// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Validation;

namespace Dcad.Core.Tests;

/// <summary>CR-35 step 8 (TB-13): a company's plot frame for new projects - the project default, copied in when the project lacks it.</summary>
public sealed class NewProjectDefaultsTests
{
    private static ProjectDocument NewProject() => ProjectDocument.Create("P", DateTimeOffset.UnixEpoch);

    [Fact]
    public void AFrameTheProjectHas_BecomesItsDefault()
    {
        var document = new NewProjectDefaults { PlotFrameId = PlotFrameDefaults.A4LandscapeId }.ApplyTo(NewProject());

        Assert.Equal(PlotFrameDefaults.A4LandscapeId, document.Settings.DefaultPlotFrameId);
    }

    [Fact]
    public void ALibraryFrame_IsCopiedIn_WithoutItsLibrary_AndBecomesTheDefault()
    {
        var company = PlotFrameDefaults.Shipped[PlotFrameDefaults.A3LandscapeId] with { Id = "acme/a3", SourceLibrary = "acme" };

        var document = new NewProjectDefaults { PlotFrameId = "acme/a3" }.ApplyTo(NewProject(), [company]);

        Assert.Equal("acme/a3", document.Settings.DefaultPlotFrameId);
        Assert.Null(document.PlotFrames["acme/a3"].SourceLibrary);
        Assert.Empty(DocumentValidator.Validate(document, InMemoryPartCatalog.Empty));
    }

    [Fact]
    public void AShippedFrame_TheProjectLacks_IsCopiedIn()
    {
        var document = new NewProjectDefaults { PlotFrameId = PlotFrameDefaults.A4PortraitId }.ApplyTo(NewProject());

        Assert.Equal(PlotFrameDefaults.A4PortraitId, document.Settings.DefaultPlotFrameId);
        Assert.True(document.PlotFrames.ContainsKey(PlotFrameDefaults.A4PortraitId));
    }

    [Fact]
    public void AFrameNobodyHas_LeavesTheBuiltInDefault()
    {
        var document = new NewProjectDefaults { PlotFrameId = "gone/a3" }.ApplyTo(NewProject(), []);

        Assert.Equal(PlotFrameDefaults.A3LandscapeId, document.Settings.DefaultPlotFrameId);
        Assert.False(document.PlotFrames.ContainsKey("gone/a3"));
    }
}
