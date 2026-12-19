// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text;
using Dcad.Core;
using Dcad.Core.Model;
using Dcad.Modules.Library.Frames;
using Dcad.Modules.Library.PlotFrames;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.TitleBlocks;

/// <summary>
/// CR-46: putting fields on a title block and taking them off. A field is nothing but its texts - a caption and a value - so which
/// fields a block has is always read off its drawing; only a field dcad does not know is defined beside it.
/// </summary>
public static class TitleBlockFieldEdits
{
    private const double CaptionMm = 1.8;
    private const double ValueMm = 2.6;
    private const double ValueDropMm = 2.6;
    private const double PadMm = 1.5;
    private const double LeastWidthMm = 5;

    /// <summary>The caption and the value of <paramref name="field"/>, the caption's upper left corner at <paramref name="at"/>; the value is
    /// shrunk to the cell it stands in (<see cref="RoomAt"/>). One step, with the definition of an own field.</summary>
    public static IEdit<TitleBlock> Place(FrameField field, Point2 at)
    {
        ArgumentNullException.ThrowIfNull(field);
        return new Edit<TitleBlock>(PlotFrameStrings.Format(PlotFrameStrings.EditPlaceField, FrameFieldNames.Of(field)), block =>
        {
            var y = Math.Clamp(at.Y, ValueDropMm, block.HeightMm);
            var x = Math.Clamp(at.X, 0, block.WidthMm);
            var room = RoomAt(block, new Point2(x, y));
            var taken = block.Elements.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
            FrameElement[] made =
            [
                new TextElement { Id = ElementIds.Next(block.Elements, taken), X = x, Y = y, Text = CaptionOf(field), HeightMm = CaptionMm, MaxWidthMm = room, Role = PenRole.Caption },
                new TextElement { Id = ElementIds.Next(block.Elements, taken), X = x, Y = y - ValueDropMm, Text = field.Expression, HeightMm = ValueMm, MaxWidthMm = room },
            ];
            return Defined(block, field) with { Elements = [.. block.Elements, .. made] };
        });
    }

    /// <summary>The texts of <paramref name="field"/> taken off, its lines and its definition left; null when one of them prints something
    /// else too (<paramref name="shared"/> is that text), which is the user's to change.</summary>
    public static IEdit<TitleBlock>? Remove(TitleBlock block, FrameField field, out string? shared)
    {
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(field);
        var printing = block.Elements.OfType<TextElement>().Where(t => FrameFields.Prints(t.Text, field)).ToList();
        shared = printing.FirstOrDefault(t => FrameFields.Of(block with { Elements = [t] }).Count > 1)?.Text;
        if (shared is not null)
        {
            return null;
        }

        var gone = printing.Select(t => t.Id).Concat(block.Elements.OfType<TextElement>().Where(t => t.Text == CaptionOf(field)).Select(t => t.Id)).ToHashSet(StringComparer.Ordinal);
        return TitleBlockEdits.Elements.Delete(PlotFrameStrings.Format(PlotFrameStrings.EditRemoveField, FrameFieldNames.Of(field)), gone);
    }

    /// <summary>An own field defined, or defined again: its texts follow when it is now somebody else's value.</summary>
    public static IEdit<TitleBlock> Define(FrameField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return new Edit<TitleBlock>(PlotFrameStrings.Format(PlotFrameStrings.EditDefineField, FrameFieldNames.Of(field)), block =>
        {
            var before = block.OwnFields.FirstOrDefault(f => Same(f, field));
            var changed = Defined(block, field);
            return before is null ? changed : changed with
            {
                Elements = [.. changed.Elements.Select(e => e is TextElement t ? t with { Text = t.Text.Replace(before.Expression, field.Expression, StringComparison.Ordinal) } : e)],
            };
        });
    }

    /// <summary>A key for an own field called <paramref name="name"/> ("Serial no. from" - <c>SerialNoFrom</c>), one the block has not.</summary>
    public static string KeyFor(string name, TitleBlock block)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(block);
        var key = new StringBuilder();
        var starts = true;
        foreach (var c in name.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD))
        {
            if (char.IsAsciiLetterOrDigit(c) && (key.Length > 0 || char.IsAsciiLetter(c)))
            {
                key.Append(starts ? char.ToUpperInvariant(c) : c);
                starts = false;
            }
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                starts = true;
            }
        }

        var stem = key.Length == 0 ? "Field" : key.ToString(0, Math.Min(key.Length, 40));
        for (var n = 1; ; n++)
        {
            var tried = n == 1 ? stem : stem + n.ToString(CultureInfo.InvariantCulture);
            if (FrameValidator.IsOwnFieldKey(tried) && !FrameFields.Of(block).Concat(block.OwnFields).Any(f => string.Equals(f.Key, tried, StringComparison.OrdinalIgnoreCase)))
            {
                return tried;
            }
        }
    }

    /// <summary>How wide a text that starts at <paramref name="at"/> may be: to the next upright line on its right, less a little air.</summary>
    public static double RoomAt(TitleBlock block, Point2 at)
    {
        ArgumentNullException.ThrowIfNull(block);
        var right = block.Elements.SelectMany(Uprights).Where(u => u.X > at.X + LeastWidthMm && u.From < at.Y - 0.5 && u.To >= at.Y - 0.5)
            .Select(u => u.X).Append(block.WidthMm).Min();
        return Math.Max(LeastWidthMm, right - at.X - PadMm);
    }

    private static (double X, double From, double To)[] Uprights(FrameElement element) => element switch
    {
        LineElement line when Math.Abs(line.X1 - line.X2) < 0.01 => [(line.X1, Math.Min(line.Y1, line.Y2), Math.Max(line.Y1, line.Y2))],
        RectangleElement box => [(box.X, box.Y, box.Y + box.Height), (box.X + box.Width, box.Y, box.Y + box.Height)],
        _ => [],
    };

    private static string CaptionOf(FrameField field) => "{caption." + field.Key + "}";

    private static bool Same(FrameField a, FrameField b) => string.Equals(a.Key, b.Key, StringComparison.OrdinalIgnoreCase);

    private static TitleBlock Defined(TitleBlock block, FrameField field) => field.IsStandard ? block : block with
    {
        OwnFields = block.OwnFields.Any(f => Same(f, field)) ? [.. block.OwnFields.Select(f => Same(f, field) ? field : f)] : [.. block.OwnFields, field],
    };
}
