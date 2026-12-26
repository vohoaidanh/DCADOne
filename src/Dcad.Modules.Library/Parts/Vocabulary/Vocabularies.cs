// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.Parts.Vocabulary;

/// <summary>What writing a cell gives: the changed item, or why the text is not a value of the column.</summary>
public sealed record VocabularyWrite(object? Item, string? Error)
{
    public static VocabularyWrite Ok(object item) => new(item, null);

    public static VocabularyWrite Fail(string error) => new(null, error);
}

/// <summary>One column of a vocabulary table: a key, a header, how an item shows in it and how text changes an item.</summary>
public sealed class VocabularyColumn(string key, string header, Func<object, string> read, Func<object, string, VocabularyWrite> write)
{
    public string Key { get; } = key;

    public string Header { get; } = header;

    public string Read(object item) => read(item);

    public VocabularyWrite Write(object item, string text) => write(item, text ?? string.Empty);
}

/// <summary>
/// P9 (ADR 0023 §2): one kind of library vocabulary a company edits as a table - the product groups or the function types of
/// a library of its own. The library's file holds the whole list, so a save writes them all.
/// </summary>
public interface IVocabulary
{
    string Title { get; }

    IReadOnlyList<VocabularyColumn> Columns { get; }

    IReadOnlyList<object> Load(ILibraryService library, string source);

    LibraryResult Save(ILibraryService library, string source, IReadOnlyList<object> items);

    /// <summary>A new item whose id is free among <paramref name="items"/> (<c>&lt;namespace&gt;/new-1</c>).</summary>
    object NewItem(IReadOnlyList<object> items, string source);

    /// <summary>What is wrong with the items before they are written (an id twice, a type that does not hold together).</summary>
    string? Check(IReadOnlyList<object> items);
}

/// <summary>Shared column helpers of the vocabularies.</summary>
internal static class VocabularyText
{
    public static VocabularyColumn Column<T>(string key, string header, Func<T, string> read, Func<T, string, T?> write)
        where T : class =>
        new(key, header, item => read((T)item), (item, text) => write((T)item, text) is { } changed
            ? VocabularyWrite.Ok(changed)
            : VocabularyWrite.Fail(LibraryStrings.Format(LibraryStrings.PartsValueInvalid, text.Trim(), header)));

    public static ValueDictionary<string, string> Name(ValueDictionary<string, string> names, string language, string text) =>
        text.Trim().Length == 0 ? names.Remove(language) : names.SetItem(language, text.Trim());

    public static IEnumerable<string> List(string text) =>
        text.Split([',', ';'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.Ordinal);

    public static string YesNo(bool value) => value ? LibraryStrings.PartsYes : LibraryStrings.PartsNo;

    public static bool? ReadYesNo(string text) =>
        string.Equals(text.Trim(), LibraryStrings.PartsYes, StringComparison.OrdinalIgnoreCase) ? true
        : string.Equals(text.Trim(), LibraryStrings.PartsNo, StringComparison.OrdinalIgnoreCase) || text.Trim().Length == 0 ? false
        : null;
}

/// <summary>P9: the product groups of a library - id (its path), names, kind, tag prefix, fields and starting functions.</summary>
public sealed class ProductGroupVocabulary : IVocabulary
{
    public string Title => LibraryStrings.VocabularyGroups;

    public IReadOnlyList<VocabularyColumn> Columns { get; } =
    [
        VocabularyText.Column<ProductGroup>("id", LibraryStrings.FieldId, g => g.Id.Value, (g, t) => ProductGroupId.TryParse(t.Trim(), out var id) ? g with { Id = id } : null),
        VocabularyText.Column<ProductGroup>("name.en", LibraryStrings.FieldNameEn, g => g.Names.GetValueOrDefault("en") ?? string.Empty, (g, t) => g with { Names = VocabularyText.Name(g.Names, "en", t) }),
        VocabularyText.Column<ProductGroup>("name.vi", LibraryStrings.FieldNameVi, g => g.Names.GetValueOrDefault("vi") ?? string.Empty, (g, t) => g with { Names = VocabularyText.Name(g.Names, "vi", t) }),
        VocabularyText.Column<ProductGroup>("kind", LibraryStrings.VocabularyKind, g => g.Kind?.Value ?? string.Empty,
            (g, t) => t.Trim().Length == 0 ? g with { Kind = null } : PartKind.TryParse(t.Trim(), out var kind) ? g with { Kind = kind } : null),
        VocabularyText.Column<ProductGroup>("tagPrefix", LibraryStrings.FieldTagPrefix, g => g.TagPrefix ?? string.Empty,
            (g, t) => g with { TagPrefix = t.Trim().Length == 0 ? null : t.Trim().ToUpperInvariant() }),
        VocabularyText.Column<ProductGroup>("properties", LibraryStrings.VocabularyFields, g => string.Join(", ", g.Properties), (g, t) => g with { Properties = [.. VocabularyText.List(t)] }),
        VocabularyText.Column<ProductGroup>("functions", LibraryStrings.VocabularyFunctions, g => string.Join(", ", g.Functions.Select(f => f.Value)),
            (g, t) => Ids(t) is { } ids ? g with { Functions = ids } : null),
    ];

