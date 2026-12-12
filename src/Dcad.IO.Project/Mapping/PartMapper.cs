// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.IO.Project.Dto;
using Dcad.IO.Project.Library;

namespace Dcad.IO.Project.Mapping;

/// <summary>Part files (project <c>parts/</c> and libraries) ↔ <see cref="Part"/>.</summary>
internal static class PartMapper
{
    public static PartFileDto ToDto(Part p) => new()
    {
        FormatVersion = ProjectDocument.CurrentFormatVersion,
        Id = p.Id,
        Manufacturer = p.Manufacturer,
        Mpn = p.Mpn,
        Description = Map.Text(p.Description),
        Group = p.Group,
        TagPrefix = p.TagPrefix,
        Properties = Map.Strings(p.Properties),
        FreeProperties = p.FreeProperties.Count == 0 ? null : [.. p.FreeProperties.Select(AttributeDefsFile.ToDto)],
        ShownTexts = Map.List(p.ShownTexts, s => s),
        TextStyles = Map.Styles(p.TextStyles),
        ConnectionPoints = Map.List(p.ConnectionPoints, port => new PortDto
        {
            Id = port.Id,
            Kind = port.Kind,
            Pins = Map.List(port.Pins, Pin),
            Dynamic = Map.Flag(port.IsDynamic),
            Mating = Map.Parts(port.MatingPartIds),
        }),
        InternalLinks = Map.List(p.InternalLinks, l => new InternalLinkDto { A = Map.Pin(l.A), B = Map.Pin(l.B), Kind = l.Kind }),
        DynamicLinks = Map.Value(p.DynamicLinks, DynamicLinkRule.None),
        Functions = Map.List(p.Functions, f => new PartFunctionDto
        {
            Id = f.Id,
            Type = f.Type,
            Name = Map.Text(f.Name),
            Points = Map.List(
                f.Points.OrderBy(e => e.Key, StringComparer.Ordinal),
                e => new FunctionPointDto { Point = e.Key, Port = e.Value.Port, Pin = e.Value.Pin }),
            Values = Map.Strings(f.Values),
            Alternatives = Map.List(f.Alternatives, a => a),
            Symbol = f.Symbol,
        }),
        DefaultFor = Map.List(p.DefaultFor, s => s),
        Template = p.Template is { } template
            ? new PartTemplateDto
            {
                ValueAttribute = template.ValueAttribute,
                Quantity = template.Quantity,
                Presets = Map.List(template.Presets, s => s),
                PinRating = Map.Flag(template.PinRating),
            }
            : null,
        DerivedFrom = p.DerivedFrom,
        Provenance = p.Provenance is { } v ? new ProvenanceDto { Source = v.Source, File = v.File, ImportedAt = v.ImportedAt, License = v.License } : null,
        Completeness = p.Completeness,
        Revision = p.Revision,
        SourceLibrary = p.SourceLibrary,
        Housing = p.Housing is { } h
            ? new HousingDto
            {
                Cavities = Map.List(h.Cavities, c => new CavityDefDto
                {
                    Id = c.Id,
                    Terminals = Map.Parts(c.CompatibleTerminalIds),
                    Position = c.Position is { } pos ? Map.Point(pos) : null,
                    SizeMm = c.SizeMm,
                }),
                Gender = Map.Value(h.Gender, HousingGender.Unspecified),
                Sealed = Map.Flag(h.Sealed),
                Mating = Map.Parts(h.MatingHousingIds),
                FaceOutline = Map.List(h.FaceOutline, Map.Primitive),
                FaceView = Map.Value(h.FaceViewDirection, FaceViewDirection.WireSide),
                CavityPlug = h.CavityPlugPartId,
            }
            : null,
        Terminal = p.Terminal is { } t
            ? new TerminalDto
            {
                Kind = Map.Value(t.Kind, TerminalKind.Pin),
                CsaMinMm2 = t.CsaMinMm2,
                CsaMaxMm2 = t.CsaMaxMm2,
                InsulationDiaMinMm = t.InsulationDiaMinMm,
                InsulationDiaMaxMm = t.InsulationDiaMaxMm,
                StripLengthMm = t.StripLengthMm,
                StudSize = t.StudSize,
                Seals = Map.Parts(t.CompatibleSealIds),
            }
            : null,
        Seal = p.Seal is { } seal ? new SealDto { WireDiaMinMm = seal.WireDiaMinMm, WireDiaMaxMm = seal.WireDiaMaxMm } : null,
        WireType = p.WireType is { } w
            ? new WireTypeDto
            {
                CsaMm2 = w.CsaMm2,
                Awg = w.Awg,
                OuterDiaMm = w.OuterDiaMm,
                Standard = Map.Text(w.Standard),
                Designation = Map.Text(w.Designation),
                TempClass = w.TempClass,
            }
            : null,
        Cable = p.Cable is { } c
            ? new CableDataDto
            {
                Cores = Map.List(c.Cores, core => new CableCoreDefDto { Id = core.Id, Color = core.Color, CsaMm2 = core.CsaMm2 }),
                Shielded = Map.Flag(c.Shielded),
                OuterDiaMm = Map.Number(c.OuterDiaMm, 0),
                TwistedPairs = Map.List(c.TwistedPairs, pair => new CorePairDto { A = pair.Port, B = pair.Pin }),
            }
            : null,
        Mechanical = p.Mechanical is { } m
            ? new MechanicalDto
            {
                WidthMm = Map.Number(m.WidthMm, 0),
                HeightMm = Map.Number(m.HeightMm, 0),
                DepthMm = Map.Number(m.DepthMm, 0),
                Mounting = Map.Value(m.Mounting, MountingKind.None),
                FrontView = Map.List(m.FrontView, Map.Primitive),
                MountingHoles = Map.List(m.MountingHoles, Map.Point),
                Cutout = Map.List(m.Cutout, Map.Primitive),
            }
            : null,
        Ext = Map.Ext(p.Ext),
    };

