// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Modules.Library.Catalog;

namespace Dcad.Modules.Library.Browser;

/// <summary>Where a copy can go (LB-09): a writable library, or the project.</summary>
public sealed record CopyTarget(string Id, string Name, bool IsProject);

/// <summary>
/// LB-09, the Copy to library dialog, shown inside the manager: the target and whether the symbols go too. An id the target already has is
/// said at once and Copy stays off. (A part under another number is made on the page of a new one, CR-56.)
/// </summary>
public sealed partial class CopyViewModel : ObservableObject
{
    private readonly LibraryEntry _entry;
    private readonly Func<CopyTarget, string, bool> _exists;
    private readonly Func<CopyTarget, Core.Library.Part, bool, string?> _copy;
    private readonly Action<string?> _close;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Error), nameof(CanCopy), nameof(ShowsSymbols))]
    [NotifyCanExecuteChangedFor(nameof(CopyCommand))]
    private CopyTarget? _target;

    [ObservableProperty]
    private bool _copySymbols = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Error))]
    private string? _failure;

    public CopyViewModel(
        LibraryEntry entry,
        string sourceName,
        IReadOnlyList<CopyTarget> targets,
        Func<CopyTarget, string, bool> exists,
        Func<CopyTarget, Core.Library.Part, bool, string?> copy,
        Action<string?> close,
        string? title = null)
    {
        _title = title;
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(targets);
        _entry = entry;
        _exists = exists;
        _copy = copy;
        _close = close;
        What = $"{entry.Id} ({sourceName})";
        Targets = targets;
        _target = targets.Count > 0 ? targets[0] : null;
    }

    private readonly string? _title;

    /// <summary>Copy, or the title a caller gives (Promote to library, LB-31).</summary>
    public string Title => _title ?? LibraryStrings.CopyTitle;

    public string What { get; }

    public IReadOnlyList<CopyTarget> Targets { get; }

    public bool ShowsSymbols => Target is { IsProject: false };

    public string? Error => Failure ?? Validation;

    public bool CanCopy => Validation is null;

    private string? Validation =>
        Target is not { } target ? LibraryStrings.NoTarget
        : _exists(target, _entry.Id) ? LibraryStrings.Format(LibraryStrings.AlreadyIn, _entry.Id, target.Name)
        : null;

    partial void OnTargetChanged(CopyTarget? value) => Failure = null;

    [RelayCommand(CanExecute = nameof(CanCopy))]
    private void Copy()
    {
        if (Target is not { } target || _entry.Part is not { } part)
        {
            return;
        }

        var copy = part with
        {
            SourceLibrary = target.IsProject ? part.SourceLibrary : target.Id,
        };
        Failure = _copy(target, copy, CopySymbols);
        if (Failure is null)
        {
            _close(LibraryStrings.Format(LibraryStrings.Copied, copy.Id.Value, target.Name));
        }
    }

    [RelayCommand]
    private void Cancel() => _close(null);
}