    public IReadOnlyList<object> Load(ILibraryService library, string source)
    {
        ArgumentNullException.ThrowIfNull(library);
        return [.. library.ProductGroupsOf(source)];
    }

    public LibraryResult Save(ILibraryService library, string source, IReadOnlyList<object> items)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(items);
        return library.SaveProductGroups(source, [.. items.Cast<ProductGroup>()]);
    }

    public object NewItem(IReadOnlyList<object> items, string source)
    {
        ArgumentNullException.ThrowIfNull(items);
        var taken = items.Cast<ProductGroup>().Select(g => g.Id.Value).ToHashSet(StringComparer.Ordinal);
        var number = 1;
        while (taken.Contains($"electrical/new-{number}"))
        {
            number++;
        }

        return new ProductGroup { Id = ProductGroupId.Parse($"electrical/new-{number}") };
    }

    public string? Check(IReadOnlyList<object> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return items.Cast<ProductGroup>().GroupBy(g => g.Id).FirstOrDefault(g => g.Count() > 1) is { } twice
            ? LibraryStrings.Format(LibraryStrings.VocabularyTwice, twice.Key.Value)
            : null;
    }

    private static ValueList<FunctionTypeId>? Ids(string text)
    {
        var ids = new List<FunctionTypeId>();
        foreach (var item in VocabularyText.List(text))
        {
            if (!FunctionTypeId.TryParse(item, out var id))
            {
                return null;
            }

            ids.Add(id);
        }

        return [.. ids];
    }
}

/// <summary>
/// P9: the function types (function blocks) of a library - id, names, points (or a least count), optional points,
/// links (<c>A1-A2 Coil; 11-14 ContactNO</c>), fields, main, supplies current, I/O kind, all points shorted.
/// </summary>
public sealed class FunctionTypeVocabulary : IVocabulary
{
    public string Title => LibraryStrings.VocabularyTypes;

