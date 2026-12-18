// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Drawing;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>
/// ADR 0022 D4: the component editor as a host of the shared drawing controller. The controller picks, windows, drags and reshapes;
/// this host says what the drawing of the function on the canvas is - its graphics, its connection points and its property texts, by
/// the ids of <see cref="ComponentItems"/> - and makes each edit one named step of the part through the editor (a drawing the part does
/// not own is copied first, D-96). Pins and property texts are moved with the drawing but never reshaped; a pin keeps its stub.
/// </summary>
public sealed partial class PartEditorViewModel
{
    private sealed class DrawingHost(PartEditorViewModel editor) : IDrawingTarget
    {
        private const double TextHeight = 2.5;

        private (LibrarySymbol? Symbol, Part? Part, bool CanDraw) _seen;
        private IReadOnlyList<DrawingItem> _items = [];

        public IReadOnlyList<DrawingItem> Items
        {
            get
            {
                var symbol = editor.CurrentFunction?.Symbol;
                var part = editor.Session.Draft;
                var canDraw = editor.CanDraw;
                if (!ReferenceEquals(symbol, _seen.Symbol) || !ReferenceEquals(part, _seen.Part) || canDraw != _seen.CanDraw)
                {
                    _seen = (symbol, part, canDraw);
                    _items = Build(symbol, part, editor._host.Library.Catalog, canDraw);
                }

                return _items;
            }
        }

        public SnapGrid Grid => SnapGrid.Default;

        public IReadOnlyList<string> Tools => editor.CanDraw ? DrawTools.Ids : [];

        /// <summary>Only free graphics have grips: a pin's stub follows its pin, a property text has no shape to reshape.</summary>
        public bool CanReshape(DrawingItem item) =>
            ComponentItems.ItemsOf([item.Id]).Primitives.Count == 1 && item.Shape.Pin is null;

        public IReadOnlyList<string> Apply(DrawingEdit edit)
        {
            ArgumentNullException.ThrowIfNull(edit);
            var before = editor.CurrentFunction?.Symbol?.Graphics.Count ?? 0;
            var made = edit switch
            {
                AddShapes add => editor.ApplyDrawing((_, s) => SymbolEdits.AddMany(s, add.Shapes, add.Description)),
                MoveItems move => editor.ApplyDrawing((_, s) => SymbolEdits.Move(s, ComponentItems.ItemsOf(move.Ids), move.By)),
                DeleteItems delete => editor.ApplyDrawing((f, s) => SymbolEdits.Delete(s, ComponentItems.ItemsOf(delete.Ids), f.Role)),
                ReplaceShapes replace => editor.ApplyDrawing((_, s) => FunctionEdits.ChangeSymbol(replace.Description, s, x => x with
                {
                    Graphics = [.. x.Graphics.Select((g, i) => replace.Shapes.TryGetValue(Id(i), out var shape) ? shape with { Style = g.Style, Pin = g.Pin } : g)],
                })),
                DuplicateItems copy => editor.ApplyDrawing((_, s) => SymbolEdits.AddMany(
                    s,
                    [.. copy.Offsets.SelectMany(by => ComponentItems.ItemsOf(copy.Ids).Primitives.Order().Where(i => i < s.Graphics.Count).Select(i => PrimitiveGeometry.Move(s.Graphics[i], by) with { Pin = null }))],
                    copy.Description)),
                _ => false,
            };
            if (!made || edit is not (AddShapes or DuplicateItems))
            {
                return [];
            }

            var after = editor.CurrentFunction?.Symbol?.Graphics.Count ?? 0;
            return [.. Enumerable.Range(before, Math.Max(0, after - before)).Select(Id)];
        }

        private static string Id(int index) => ComponentItems.Id(ComponentItems.Primitive(index));

        private static List<DrawingItem> Build(LibrarySymbol? symbol, Part part, IPartCatalog catalog, bool canDraw)
        {
            var items = new List<DrawingItem>();
            if (symbol is null)
            {
                return items;
            }

            var access = canDraw ? DrawingItemAccess.Editable : DrawingItemAccess.Locked;
            for (var i = 0; i < symbol.Graphics.Count; i++)
            {
                items.Add(new DrawingItem(Id(i), symbol.Graphics[i], access));
            }

            // A connection point is picked at its point; listed after the graphics, so on a stub's end the pin wins.
            foreach (var pin in symbol.Pins)
            {
                items.Add(new DrawingItem(ComponentItems.Id(ComponentItems.Pin(pin.Id)), new PolylinePrimitive([pin.Position], false), access));
            }

            // A property text is picked anywhere on its sample text, as it is drawn.
            foreach (var anchor in symbol.Anchors)
            {
                var sample = ComponentScene.SampleOf(anchor.Name, part, catalog);
                var width = Math.Max(1, sample.Length) * TextHeight * 0.6;
                var x = anchor.HAlign switch
                {
                    HorizontalAlign.Center => anchor.Point.X - (width / 2),
                    HorizontalAlign.Right => anchor.Point.X - width,
                    _ => anchor.Point.X,
                };
                var shape = new TextPrimitive(new Point2(x, anchor.Point.Y - (TextHeight / 2)), sample, TextHeight);
                items.Add(new DrawingItem(ComponentItems.Id(ComponentItems.Anchor(anchor.Name)), shape, access));
            }

            return items;
        }
    }
}
