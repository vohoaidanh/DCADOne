// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Parts.Vocabulary;

/// <summary>P9: a vocabulary table as a tab of every workspace (<c>PRODUCTGROUPS</c>, <c>FUNCTIONTYPES</c>).</summary>
internal sealed class VocabularyDocumentKind(string id, Func<string> title, Func<IVocabulary> vocabulary) : IDocumentKind
{
    public const string GroupsId = "library.productgroups";
    public const string TypesId = "library.functiontypes";

    public static VocabularyDocumentKind Groups { get; } = new(GroupsId, () => LibraryStrings.VocabularyGroups, () => new ProductGroupVocabulary());

    public static VocabularyDocumentKind Types { get; } = new(TypesId, () => LibraryStrings.VocabularyTypes, () => new FunctionTypeVocabulary());

    public string Id => id;

    public string Workspace => UiScopes.AllWorkspaces;

    public string Title => title();

    public string Icon => "library";

    public bool IsPerItem => false;

    public bool UsesWholeWidth => true;

    public IReadOnlyList<string>? RibbonTabs => LibraryRibbonTabs.Manager;

    public object CreateContent(IUiHost host, string? key)
    {
        ArgumentNullException.ThrowIfNull(host);
        return new VocabularyPageView { DataContext = new VocabularyPageViewModel(host, vocabulary()) };
    }
}
