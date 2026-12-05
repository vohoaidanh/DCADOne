// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.IO.Project.Dto;

namespace Dcad.IO.Project.Mapping;

internal static class SymbolMapper
{
    public static SymbolFileDto ToDto(LibrarySymbol s) => new()
    {
        FormatVersion = ProjectDocument.CurrentFormatVersion,
        Id = s.Id,
        Description = Map.Text(s.Description),
        Names = Map.Strings(s.Names),
        Function = s.Function,
        Category = s.Category,
        Keywords = Map.List(s.Keywords, k => k),
        Palette = s.Palette ? null : false,
        Graphics = Map.List(s.Graphics, Map.Primitive),
        Pins = Map.List(s.Pins, p => new LibrarySymbolPinDto { Id = p.Id, Position = Map.Point(p.Position), Outward = p.Outward, Optional = Map.Flag(p.Optional), IoKind = p.IoKind }),
        Anchors = Anchors(s.Anchors),
        Revision = s.Revision,
        SourceLibrary = s.SourceLibrary,
    };

    public static LibrarySymbol FromDto(SymbolFileDto s) => new()
    {
        Id = s.Id,
        Description = s.Description ?? string.Empty,
        Names = Map.Strings(s.Names),
        Function = s.Function,
        Category = s.Category,
        Keywords = Map.List(s.Keywords, k => k),
        Palette = s.Palette ?? true,
        Graphics = Map.List(s.Graphics, Map.Primitive),
        Pins = Map.List(s.Pins, p => new LibrarySymbolPin(p.Id, Map.Point(p.Position), p.Outward, p.Optional ?? false, p.IoKind)),
        Anchors = Anchors(s.Anchors),
        Revision = s.Revision,
        SourceLibrary = s.SourceLibrary,
    };

    public static List<SymbolAnchorDto>? Anchors(ValueList<SymbolAnchor> anchors) =>
        Map.List(anchors, a => new SymbolAnchorDto { Name = a.Name, Point = Map.Point(a.Point), HAlign = Map.Value(a.HAlign, HorizontalAlign.Left) });

    public static ValueList<SymbolAnchor> Anchors(List<SymbolAnchorDto>? anchors) =>
        Map.List(anchors, a => new SymbolAnchor(a.Name, Map.Point(a.Point), a.HAlign ?? HorizontalAlign.Left));
}
