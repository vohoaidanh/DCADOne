// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using static Dcad.Canvas.Tests.Fixture;

namespace Dcad.Canvas.Tests;

/// <summary>M4-T5: PDF export via SKDocument ("PDF via SKDocument produces a valid file").</summary>
public sealed class PdfExporterTests
{
    [Fact]
    public void Export_ProducesAFileStartingWithThePdfMagicBytes()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(40, 60) }));

        var sheet = doc.Sheets[S(1)];
        var template = SheetTemplateDefaults.All[SheetTemplateDefaults.A3LandscapeId];
        var scene = SceneBuilder.Build(sheet, doc, TestParts.Catalog);

        using var stream = new MemoryStream();
        PdfExporter.Export(stream, template, sheet, scene);

        var bytes = stream.ToArray();
        Assert.True(bytes.Length > 100, "Expected a non-trivial PDF file.");
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public void Export_WithScreenOptions_StillDrawsLikePaper()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(40, 60) }));
        var sheet = doc.Sheets[S(1)];
        var template = SheetTemplateDefaults.All[SheetTemplateDefaults.A3LandscapeId];
        var scene = SceneBuilder.Build(sheet, doc, TestParts.Catalog);

        byte[] Export(RenderOptions? options)
        {
            using var stream = new MemoryStream();
            PdfExporter.Export(stream, template, sheet, scene, options);
            return stream.ToArray();
        }

        Assert.Equal(Export(null), Export(RenderOptions.Dark)); // no theme and no screen minimum width on paper (VS-03, VS-08)
    }
}
