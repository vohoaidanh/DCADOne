// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;

namespace Dcad.Sdk.Ui;

/// <summary>
/// What the host application offers UI contributions (docs/15-extensibility.md section 2). Plugins read the open
/// project and change it only through commands on <see cref="Store"/> (section 3, rule 1: undo works).
/// </summary>
public interface IUiHost
{
    /// <summary>The open project, or null when none is open.</summary>
    DocumentStore? Store { get; }

    /// <summary>Raised when another project is opened (or closed): <see cref="Store"/> changed.</summary>
    event EventHandler? StoreChanged;

    IUiSelection Selection { get; }

    /// <summary>Feedback shown in the command line history.</summary>
    void Report(string message);

    /// <summary>Opens (or activates) a registered view; <paramref name="key"/> picks the item of a per-item view (e.g. a sheet id).</summary>
    void OpenView(string viewId, string? key = null);
}

/// <summary>The selection shared by every view, by entity id (docs/07-ui-ux.md section 3).</summary>
public interface IUiSelection
{
    IReadOnlySet<DeviceId> Devices { get; }

    IReadOnlySet<WireId> Wires { get; }

    IReadOnlySet<SymbolInstanceId> Symbols { get; }

    SheetId? Sheet { get; }

    event EventHandler? Changed;

    /// <summary>Who made the latest change: the <c>origin</c> given to <see cref="SelectEntities(IEnumerable{DeviceId}, IEnumerable{WireId}, object?)"/>
    /// (null for the host's own changes, e.g. dropping deleted entities). Read it in a <see cref="Changed"/> handler: a
    /// view that publishes its picks with itself as the origin ignores its own changes and mirrors everyone else's.</summary>
    object? ChangeOrigin { get; }

    /// <summary>Makes these devices and wires the selection in every view.</summary>
    void SelectEntities(IEnumerable<DeviceId> devices, IEnumerable<WireId> wires) => SelectEntities(devices, wires, origin: null);

    /// <summary>Makes these devices and wires the selection in every view, naming who picked them (see <see cref="ChangeOrigin"/>).</summary>
    void SelectEntities(IEnumerable<DeviceId> devices, IEnumerable<WireId> wires, object? origin);
}
