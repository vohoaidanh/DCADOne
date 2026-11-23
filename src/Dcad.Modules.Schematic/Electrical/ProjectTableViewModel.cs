// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core.Commands;
using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Electrical;

/// <summary>
/// CR-31: what every project table tab shares - it follows the open project and the library, rebuilds its rows from the
/// document only while it is shown (a hidden tab is marked stale and catches up when shown), runs edits as commands and
/// says a rejected one. A new table derives from it and only builds its rows (<see cref="Refresh(ProjectDocument)"/>).
/// </summary>
public abstract partial class ProjectTableViewModel : ObservableObject, IDisposable, IVisibilityAware
{
    private DocumentStore? _store;
    private bool _isShown = true;
    private bool _stale;

    [ObservableProperty]
    private string? _lastError;

    protected ProjectTableViewModel(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        Host = host;
        Host.StoreChanged += OnStoreChanged;
        Host.Library.Changed += OnLibraryChanged;
    }

    protected IUiHost Host { get; }

    /// <summary>The module's settings (the table's column layout, <see cref="TableLayout"/>).</summary>
    public IModuleSettings Settings => Host.Settings;

    /// <summary>The open project's store; null with no project.</summary>
    protected DocumentStore? Store => _store;

    public bool IsShown
    {
        get => _isShown;
        set
        {
            _isShown = value;
            if (value && _stale)
            {
                Refresh();
            }
        }
    }

    /// <summary>Call once the derived constructor is done: attaches to the open project and builds the rows.</summary>
    protected void Start() => Attach(Host.Store);

    public void Dispose()
    {
        Host.StoreChanged -= OnStoreChanged;
        Host.Library.Changed -= OnLibraryChanged;
        Attach(null);
        GC.SuppressFinalize(this);
    }

    /// <summary>Runs <paramref name="command"/> as one undo step; a rejection is said in <see cref="LastError"/>.</summary>
    protected bool Execute(IDocumentCommand command)
    {
        if (_store is null)
        {
            return false;
        }

        var result = _store.Execute(command);
        LastError = result.Succeeded ? null : string.Join("; ", result.Errors.Select(e => e.Message));
        return result.Succeeded;
    }

    /// <summary>Builds the rows from <paramref name="document"/> (null = no project: no rows).</summary>
    protected abstract void Refresh(ProjectDocument? document);

    protected void Refresh()
    {
        _stale = false;
        Refresh(_store?.Current);
    }

    private void OnStoreChanged(object? sender, EventArgs e) => Attach(Host.Store);

    private void OnLibraryChanged(object? sender, EventArgs e) => Changed();

    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e) => Changed();

    private void Attach(DocumentStore? store)
    {
        if (_store is { } previous)
        {
            previous.DocumentChanged -= OnDocumentChanged;
        }

        _store = store;
        if (store is not null)
        {
            store.DocumentChanged += OnDocumentChanged;
        }

        Refresh();
    }

    private void Changed()
    {
        if (_isShown)
        {
            Refresh();
        }
        else
        {
            _stale = true;
        }
    }
}
