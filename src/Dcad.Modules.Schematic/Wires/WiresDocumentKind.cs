// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Wires;

/// <summary>The Wires table document (SC-DOC-03, REP-13): one per project, a grid with no tool strip.</summary>
public sealed class WiresDocumentKind : IDocumentKind
{
    public const string KindId = "schematic.wires";

    public string Id => KindId;

    public string Workspace => SchematicModule.WorkspaceId;

    public string Title => SchematicStrings.WiresTitle;

    public string Icon => "table_view";

    public bool IsPerItem => false;

    public IReadOnlyList<string> ToolStrip => [];

    public IReadOnlyList<string> StatusFields => [];

    public IReadOnlyList<DocumentEntry> ListDocuments(ProjectDocument document) => [new DocumentEntry(null, Title)];

    public object CreateContent(IUiHost host, string? key) => new WireListView { DataContext = new WireListViewModel(host) };
}