    public IReadOnlyList<VocabularyColumn> Columns { get; } =
    [
        VocabularyText.Column<FunctionDefinition>("id", LibraryStrings.FieldId, f => f.Id.Value, (f, t) => FunctionTypeId.TryParse(t.Trim(), out var id) ? f with { Id = id } : null),
        VocabularyText.Column<FunctionDefinition>("name.en", LibraryStrings.FieldNameEn, f => f.Names.GetValueOrDefault("en") ?? string.Empty,
            (f, t) => f with { Names = VocabularyText.Name(f.Names, "en", t) }),
        VocabularyText.Column<FunctionDefinition>("name.vi", LibraryStrings.FieldNameVi, f => f.Names.GetValueOrDefault("vi") ?? string.Empty,
            (f, t) => f with { Names = VocabularyText.Name(f.Names, "vi", t) }),
        VocabularyText.Column<FunctionDefinition>("points", LibraryStrings.VocabularyPoints, f => string.Join(", ", f.Points), (f, t) => f with { Points = [.. VocabularyText.List(t)] }),
        VocabularyText.Column<FunctionDefinition>("optional", LibraryStrings.VocabularyOptional, f => string.Join(", ", f.Optional), (f, t) => f with { Optional = [.. VocabularyText.List(t)] }),
        VocabularyText.Column<FunctionDefinition>("minPoints", LibraryStrings.VocabularyMinPoints, f => f.MinPoints?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            (f, t) => t.Trim().Length == 0 ? f with { MinPoints = null }
                : int.TryParse(t.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0 ? f with { MinPoints = n } : null),
        VocabularyText.Column<FunctionDefinition>("links", LibraryStrings.VocabularyLinks, f => string.Join("; ", f.Links.Select(l => $"{l.A}-{l.B} {l.Kind}")),
            (f, t) => Links(t) is { } links ? f with { Links = links } : null),
        VocabularyText.Column<FunctionDefinition>("properties", LibraryStrings.VocabularyFields, f => string.Join(", ", f.Properties), (f, t) => f with { Properties = [.. VocabularyText.List(t)] }),
        VocabularyText.Column<FunctionDefinition>("main", LibraryStrings.VocabularyMain, f => VocabularyText.YesNo(f.Main),
            (f, t) => VocabularyText.ReadYesNo(t) is { } on ? f with { Main = on } : null),
        VocabularyText.Column<FunctionDefinition>("source", LibraryStrings.VocabularySource, f => VocabularyText.YesNo(f.Source),
            (f, t) => VocabularyText.ReadYesNo(t) is { } on ? f with { Source = on } : null),
        VocabularyText.Column<FunctionDefinition>("startsIn", LibraryStrings.VocabularyStartsIn, f => f.StartsIn?.Value ?? string.Empty,
            (f, t) => t.Trim().Length == 0 ? f with { StartsIn = null } : ProductGroupId.TryParse(t.Trim(), out var group) ? f with { StartsIn = group } : null),
        VocabularyText.Column<FunctionDefinition>("connection", LibraryStrings.VocabularyConnection, f => f.Connection?.ToString() ?? string.Empty,
            (f, t) => t.Trim().Length == 0 ? f with { Connection = null } : Enum.TryParse<PortKind>(t.Trim(), true, out var kind) && Enum.IsDefined(kind) ? f with { Connection = kind } : null),
        VocabularyText.Column<FunctionDefinition>("io", LibraryStrings.VocabularyIo, f => f.Io?.ToString() ?? string.Empty,
            (f, t) => t.Trim().Length == 0 ? f with { Io = null } : Enum.TryParse<IoKind>(t.Trim(), true, out var io) && Enum.IsDefined(io) ? f with { Io = io } : null),
        VocabularyText.Column<FunctionDefinition>("shortAll", LibraryStrings.VocabularyShortAll, f => VocabularyText.YesNo(f.ShortAll),
            (f, t) => VocabularyText.ReadYesNo(t) is { } on ? f with { ShortAll = on } : null),
    ];

    public IReadOnlyList<object> Load(ILibraryService library, string source)
    {
        ArgumentNullException.ThrowIfNull(library);
        return [.. library.FunctionTypesOf(source)];
    }

    public LibraryResult Save(ILibraryService library, string source, IReadOnlyList<object> items)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(items);
        return library.SaveFunctionTypes(source, [.. items.Cast<FunctionDefinition>()]);
    }

    public object NewItem(IReadOnlyList<object> items, string source)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(source);
        var prefix = PartStarts.Slug(source.Replace('.', '-')) is { Length: > 0 } slug ? slug : "user";
        var taken = items.Cast<FunctionDefinition>().Select(f => f.Id.Value).ToHashSet(StringComparer.Ordinal);
        var number = 1;
        while (taken.Contains($"{prefix}/new-{number}"))
        {
            number++;
        }

        return new FunctionDefinition { Id = FunctionTypeId.Parse($"{prefix}/new-{number}"), Points = ["1", "2"] };
    }

    public string? Check(IReadOnlyList<object> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var types = items.Cast<FunctionDefinition>().ToList();
        if (types.GroupBy(f => f.Id).FirstOrDefault(g => g.Count() > 1) is { } twice)
        {
            return LibraryStrings.Format(LibraryStrings.VocabularyTwice, twice.Key.Value);
        }

        return types.SelectMany(FunctionTypes.Validate).FirstOrDefault() is { } error ? $"{error.Subject}: {error.Message}" : null;
    }

    /// <summary><c>A1-A2 Coil; 11-14 ContactNO</c> - a link per item, its kind after the two points (Short when left out).</summary>
    internal static ValueList<FunctionLink>? Links(string text)
    {
        var links = new List<FunctionLink>();
        foreach (var item in text.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = item.Split(' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            var points = parts[0].Split('-', StringSplitOptions.TrimEntries);
            var kind = InternalLinkKind.Short;
            if (points.Length != 2 || points[0].Length == 0 || points[1].Length == 0 || parts.Length > 2
                || (parts.Length == 2 && !(Enum.TryParse(parts[1], true, out kind) && Enum.IsDefined(kind))))
            {
                return null;
            }

            links.Add(new FunctionLink(points[0], points[1], kind));
        }

        return [.. links];
    }
}
