// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Electrical;

/// <summary>CR-31: the I/O list table (SR-DEV-11): one per project.</summary>
public sealed class IoListDocumentKind : IDocumentKind
{
    public const string KindId = "schematic.iolist";

    public string Id => KindId;

    public string Workspace => SchematicModule.WorkspaceId;

    public string Title => SchematicStrings.IoListTitle;

    public string Icon => "io-list";

    public bool IsPerItem => false;

    public IReadOnlyList<string> StatusFields => [];

    public IReadOnlyList<DocumentEntry> ListDocuments(ProjectDocument document) => [new DocumentEntry(null, Title)];

    public object CreateContent(IUiHost host, string? key) => new IoListView { DataContext = new IoListViewModel(host) };
}
