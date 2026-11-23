// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Electrical;

/// <summary>CR-31: the Networks table (SR-DEV-12): one per project, the network picked on its left.</summary>
public sealed class NetworksDocumentKind : IDocumentKind
{
    public const string KindId = "schematic.networks";

    public string Id => KindId;

    public string Workspace => SchematicModule.WorkspaceId;

    public string Title => SchematicStrings.NetworksTitle;

    public string Icon => "networks";

    public bool IsPerItem => false;

    public IReadOnlyList<string> StatusFields => [];

    public IReadOnlyList<DocumentEntry> ListDocuments(ProjectDocument document) => [new DocumentEntry(null, Title)];

    public object CreateContent(IUiHost host, string? key) => new NetworksView { DataContext = new NetworksViewModel(host) };
}
