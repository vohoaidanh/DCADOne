// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>A field of a page as it is listed: the field, and for a sign-off the date that stands on the same row.</summary>
public sealed record PageField(FrameField Field, FrameField? Date, bool IsPrinted)
{
    /// <summary>The value of a project's field is typed in the project, not on a page (one the page already has can be taken away).</summary>
    public bool IsEditable(Sheet sheet) => Field.Owner is not (FieldOwner.Project or FieldOwner.Automatic) || FrameFields.PageValue(sheet, Field).Length > 0;
}

/// <summary>
/// CR-46: the rows a page has - the fields its plot frame prints, and after them the values the page holds that this frame does not
/// print (kept, so changing a frame loses nothing). The Properties column and the Page properties dialog both list these.
/// The title, the type and the number are the page's whatever its frame prints, so they are not among them.
/// </summary>
public static class PageFields
{
    private static readonly string[] ThePagesOwn = [FrameFields.Title, FrameFields.DocumentType, FrameFields.SheetNumber];

    public static IReadOnlyList<PageField> Of(ProjectDocument document, Sheet sheet, PlotFrame? frame)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(sheet);
        var printed = (frame is null ? [] : FrameFields.Of(frame)).Where(f => !ThePagesOwn.Contains(f.Key)).ToList();
        var held = new List<FrameField>();
        foreach (var (key, value) in sheet.TitleBlock.OrderBy(v => v.Key, StringComparer.Ordinal))
        {
            var field = FrameFields.OfPageKey(key) ?? Definition(document, key) ?? new FrameField { Key = key };
            if (!string.IsNullOrWhiteSpace(value) && !ThePagesOwn.Contains(field.Key) && !printed.Concat(held).Any(f => f.Key == field.Key))
            {
                held.Add(field);
            }
        }

        return [.. Rows(printed, true), .. Rows(held, false)];
    }

    /// <summary>A field another frame of the project defines: its value is named even while the page's frame lacks it.</summary>
    private static FrameField? Definition(ProjectDocument document, string key) =>
        document.PlotFrames.Values.SelectMany(f => f.TitleBlocks).SelectMany(p => p.Block.OwnFields).FirstOrDefault(f => string.Equals(f.Key, key, StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<PageField> Rows(List<FrameField> fields, bool printed)
    {
        foreach (var field in fields)
        {
            if (field.DateOf is { } signed && fields.Any(f => f.Key == signed))
            {
                continue; // on the row of who signed
            }

            yield return new PageField(field, fields.FirstOrDefault(f => f.DateOf == field.Key), printed);
        }
    }
}
