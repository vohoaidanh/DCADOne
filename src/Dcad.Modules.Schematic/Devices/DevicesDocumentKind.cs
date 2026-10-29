// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Devices;

/// <summary>The Devices table document (SC-DOC-02, REP-13): one per project, open when the app starts, a grid with no
/// tool strip.</summary>
public sealed class DevicesDocumentKind : IDocumentKind
{
    public const string KindId = "schematic.devices";

    public string Id => KindId;

    public string Workspace => SchematicModule.WorkspaceId;

    public string Title => SchematicStrings.DevicesTitle;

    public string Icon => "table";

    public bool IsPerItem => false;

    public bool OpenOnStart => true;

    public IReadOnlyList<string> ToolStrip => [];

    public IReadOnlyList<string> StatusFields => [];

    public IReadOnlyList<DocumentEntry> ListDocuments(ProjectDocument document) => [new DocumentEntry(null, Title)];

    public object CreateContent(IUiHost host, string? key) => new DeviceGridView { DataContext = new DeviceGridViewModel(host) };
}
