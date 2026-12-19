// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Model;
using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Tests;

/// <summary>A host with no window: a library service, a store, module settings in memory, what was asked of it.</summary>
internal sealed class TestHost(ILibraryService library) : IUiHost, IUiSelection
{
    private DocumentStore? _store;

    public event EventHandler? StoreChanged;

    public event EventHandler? ActiveCommandChanged
    {
        add { }
        remove { }
    }

    public event EventHandler? ActiveDocumentChanged
    {
        add { }
        remove { }
    }

    public event EventHandler<DocumentRef>? DocumentClosed;

    /// <summary>A tab closes, as the shell says it.</summary>
    public void Close(string kind, string? key) => DocumentClosed?.Invoke(this, new DocumentRef(kind, key));

    public event EventHandler? DrawingModesChanged
    {
        add { }
        remove { }
    }

    public event EventHandler? Changed;

    public DocumentStore? Store
    {
        get => _store;
        set
        {
            _store = value;
            StoreChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public IUiSelection Selection => this;

    public ILibraryService Library { get; } = library;

    public IModuleSettings Settings { get; } = new InMemoryModuleSettings();

    /// <summary>P9: the part tabs the Library module registers.</summary>
    public IReadOnlyList<IPartSectionContribution> PartSections { get; set; } = Parts.Sections.BuiltInPartSections.All;

    public List<string> Reports { get; } = [];

    public List<string> Opened { get; } = [];

    public int Reveals { get; private set; }

    public string? ActiveCommand => null;

    public string? LastCommand => null;

    public DocumentRef? ActiveDocument { get; set; }

    public DrawingModes DrawingModes { get; set; }

    public IReadOnlySet<EntityRef> Entities => ImmutableHashSet<EntityRef>.Empty;

    public IReadOnlySet<DeviceId> Devices { get; private set; } = ImmutableHashSet<DeviceId>.Empty;

    public IReadOnlySet<WireId> Wires => ImmutableHashSet<WireId>.Empty;

    public IReadOnlySet<SymbolInstanceId> Symbols => ImmutableHashSet<SymbolInstanceId>.Empty;

    public SheetId? Sheet => null;

    public object? ChangeOrigin { get; private set; }

    public void Report(string message) => Reports.Add(message);

    /// <summary>The last question asked and how it is answered (a test answers it).</summary>
    public (string Prompt, Func<string, string?> Answer)? Asked { get; private set; }

    public void Ask(string commandName, string prompt, Func<string, string?> answer) => Asked = (prompt, answer);

    public void RunCommand(string commandLine) => Reports.Add("run " + commandLine);

    public Task ShowDialogAsync(object dialog) => Task.CompletedTask;

    public Task ShowSettingsAsync(string? pageId = null)
    {
        Opened.Add("settings:" + pageId);
        return Task.CompletedTask;
    }

    public void ShowToolOptions(Func<object>? content)
    {
    }

    public void ShowNavigationTab(string tabId)
    {
    }

    public void NewDevice(PartId? part) => Opened.Add("newdevice:" + part);

    public void OpenView(string viewId, string? key = null) => Opened.Add(key is null ? viewId : $"{viewId}:{key}");

    public void CloseView(string viewId, string? key = null)
    {
    }

    public bool RevealSelection()
    {
        Reveals++;
        return true;
    }

    public void SelectEntities(SelectionTarget target, object? origin = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        Devices = target.Devices;
        ChangeOrigin = origin;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
