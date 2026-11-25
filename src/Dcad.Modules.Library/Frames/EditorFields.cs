// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Modules.Library.PlotFrames;

namespace Dcad.Modules.Library.Frames;

/// <summary>How a field of a Properties column is entered.</summary>
public enum FieldKind
{
    Text,
    Number,
    Choice,
    ReadOnly,

    /// <summary>A button: pressing it writes the field (with no text) - "Update from library", "Remove".</summary>
    Action,
}

/// <summary>What typing into a field did: the edit it makes, or why it could not.</summary>
public readonly record struct FieldWrite<T>(IEdit<T>? Edit, string? Error);

/// <summary>The two kinds of <see cref="FieldWrite{T}"/>.</summary>
public static class FieldWrites
{
    public static FieldWrite<T> Of<T>(IEdit<T>? edit) => new(edit, null);

    public static FieldWrite<T> Invalid<T>(string message) => new(null, message);
}

/// <summary>
/// One field of a Properties column: its label, how it is entered, how it reads from the state and what typing into it does. A column is
/// a table of these, so a field is added, moved or hidden by changing a table, never a window.
/// </summary>
public sealed record EditorField<T>(
    string Key,
    Func<string> Label,
    FieldKind Kind,
    Func<T, string> Read,
    Func<T, string, FieldWrite<T>> Write,
    Func<IReadOnlyList<string>>? Choices = null,
    string? Unit = null,
    Func<T, bool>? IsEnabled = null);

/// <summary>A titled group of fields.</summary>
public sealed record EditorSection<T>(string Id, Func<string> Title, IReadOnlyList<EditorField<T>> Fields);

/// <summary>Fields every editor's table uses.</summary>
public static class EditorFields
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    /// <summary>How a number is shown in a field.</summary>
    public static string Show(double value) => value.ToString("0.##", Invariant);

    /// <summary>A field for a number: read, checked against its range, made into an edit.</summary>
    public static EditorField<T> Number<T>(string key, Func<string> label, Func<T, double> read, Func<double, IEdit<T>> edit, double min, double max, string? unit = null, Func<T, bool>? enabled = null, bool whole = false) =>
        new(key, label, FieldKind.Number, s => Show(read(s)), (_, text) =>
        {
            if (!double.TryParse(text.Trim(), NumberStyles.Float, Invariant, out var value) || double.IsNaN(value) || (whole && value != Math.Floor(value)))
            {
                return FieldWrites.Invalid<T>(PlotFrameStrings.NotANumber);
            }

            return value < min || value > max
                ? FieldWrites.Invalid<T>(PlotFrameStrings.Format(PlotFrameStrings.OutOfRange, Show(min), Show(max)))
                : FieldWrites.Of(edit(value));
        }, Unit: unit, IsEnabled: enabled);

    /// <summary>A button that makes <paramref name="edit"/> of the state (null when there is nothing to do); off where <paramref name="enabled"/> says.</summary>
    public static EditorField<T> Action<T>(string key, Func<string> label, Func<T, IEdit<T>?> edit, Func<T, bool>? enabled = null) =>
        new(key, label, FieldKind.Action, _ => string.Empty, (s, _) => FieldWrites.Of(edit(s)), IsEnabled: enabled);

    /// <summary>A field shown, never typed into.</summary>
    public static EditorField<T> ReadOnly<T>(string key, Func<string> label, Func<T, string> read) => new(key, label, FieldKind.ReadOnly, read, (_, _) => default);
}
