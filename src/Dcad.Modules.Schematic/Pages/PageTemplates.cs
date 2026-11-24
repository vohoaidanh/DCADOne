// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Commands;
using Dcad.Core.Commands.Project;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// CR-34: where a page's template comes from. A project keeps a copy of every template its pages use (so it opens right on
/// another machine); the ones it has not used yet come from the libraries, then from those shipped with dcad. The copy the
/// project already holds always wins - changing a library never changes a drawing that is finished.
/// </summary>
public static class PageTemplates
{
    /// <summary>The ids a page can choose: the project's, the libraries' and the shipped ones, once each.</summary>
    public static IReadOnlyList<string> Ids(ProjectDocument document, IEnumerable<SheetTemplate> library)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(library);
        return [.. document.SheetTemplates.Keys.Concat(library.Select(t => t.Id)).Concat(SheetTemplateDefaults.Shipped.Keys).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
    }

    /// <summary>The template of an id, from the project, else a library, else the shipped ones; null when nobody has it.</summary>
    public static SheetTemplate? Find(string id, ProjectDocument document, IEnumerable<SheetTemplate> library)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(library);
        return document.SheetTemplates.TryGetValue(id, out var own) ? own
            : library.FirstOrDefault(t => t.Id == id) ?? (SheetTemplateDefaults.Shipped.TryGetValue(id, out var shipped) ? shipped : null);
    }

    /// <summary>Puts a copy of the template into the project when it has none; null when done, else why it failed.</summary>
    public static string? EnsureInProject(DocumentStore store, string id, IEnumerable<SheetTemplate> library)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (store.Current.SheetTemplates.ContainsKey(id) || Find(id, store.Current, library) is not { } template)
        {
            return null;
        }

        var result = store.Execute(new SetSheetTemplate(template with { SourceLibrary = null }));
        return result.Succeeded ? null : string.Join("; ", result.Errors.Select(e => e.Message));
    }
}
