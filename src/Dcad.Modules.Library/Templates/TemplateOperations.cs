// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Commands;
using Dcad.Core.Commands.Project;
using Dcad.Core.Model;
using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Templates;

/// <summary>Where a saved template goes: a library source, or only the open project.</summary>
public sealed record TemplateTarget(string? SourceId, string Label)
{
    public bool IsProject => SourceId is null;

    public override string ToString() => Label;
}

/// <summary>
/// CR-34 T3: what the page of templates does to the open project and the libraries. Each method returns null when it is
/// done, else the sentence that says why not - nothing throws for a refusal, and nothing changes when it refuses. The
/// project's own changes are single commands (one undo step each).
/// </summary>
public static class TemplateOperations
{
    /// <summary>Saves <paramref name="page"/> to <paramref name="target"/>.</summary>
    public static string? Save(IUiHost host, SheetTemplate page, TemplateTarget target)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(target);
        if (!target.IsProject)
        {
            var saved = host.Library.SaveTemplate(target.SourceId!, page with { SourceLibrary = null });
            return saved.Succeeded ? null : saved.Error;
        }

        if (host.Store is not { } store)
        {
            return TemplateStrings.NoProject;
        }

        var result = store.Execute(new SetSheetTemplate(page with { SourceLibrary = null }));
        return result.Succeeded ? null : string.Join("; ", result.Errors.Select(e => e.Message));
    }

    /// <summary>Takes the project's copy out; refused while a page uses it or it is the default for new pages.</summary>
    public static string? RemoveFromProject(IUiHost host, TemplateEntry entry)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(entry);
        if (host.Store is not { } store)
        {
            return TemplateStrings.NoProject;
        }

        if (!entry.InProject)
        {
            return TemplateStrings.Format(TemplateStrings.NothingToDelete, entry.Id);
        }

        switch (TemplateCatalog.WhyNotRemovedFromProject(entry))
        {
            case TemplateRemovalBlock.Used:
                return TemplateStrings.Format(TemplateStrings.BlockedUsed, entry.Id, entry.PagesUsing);
            case TemplateRemovalBlock.Default:
                return TemplateStrings.Format(TemplateStrings.BlockedDefault, entry.Id);
        }

        var result = store.Execute(new RemoveSheetTemplate(entry.Id));
        return result.Succeeded ? null : string.Join("; ", result.Errors.Select(e => e.Message));
    }

    /// <summary>Deletes the library's file of the template (the projects that took a copy keep theirs).</summary>
    public static string? DeleteFromLibrary(IUiHost host, TemplateEntry entry)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.SourceId is not { } source)
        {
            return TemplateStrings.Format(TemplateStrings.NothingToDelete, entry.Id);
        }

        var deleted = host.Library.DeleteTemplate(source, entry.Id);
        return deleted.Succeeded ? null : deleted.Error;
    }

    /// <summary>Makes the template the default for new pages, putting a copy into the project first when it has none - one undo step.</summary>
    public static string? SetDefault(IUiHost host, TemplateEntry entry)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(entry);
        if (host.Store is not { } store)
        {
            return TemplateStrings.NoProject;
        }

        var commands = new List<IDocumentCommand>();
        if (!store.Current.SheetTemplates.ContainsKey(entry.Id))
        {
            commands.Add(new SetSheetTemplate(entry.Template with { SourceLibrary = null }));
        }

        commands.Add(new UpdateSettings(store.Current.Settings with { DefaultSheetTemplateId = entry.Id }));
        var result = store.Execute(new Transaction(TemplateStrings.Format(TemplateStrings.UndoDefault, entry.Id), commands));
        return result.Succeeded ? null : string.Join("; ", result.Errors.Select(e => e.Message));
    }

    /// <summary>Replaces the project's copy with the library's - the pages that use it change with it.</summary>
    public static string? UseLibraryVersion(IUiHost host, TemplateEntry entry)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(entry);
        if (host.Store is not { } store)
        {
            return TemplateStrings.NoProject;
        }

        if (host.Library.Templates.FirstOrDefault(t => t.Id == entry.Id) is not { } held)
        {
            return TemplateStrings.Format(TemplateStrings.NothingToDelete, entry.Id);
        }

        var result = store.Execute(new SetSheetTemplate(held with { SourceLibrary = null }));
        return result.Succeeded ? null : string.Join("; ", result.Errors.Select(e => e.Message));
    }

    /// <summary>Reads a template file and saves it to <paramref name="target"/>; refused when that library has the id already.</summary>
    public static (SheetTemplate? Template, string? Error) Import(IUiHost host, byte[] file, TemplateTarget target)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(target);
        var (template, error) = host.Library.ReadTemplateFile(file);
        if (template is null)
        {
            return (null, TemplateStrings.Format(TemplateStrings.ImportFailed, error ?? string.Empty));
        }

        if (target.IsProject ? host.Store?.Current.SheetTemplates.ContainsKey(template.Id) == true : host.Library.SourcesHavingTemplate(template.Id).Contains(target.SourceId!))
        {
            return (null, TemplateStrings.Format(TemplateStrings.ImportExists, template.Id, target.Label));
        }

        var saved = Save(host, template, target);
        return saved is null ? (template, null) : (null, saved);
    }

    /// <summary>
    /// The template an edit starts from: the copy held where the edit is saved - the library's own file, or the project's copy. Never
    /// the other one: the project's copy may be older or changed, and saving it over the library's file would overwrite that.
    /// </summary>
    public static SheetTemplate EditedCopy(IUiHost host, TemplateEntry entry, TemplateTarget target)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(target);
        return target.IsProject
            ? host.Store?.Current.SheetTemplates.GetValueOrDefault(entry.Id) ?? entry.Template
            : host.Library.Templates.FirstOrDefault(t => t.Id == entry.Id && t.SourceLibrary == target.SourceId) ?? entry.Template;
    }

    /// <summary>The targets a template can be saved to: each writable library source, then the project when one is open.</summary>
    public static IReadOnlyList<TemplateTarget> Targets(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return
        [
            .. TemplateCatalog.WritableSources(host.Library.Sources).Select(s => new TemplateTarget(s.Id, s.Name)),
            .. host.Store is null ? [] : new[] { new TemplateTarget(null, TemplateStrings.FormThisProject) },
        ];
    }
}
