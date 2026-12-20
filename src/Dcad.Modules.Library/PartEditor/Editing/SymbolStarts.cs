// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Drawing;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>CR-52 b: what a new symbol starts from - another symbol, a box with the type's points, nothing, the shapes of a file.</summary>
public static class SymbolStarts
{
    /// <summary>The namespace of symbols people draw.</summary>
    public const string Namespace = "user.sym";

    private const double Pitch = 5;

    /// <summary>The most pins a box is drawn with.</summary>
    public const int MaxPins = 64;

    /// <summary>The id the name gives: no accents, lower case, with -2, -3… while <paramref name="taken"/>. Null for a name with
    /// nothing to make one of.</summary>
    public static SymbolRef? IdFor(string name, Func<SymbolRef, bool> taken)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(taken);
        var slug = PartStarts.Slug(WithoutAccents(name)).Replace('+', '-').Trim('-', '.', '_');
        if (slug.Length == 0)
        {
            return null;
        }

        for (var n = 1; ; n++)
        {
            var text = $"{Namespace}/{slug}" + (n == 1 ? string.Empty : "-" + n.ToString(CultureInfo.InvariantCulture));
            if (!SymbolRef.TryParse(text, out var id))
            {
                return null;
            }

            if (!taken(id))
            {
                return id;
            }
        }
    }

    /// <summary>An empty drawing.</summary>
    public static LibrarySymbol Blank(SymbolRef id, string language, string name, FunctionDefinition type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return new LibrarySymbol
        {
            Id = id,
            Names = ValueDictionary<string, string>.Empty.SetItem(language, name.Trim()),
            Function = type.Id == FunctionTypes.BlackBox ? null : type.Id,
        };
    }

    /// <summary>The drawing of <paramref name="source"/>, its pins named after the type's points.</summary>
    public static LibrarySymbol From(LibrarySymbol blank, LibrarySymbol source, FunctionDefinition type)
    {
        ArgumentNullException.ThrowIfNull(blank);
        ArgumentNullException.ThrowIfNull(source);
        return SymbolPoints.Fitted(blank with { Graphics = source.Graphics, Pins = source.Pins, Anchors = source.Anchors, Keywords = source.Keywords }, type);
    }

    /// <summary>
    /// A box with the type's points on its two sides, the first half left, the first pin at the origin; a dynamic type gets
    /// <paramref name="pins"/> of them. Names that say more than a number are written inside when there are more than two.
    /// </summary>
    public static LibrarySymbol Box(LibrarySymbol blank, FunctionDefinition type, int pins)
    {
        ArgumentNullException.ThrowIfNull(blank);
        ArgumentNullException.ThrowIfNull(type);
        var names = type.PointNames(Math.Clamp(pins, Math.Max(1, type.MinPoints ?? 1), MaxPins));
        var left = names.Take((names.Count + 1) / 2).ToList();
        var right = names.Skip(left.Count).ToList();
        var written = names.Count > 2 && names.Any(n => !n.All(char.IsAsciiDigit));
        var longest = written ? names.Max(n => n.Length) : 0;
        var width = Math.Max(10, Pitch * Math.Ceiling(((2 * longest * 1.4) + 4) / Pitch));
        var stub = PinEdits.StubLength;
        var bottom = -((Math.Max(left.Count, right.Count) - 1) * Pitch) - stub;
        var graphics = new List<Primitive> { new RectanglePrimitive(new Point2(stub, bottom), new Point2(stub + width, stub)) };
        var drawn = new List<LibrarySymbolPin>();
        void Pin(string name, int row, bool atLeft)
        {
            var y = -row * Pitch;
            var at = new Point2(atLeft ? 0 : width + (2 * stub), y);
            graphics.Add(new LinePrimitive(at, new Point2(atLeft ? stub : stub + width, y)) { Pin = name });
            if (written)
            {
                graphics.Add(new TextPrimitive(new Point2(atLeft ? stub + 1 : stub + width - 1, y - 0.75), name, 2, atLeft ? HorizontalAlign.Left : HorizontalAlign.Right) { Pin = name });
            }

            drawn.Add(new LibrarySymbolPin(name, at, atLeft ? Direction.Left : Direction.Right, type.Optional.Contains(name)));
        }

        for (var i = 0; i < left.Count; i++)
        {
            Pin(left[i], i, atLeft: true);
        }

        for (var i = 0; i < right.Count; i++)
        {
            Pin(right[i], i, atLeft: false);
        }

        return blank with { Graphics = [.. graphics], Pins = [.. drawn], Anchors = [new SymbolAnchor(SymbolAnchorNames.Tag, new Point2(0, 4))] };
    }

    /// <summary>Shapes read from a file; the pins are placed after.</summary>
    public static LibrarySymbol Shapes(LibrarySymbol blank, IEnumerable<Primitive> shapes)
    {
        ArgumentNullException.ThrowIfNull(blank);
        return blank with { Graphics = [.. shapes] };
    }

    /// <summary>Vietnamese read without its marks: "điện" is "dien" (ids, and a search typed without them).</summary>
    internal static string WithoutAccents(string text) =>
        string.Concat(text.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
}
