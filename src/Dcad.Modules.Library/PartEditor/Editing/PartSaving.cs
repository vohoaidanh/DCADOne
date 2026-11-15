// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Parts;
using Dcad.Core.Library;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>What a target did with a save; <see cref="Saved"/> is the part as stored (its revision), when it knows it.</summary>
public sealed record PartSaveOutcome(bool Succeeded, string? Error, Part? Saved = null);

/// <summary>Where a part is saved (D-77): a library or the project.</summary>
public interface IPartSaveTarget
{
    /// <summary>Shown in the editor ("My library", "This project").</summary>
    string Name { get; }

    bool IsReadOnly { get; }

    /// <param name="previous">The part as it was before (null for a new part).</param>
    /// <param name="symbols">The symbols the part draws itself that are new or changed (D-82): saved first, with it.</param>
    PartSaveOutcome Save(Part part, Part? previous, IReadOnlyList<LibrarySymbol> symbols);
}

/// <summary>The outcome of <see cref="PartEditSession.SaveAsync"/>; a stop with an empty message was the user's Cancel.</summary>
public sealed record PartSaveResult(bool Succeeded, string? Message, Part? Part)
{
    /// <summary>How many symbols were saved with the part.</summary>
    public int SymbolCount { get; init; }

    public static PartSaveResult Continue { get; } = new(true, null, null);

    public static PartSaveResult Stopped(string message) => new(false, message, null);

    public static PartSaveResult Saved(Part part) => new(true, null, part);
}

/// <summary>What the steps of a save see: the draft, the part before (null when new), where it goes.</summary>
public sealed record PartSaveContext(Part Draft, Part? Previous, IPartSaveTarget Target)
{
    /// <summary>The new or changed symbols saved with the part (the save preview names them).</summary>
    public IReadOnlyList<LibrarySymbol> Symbols { get; init; } = [];
}

/// <summary>A step run before the target (D-77): the checks, the impact preview, the pin pairing, later a review. It
/// continues (<see cref="PartSaveResult.Continue"/>) or stops the save.</summary>
public interface IPartSaveStep
{
    Task<PartSaveResult> RunAsync(PartSaveContext context, PartEditSession session);
}

/// <summary>PE-02: a draft with an error is not saved; the first error is what is said.</summary>
public sealed class ChecksStep : IPartSaveStep
{
    public Task<PartSaveResult> RunAsync(PartSaveContext context, PartEditSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var error = session.Checks.FirstOrDefault(c => c.Severity == PartCheckSeverity.Error);
        return Task.FromResult(error is null ? PartSaveResult.Continue : PartSaveResult.Stopped(error.Message));
    }
}

/// <summary>PE-01: a new part never takes an id the target already holds (it would replace that part).</summary>
public sealed class IdFreeStep(Func<IPartSaveTarget, PartId, bool> isTaken) : IPartSaveStep
{
    public Task<PartSaveResult> RunAsync(PartSaveContext context, PartEditSession session)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Task.FromResult(context.Previous is null && isTaken(context.Target, context.Draft.Id)
            ? PartSaveResult.Stopped(LibraryStrings.Format(LibraryStrings.IdTaken, context.Draft.Id.Value, context.Target.Name))
            : PartSaveResult.Continue);
    }
}

/// <summary>A library source (LB-02): the service writes the file and reloads; the revision goes up by one when the
/// content changed, as the service does.</summary>
public sealed class LibraryPartTarget(ILibraryService library, string sourceId) : IPartSaveTarget
{
    public string SourceId { get; } = sourceId;

    public string Name => Source?.Name ?? SourceId;

    public bool IsReadOnly => Source is not { ReadOnly: false, Kind: not LibrarySourceKind.Bundled, Missing: false };

    private LibrarySource? Source => library.Sources.FirstOrDefault(s => s.Id == SourceId);

    public PartSaveOutcome Save(Part part, Part? previous, IReadOnlyList<LibrarySymbol> symbols)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(symbols);
        using var reload = library.DeferReload(); // the part and its symbols reload the libraries once
        foreach (var symbol in symbols)
        {
            var saved = library.SaveSymbol(SourceId, symbol);
            if (!saved.Succeeded)
            {
                return new PartSaveOutcome(false, saved.Error);
            }
        }

        var result = library.SavePart(SourceId, part);
        if (!result.Succeeded)
        {
            return new PartSaveOutcome(false, result.Error);
        }

        var changed = previous is null || !(previous with { Revision = 0 }).Equals(part with { Revision = 0 });
        return new PartSaveOutcome(true, null, previous is not null && changed ? part with { Revision = previous.Revision + 1 } : part);
    }
}

/// <summary>The open project's own parts (CMD-LOCALPART): a new part is added, a changed one updated - one undo step of
/// the project each. The project is read when saving, so a target outlives a project being closed and reopened.</summary>
public sealed class ProjectPartTarget(Func<DocumentStore?> store) : IPartSaveTarget
{
    public string Name => LibraryStrings.ThisProject;

    public bool IsReadOnly => false;

    public PartSaveOutcome Save(Part part, Part? previous, IReadOnlyList<LibrarySymbol> symbols)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(symbols);
        if (store() is not { } open)
        {
            return new PartSaveOutcome(false, LibraryStrings.NoProject);
        }

        // K-06: a part the project holds is updated with the pin map against that copy, so its devices re-pin (their
        // wires follow a renamed pin; a wire on a removed pin refuses the save).
        IDocumentCommand command = open.Current.LocalParts.TryGetValue(part.Id, out var held)
            ? new UpdateLocalPart(part) { PinMap = PartDiff.Compare(held, part).PinMap }
            : new AddLocalPart(part);
        if (symbols.Count > 0)
        {
            // One undo step of the project: the symbols first, then the part that maps them (D-82).
            command = new Transaction(LibraryStrings.Format(LibraryStrings.SavePartStep, part.Mpn), [.. symbols.Select(s => (IDocumentCommand)new AddLocalSymbol(s)), command]);
        }

        var result = open.Execute(command);
        return result.Succeeded
            ? new PartSaveOutcome(true, null, open.Current.LocalParts.TryGetValue(part.Id, out var stored) ? stored : part)
            : new PartSaveOutcome(false, string.Join("; ", result.Errors.Select(e => e.Message)));
    }
}

/// <summary>A part no one may change here (a built-in part): the editor opens read only, with Duplicate to edit.</summary>
public sealed class ReadOnlyPartTarget(string name) : IPartSaveTarget
{
    public string Name { get; } = name;

    public bool IsReadOnly => true;

    public PartSaveOutcome Save(Part part, Part? previous, IReadOnlyList<LibrarySymbol> symbols) => new(false, LibraryStrings.ReadOnlyLibrary);
}
