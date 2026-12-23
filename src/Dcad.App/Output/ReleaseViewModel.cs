// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Localization;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Project;
using Dcad.Core.Model;
using Dcad.IO.Project;
using Dcad.Sdk.Drc;
using Dcad.Sdk.Ui;

namespace Dcad.App.Output;

/// <summary>
/// CR-48 Release revision (RELEASE, SR-OUT-06): the next index, the date, who and what changed, with what the design rule check
/// found. Errors do not stop a release, but have to be accepted. One undo step (<see cref="ReleaseRevision"/>). The shell's, not a
/// module's: a revision is the whole project's.
/// </summary>
public sealed partial class ReleaseViewModel : ObservableObject
{
    private const string DateFormat = "yyyy-MM-dd";
    private const int ErrorsShown = 4;

    private readonly DocumentStore _store;
    private readonly Action<string, MessageSeverity> _report;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Error), nameof(HasError))]
    [NotifyCanExecuteChangedFor(nameof(ReleaseCommand))]
    private string _index;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Error), nameof(HasError))]
    [NotifyCanExecuteChangedFor(nameof(ReleaseCommand))]
    private string _dateText;

    [ObservableProperty]
    private string _author;

    [ObservableProperty]
    private string _text = string.Empty;

    /// <summary>The errors found are accepted.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReleaseCommand))]
    private bool _isAccepted;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Error), nameof(HasError))]
    private string? _failure;

    /// <param name="store">The open project.</param>
    /// <param name="issues">What the design rule check found in it just now.</param>
    /// <param name="summary">The check in one line.</param>
    /// <param name="today">The date offered.</param>
    /// <param name="report">The Output panel.</param>
    public ReleaseViewModel(DocumentStore store, IReadOnlyList<DrcIssue> issues, string summary, DateTimeOffset today, Action<string, MessageSeverity> report)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(issues);
        ArgumentNullException.ThrowIfNull(report);
        _store = store;
        _report = report;
        var document = store.Current;
        _index = RevisionIndex.NextOf(document);
        _dateText = today.ToString(DateFormat, CultureInfo.InvariantCulture);
        _author = document.Revisions.Count > 0 ? document.Revisions[^1].Author : document.Meta.Author;
        CheckText = summary;
        var errors = issues.Where(i => i.Severity == DrcSeverity.Error).Select(i => i.Message).ToList();
        HasErrors = errors.Count > 0;
        ErrorLines = [.. errors.Take(ErrorsShown).Select(e => "• " + e), .. errors.Count > ErrorsShown ? ["…"] : Array.Empty<string>()];
        AcceptText = Strings.Format(Strings.ReleaseAnyway, errors.Count);
        var open = document.Wires.Values.Count(w => !w.NumberLocked);
        LockText = Strings.Format(Strings.ReleaseLocks, open);
    }

    /// <summary>The project is released, or the user gave up: the dialog closes.</summary>
    public event EventHandler? Closed;

    public string CheckText { get; }

    public bool HasErrors { get; }

    public IReadOnlyList<string> ErrorLines { get; }

    public string AcceptText { get; }

    public string LockText { get; }

    public string? Error => Failure
        ?? (Index.Trim().Length == 0 ? Strings.ReleaseNoIndex
            : _store.Current.Revisions.Any(r => string.Equals(r.Rev, Index.Trim(), StringComparison.OrdinalIgnoreCase)) ? Strings.Format(Strings.ReleaseExists, Index.Trim())
            : Date is null ? Strings.ReleaseBadDate
            : null);

    public bool HasError => Error is not null;

    /// <summary>A day, the same day everywhere: the file keeps times in UTC.</summary>
    private DateTimeOffset? Date =>
        DateTime.TryParseExact(DateText.Trim(), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? new DateTimeOffset(day, TimeSpan.Zero) : null;

    private bool CanRelease => Error is null && (!HasErrors || IsAccepted);

    partial void OnIndexChanged(string value) => Failure = null;

    partial void OnDateTextChanged(string value) => Failure = null;

    [RelayCommand(CanExecute = nameof(CanRelease))]
    private void Release()
    {
        if (Date is not { } date)
        {
            return;
        }

        string fingerprint;
        try
        {
            fingerprint = ProjectFingerprint.Of(_store.Current);
        }
        catch (InvalidOperationException ex)
        {
            Failure = ex.Message; // a project no file can hold cannot be released; said, never thrown out of the button
            return;
        }

        var revision = new Revision(Index.Trim(), date, Author.Trim(), Text.Trim()) { Fingerprint = fingerprint };
        var result = _store.Execute(new ReleaseRevision(revision));
        if (!result.Succeeded)
        {
            Failure = string.Join("; ", result.Errors.Select(e => e.Message));
            return;
        }

        _report(Strings.Format(Strings.ReleaseDone, revision.Rev), MessageSeverity.Success);
        Closed?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel() => Closed?.Invoke(this, EventArgs.Empty);
}