    public static Part FromDto(PartFileDto p) => new()
    {
        Id = p.Id,
        Manufacturer = p.Manufacturer,
        Mpn = p.Mpn,
        Description = p.Description ?? string.Empty,
        Group = p.Group,
        TagPrefix = p.TagPrefix,
        Properties = Map.Strings(p.Properties),
        FreeProperties = [.. (p.FreeProperties ?? []).Select(AttributeDefsFile.FromDto)],
        ShownTexts = Map.List(p.ShownTexts, s => s),
        TextStyles = Map.Styles(p.TextStyles),
        ConnectionPoints = Map.List(p.ConnectionPoints, port => new PortDef
        {
            Id = port.Id,
            Kind = port.Kind,
            Pins = Map.List(port.Pins, Pin),
            IsDynamic = port.Dynamic ?? false,
            MatingPartIds = Map.Parts(port.Mating),
        }),
        InternalLinks = Map.List(p.InternalLinks, l => new InternalLink(Map.Pin(l.A), Map.Pin(l.B), l.Kind)),
        DynamicLinks = p.DynamicLinks ?? DynamicLinkRule.None,
        Functions = Map.List(p.Functions, f => new PartFunction
        {
            Id = f.Id,
            Type = f.Type,
            Name = f.Name ?? string.Empty,
            Points = Map.Dictionary(
                (f.Points ?? []).Select(e => new KeyValuePair<string, LocalPinRef>(e.Point, new LocalPinRef(e.Port, e.Pin))),
                "function point"),
            Values = Map.Strings(f.Values),
            Alternatives = Map.List(f.Alternatives, a => a),
            Symbol = f.Symbol,
        }),
        DefaultFor = Map.List(p.DefaultFor, s => s),
        Template = p.Template is { } template
            ? new PartTemplate
            {
                ValueAttribute = template.ValueAttribute,
                Quantity = template.Quantity,
                Presets = Map.List(template.Presets, s => s),
                PinRating = template.PinRating ?? false,
            }
            : null,
        DerivedFrom = p.DerivedFrom,
        Provenance = p.Provenance is { } v ? new Provenance(v.Source) { File = v.File, ImportedAt = v.ImportedAt, License = v.License } : null,
        Completeness = p.Completeness,
        Revision = p.Revision,
        SourceLibrary = p.SourceLibrary,
        Housing = p.Housing is { } h
            ? new ConnectorHousingData
            {
                Cavities = Map.List(h.Cavities, c => new CavityDef
                {
                    Id = c.Id,
                    CompatibleTerminalIds = Map.Parts(c.Terminals),
                    Position = c.Position is { } pos ? Map.Point(pos) : null,
                    SizeMm = c.SizeMm,
                }),
                Gender = h.Gender ?? HousingGender.Unspecified,
                Sealed = h.Sealed ?? false,
                MatingHousingIds = Map.Parts(h.Mating),
                FaceOutline = Map.List(h.FaceOutline, Map.Primitive),
                FaceViewDirection = h.FaceView ?? FaceViewDirection.WireSide,
                CavityPlugPartId = h.CavityPlug,
            }
            : null,
        Terminal = p.Terminal is { } t
            ? new TerminalData
            {
                Kind = t.Kind ?? TerminalKind.Pin,
                CsaMinMm2 = t.CsaMinMm2,
                CsaMaxMm2 = t.CsaMaxMm2,
                InsulationDiaMinMm = t.InsulationDiaMinMm,
                InsulationDiaMaxMm = t.InsulationDiaMaxMm,
                StripLengthMm = t.StripLengthMm,
                StudSize = t.StudSize,
                CompatibleSealIds = Map.Parts(t.Seals),
            }
            : null,
        Seal = p.Seal is { } seal ? new SealData(seal.WireDiaMinMm, seal.WireDiaMaxMm) : null,
        WireType = p.WireType is { } w
            ? new WireTypeData
            {
                CsaMm2 = w.CsaMm2,
                Awg = w.Awg,
                OuterDiaMm = w.OuterDiaMm,
                Standard = w.Standard ?? string.Empty,
                Designation = w.Designation ?? string.Empty,
                TempClass = w.TempClass,
            }
            : null,
        Cable = p.Cable is { } c
            ? new CableData
            {
                Cores = Map.List(c.Cores, core => new CableCoreDef(core.Id, core.Color, core.CsaMm2)),
                Shielded = c.Shielded ?? false,
                OuterDiaMm = c.OuterDiaMm ?? 0,
                TwistedPairs = Map.List(c.TwistedPairs, pair => new LocalPinRef(pair.A, pair.B)),
            }
            : null,
        Mechanical = p.Mechanical is { } m
            ? new MechanicalData
            {
                WidthMm = m.WidthMm ?? 0,
                HeightMm = m.HeightMm ?? 0,
                DepthMm = m.DepthMm ?? 0,
                Mounting = m.Mounting ?? MountingKind.None,
                FrontView = Map.List(m.FrontView, Map.Primitive),
                MountingHoles = Map.List(m.MountingHoles, Map.Point),
                Cutout = Map.List(m.Cutout, Map.Primitive),
            }
            : null,
        Ext = Map.Ext(p.Ext),
    };

