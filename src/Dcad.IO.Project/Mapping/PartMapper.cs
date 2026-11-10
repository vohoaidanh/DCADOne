// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.IO.Project.Dto;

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
        Category = p.Category,
        TagPrefix = p.TagPrefix,
        Attributes = Map.Strings(p.Attributes),
        Ports = Map.List(p.Ports, port => new PortDto
        {
            Id = port.Id,
            Kind = port.Kind,
            Pins = Map.List(port.Pins, Pin),
            Dynamic = Map.Flag(port.IsDynamic),
            Mating = Map.Parts(port.MatingPartIds),
        }),
        InternalLinks = Map.List(p.InternalLinks, l => new InternalLinkDto { A = Map.Pin(l.A), B = Map.Pin(l.B), Kind = l.Kind }),
        DynamicLinks = Map.Value(p.DynamicLinks, DynamicLinkRule.None),
        Symbols = Map.List(p.Symbols, s => new SymbolDefDto
        {
            Id = s.Id,
            Graphics = Map.List(s.Graphics, Map.Primitive),
            Pins = Map.List(s.PinAnchors, a => new SymbolPinDto { Port = a.Pin.Port, Pin = a.Pin.Pin, Position = Map.Point(a.Position), Outward = a.Outward }),
            Anchors = SymbolMapper.Anchors(s.Anchors),
            Partial = Map.Flag(s.IsPartial),
        }),
        SymbolMaps = Map.List(p.SymbolMaps, m => new SymbolMapDto
        {
            Role = m.Role,
            Symbol = m.Symbol,
            Pins = Map.List(
                m.PinMap.OrderBy(e => e.Key, StringComparer.Ordinal),
                e => new SymbolMapPinDto { SymbolPin = e.Key, Port = e.Value.Port, Pin = e.Value.Pin }),
        }),
        Template = p.Template is { } template
            ? new PartTemplateDto
            {
                DefaultFor = Map.List(template.DefaultFor, s => s),
                ValueAttribute = template.ValueAttribute,
                Unit = template.Unit,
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
        Category = p.Category,
        TagPrefix = p.TagPrefix,
        Attributes = Map.Strings(p.Attributes),
        Ports = Map.List(p.Ports, port => new PortDef
        {
            Id = port.Id,
            Kind = port.Kind,
            Pins = Map.List(port.Pins, Pin),
            IsDynamic = port.Dynamic ?? false,
            MatingPartIds = Map.Parts(port.Mating),
        }),
        InternalLinks = Map.List(p.InternalLinks, l => new InternalLink(Map.Pin(l.A), Map.Pin(l.B), l.Kind)),
        DynamicLinks = p.DynamicLinks ?? DynamicLinkRule.None,
        Symbols = Map.List(p.Symbols, s => new SymbolDef
        {
            Id = s.Id,
            Graphics = Map.List(s.Graphics, Map.Primitive),
            PinAnchors = Map.List(s.Pins, a => new SymbolPinAnchor(new LocalPinRef(a.Port, a.Pin), Map.Point(a.Position), a.Outward)),
            Anchors = SymbolMapper.Anchors(s.Anchors),
            IsPartial = s.Partial ?? false,
        }),
        SymbolMaps = Map.List(p.SymbolMaps, m => new SymbolMap
        {
            Role = m.Role,
            Symbol = m.Symbol,
            PinMap = Map.Dictionary(
                (m.Pins ?? []).Select(e => new KeyValuePair<string, LocalPinRef>(e.SymbolPin, new LocalPinRef(e.Port, e.Pin))),
                "symbol pin"),
        }),
        Template = p.Template is { } template
            ? new PartTemplate
            {
                DefaultFor = Map.List(template.DefaultFor, s => s),
                ValueAttribute = template.ValueAttribute,
                Unit = template.Unit,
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
        Function = Map.Value(pin.Function, PinFunction.Signal),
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
        Function = pin.Function ?? PinFunction.Signal,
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
