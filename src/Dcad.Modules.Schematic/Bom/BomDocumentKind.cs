// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Bom;

/// <summary>The bill of materials table (SC-DOC-04, RP-04): one per project, read-only.</summary>
public sealed class BomDocumentKind : IDocumentKind
{
    public const string KindId = "schematic.bom";

    public string Id => KindId;

    public string Workspace => SchematicModule.WorkspaceId;

    public string Title => SchematicStrings.BomTitle;

    public string Icon => "inventory_2";

    public bool IsPerItem => false;

    public IReadOnlyList<string> StatusFields => [];

    public IReadOnlyList<DocumentEntry> ListDocuments(ProjectDocument document) => [new DocumentEntry(null, Title)];

    public object CreateContent(IUiHost host, string? key) => new BomTableView { DataContext = new BomTableViewModel(host) };
}