    private static PinDefDto Pin(PinDef pin) => new()
    {
        Id = pin.Id,
        Name = Map.Text(pin.Name),
        Role = Map.Value(pin.Role, PinRole.Signal),
        Direction = Map.Value(pin.Direction, PinDirection.Passive),
        MaxCurrentA = pin.MaxCurrentA,
        RecommendedCsaMm2 = pin.RecommendedCsaMm2,
        Io = pin.Io is { } io
            ? new IoChannelDto
            {
                Kind = io.Kind,
                AltKinds = Map.List(io.AltKinds, k => k),
                MaxCurrentA = io.MaxCurrentA,
                PeakCurrentA = io.PeakCurrentA,
                PwmMaxHz = io.PwmMaxHz,
                RangeMin = io.RangeMin,
                RangeMax = io.RangeMax,
                Unit = io.Unit,
                Channel = Map.Text(io.ChannelName),
            }
            : null,
    };

    private static PinDef Pin(PinDefDto pin) => new()
    {
        Id = pin.Id,
        Name = pin.Name ?? string.Empty,
        Role = pin.Role ?? PinRole.Signal,
        Direction = pin.Direction ?? PinDirection.Passive,
        MaxCurrentA = pin.MaxCurrentA,
        RecommendedCsaMm2 = pin.RecommendedCsaMm2,
        Io = pin.Io is { } io
            ? new IoChannel
            {
                Kind = io.Kind,
                AltKinds = Map.List(io.AltKinds, k => k),
                MaxCurrentA = io.MaxCurrentA,
                PeakCurrentA = io.PeakCurrentA,
                PwmMaxHz = io.PwmMaxHz,
                RangeMin = io.RangeMin,
                RangeMax = io.RangeMax,
                Unit = io.Unit,
                ChannelName = io.Channel ?? string.Empty,
            }
            : null,
    };
}
