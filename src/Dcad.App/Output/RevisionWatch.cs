// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.App.Localization;
using Dcad.Core.Commands;
using Dcad.Core.Model;
using Dcad.IO.Project;

namespace Dcad.App.Output;

/// <summary>
/// CR-48: the status bar's word on the newest revision: "Rev B", or "Changed since B". The project is compared by its
/// <see cref="ProjectFingerprint"/> off the UI thread, once the user pauses: hashing a large project takes longer than an edit may.
/// </summary>
public sealed partial class RevisionWatch : ObservableObject, IDisposable
{
    private readonly TimeSpan _pause;
    private DocumentStore? _store;
    private Revision? _newest;
    private CancellationTokenSource? _running;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status))]
    private bool _hasChanged;

    /// <param name="pause">How long after an edit the project is compared.</param>
    public RevisionWatch(TimeSpan? pause = null) => _pause = pause ?? TimeSpan.FromMilliseconds(800);

    /// <summary>Empty for a project never released.</summary>
    public string Status => _newest is not { } newest ? string.Empty
        : Strings.Format(HasChanged ? Strings.StatusChangedSince : Strings.StatusRevision, newest.Rev);

    /// <summary>Completes when the comparison under way has ended.</summary>
    public Task Pending { get; private set; } = Task.CompletedTask;

    /// <summary>Watches the open project; null when none is.</summary>
    public void Follow(DocumentStore? store)
    {
        if (_store is { } previous)
        {
            previous.DocumentChanged -= OnDocumentChanged;
        }

        _store = store;
        _newest = null;
        HasChanged = false;
        if (store is not null)
        {
            store.DocumentChanged += OnDocumentChanged;
        }

        Look();
    }

    public void Dispose()
    {
        Follow(null);
        _running?.Dispose();
    }

    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e) => Look();

    private void Look()
    {
        _running?.Cancel();
        var document = _store?.Current;
        var newest = document is { Revisions.Count: > 0 } ? document.Revisions[^1] : null;
        if (!string.Equals(newest?.Fingerprint, _newest?.Fingerprint, StringComparison.Ordinal))
        {
            HasChanged = false; // another release: unchanged until it is seen to differ
        }

        _newest = newest;
        OnPropertyChanged(nameof(Status));
        if (document is not null && newest?.Fingerprint is { } released)
        {
            _running?.Dispose();
            _running = new CancellationTokenSource();
            Pending = CompareAsync(document, released, _running.Token);
        }
    }

    private async Task CompareAsync(ProjectDocument document, string released, CancellationToken stop)
    {
        try
        {
            await Task.Delay(_pause, stop).ConfigureAwait(true);
            var now = await Task.Run(() => ProjectFingerprint.Of(document), stop).ConfigureAwait(true);
            if (!stop.IsCancellationRequested)
            {
                HasChanged = !string.Equals(now, released, StringComparison.Ordinal);
            }
        }
        catch (OperationCanceledException)
        {
            // The project changed again: the next comparison answers.
        }
        catch (InvalidOperationException)
        {
            // A project no file can represent: saving it says so; here the last answer stays.
        }
    }
}
