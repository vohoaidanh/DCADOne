// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Project;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Navigation;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>What is done to the pages of the project as a list: a new one, a copy, one less, their numbers, the next one. A part of <see cref="SchematicPages"/>.</summary>
public sealed class PageListActions
{
    private readonly SchematicPages _pages;
    private readonly IUiHost _host;

    internal PageListActions(SchematicPages pages)
    {
        _pages = pages;
        _host = pages.Host;
    }

    /// <summary>NEXTPAGE (+1) / PREVPAGE (-1): the next / previous page by number, wrapping around.</summary>
    public void Step(int offset)
    {
        if (_host.Store is not { } store || store.Current.Sheets.Count == 0)
        {
            return;
        }

        var sheets = store.Current.Sheets.Values.OrderBy(s => s.Number).ToList();
        var index = _pages.Active is { } active ? sheets.FindIndex(s => s.Id == active.SheetId) : -1;
        var next = index < 0 ? 0 : (((index + offset) % sheets.Count) + sheets.Count) % sheets.Count;
        _pages.Open(sheets[next].Id);
    }

    /// <summary>NEWSHEET: adds a page numbered after the last one, on the project's default plot frame (TB-13), and opens it.</summary>
    public void NewPage()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var number = store.Current.Sheets.Values.Select(s => s.Number).DefaultIfEmpty(0).Max() + 1;
        var sheet = new Sheet { Id = SheetId.New(), Number = number, PlotFrameId = store.Current.Settings.DefaultPlotFrameId };
        var result = store.Execute(new AddSheet(sheet));
        if (!result.Succeeded)
        {
            _host.Report(SchematicStrings.Said("NEWSHEET", string.Join("; ", result.Errors.Select(e => e.Message))), MessageSeverity.Error);
            return;
        }

        _pages.Open(sheet.Id);
    }

    /// <summary>PG-14: Creates a Cover page and opens it.</summary>
    public void CreateCoverPage()
    {
        if (_host.Store is not { } store)
        {
            _host.Report(SchematicStrings.Said("NEWCOVER", SchematicStrings.MsgNeedProject), MessageSeverity.Warning);
            return;
        }

        // TB-10: a cover takes the frame of the project's other cover, else dcad's cover frame - copied in with the page, one step.
        var number = store.Current.Sheets.Values.Select(s => s.Number).DefaultIfEmpty(0).Max() + 1;
        var plotFrameId = store.Current.Sheets.Values.FirstOrDefault(s => s.Kind == SheetKind.Cover)?.PlotFrameId ?? PlotFrameDefaults.DcadA3CoverId;
        var sheet = new Sheet
        {
            Id = SheetId.New(),
            Number = number,
            Title = TitleBlockCaptions.For(store.Current.Settings.Print.Language).Text("KindCover"),
            Kind = SheetKind.Cover,
            PlotFrameId = plotFrameId,
        };

        List<IDocumentCommand> commands = [new AddSheet(sheet)];
        if (!store.Current.PlotFrames.ContainsKey(plotFrameId) && PagePlotFrames.Find(plotFrameId, store.Current, _host.Library.PlotFrames) is { } frame)
        {
            commands.Insert(0, new SetPlotFrame(frame with { SourceLibrary = null }));
        }

        var result = store.Execute(commands.Count == 1 ? commands[0] : new Transaction(commands[^1].Description, commands));
        if (!result.Succeeded)
        {
            _host.Report(SchematicStrings.Said("NEWCOVER", string.Join("; ", result.Errors.Select(e => e.Message))), MessageSeverity.Error);
            return;
        }

        _pages.Open(sheet.Id);
    }

    /// <summary>PG-15, SR-PAGE-13: a page dcad draws by itself (Contents, Device list), last in the project, opened.</summary>
    public void CreateGeneratedPage(SheetKind kind, string commandName)
    {
        if (_host.Store is not { } store)
        {
            _host.Report(SchematicStrings.Said(commandName, SchematicStrings.MsgNeedProject), MessageSeverity.Warning);
            return;
        }

        var document = store.Current;
        var sheet = new Sheet
        {
            Id = SheetId.New(),
            Number = document.Sheets.Values.Select(s => s.Number).DefaultIfEmpty(0).Max() + 1,
            Title = TitleBlockCaptions.For(document.Settings.Print.Language).Text("Kind" + kind), // the drawing's language: it is printed
            Kind = kind,
            PlotFrameId = document.Settings.DefaultPlotFrameId,
        };

        var result = store.Execute(new AddSheet(sheet));
        if (!result.Succeeded)
        {
            _host.Report(SchematicStrings.Said(commandName, string.Join("; ", result.Errors.Select(e => e.Message))), MessageSeverity.Error);
            return;
        }

        _pages.Open(sheet.Id);
    }

    /// <summary>
    /// PG-07: duplicates a page (active page by default) and opens it - its frame and drawn shapes, then everything on it pasted
    /// as a copy (new devices with the next tags, new wires with the next numbers), in one undo step. ADR 0023: a function is
    /// drawn once, so the copy draws new devices, never the originals' functions a second time.
    /// </summary>
    public void DuplicatePage(SheetId? sourceSheetId = null)
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var sourceId = sourceSheetId ?? _pages.Active?.SheetId;
        if (sourceId is null || !store.Current.Sheets.TryGetValue(sourceId.Value, out var source))
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.OpenPageFirst, "DUPSHEET"), MessageSeverity.Warning);
            return;
        }

        var nextNumber = store.Current.Sheets.Values.Select(s => s.Number).DefaultIfEmpty(0).Max() + 1;
        var newSheetId = SheetId.New();
        var title = string.IsNullOrEmpty(source.Title) ? null : $"{source.Title} (Copy)";
        var document = store.Current;
        var page = new Sheet
        {
            Id = newSheetId,
            Number = nextNumber,
            Title = title ?? source.Title,
            Kind = source.Kind,
            HarnessId = source.HarnessId,
            PlotFrameId = source.PlotFrameId,
            TitleBlock = source.TitleBlock,
            Ext = source.Ext,
            Graphics = ValueDictionary.FromValues(source.Graphics.Values.Select(g => g with { Id = SheetGraphicId.New() }), g => g.Id),
        };
        List<IDocumentCommand> commands = [new AddSheet(page)];
        var everything = source.Symbols.Keys.Select(EntityRef.Of).Concat(source.Labels.Keys.Select(EntityRef.Of)).Concat(source.Texts.Keys.Select(EntityRef.Of)).ToList();
        var scene = Canvas.Rendering.SceneBuilder.Build(source, document, store.Context.Parts);
        if (SheetClipboard.From(document, source, scene, everything, SheetEditorViewModel.DefaultGridStepMm) is { } copy)
        {
            commands.Add(copy.Paste(document, store.Context.Parts, newSheetId, Point2.Origin).Command);
        }

        var result = store.Execute(new Transaction(SchematicStrings.Format(SchematicStrings.UndoDuplicatePage, source.Number), commands));
        if (!result.Succeeded)
        {
            _host.Report(SchematicStrings.Said("DUPSHEET", string.Join("; ", result.Errors.Select(e => e.Message))), MessageSeverity.Error);
            return;
        }

        _pages.Open(newSheetId);
    }

    /// <summary>PG-08: Deletes a page (active page by default).</summary>
    public void DeletePage(SheetId? sheetId = null)
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var targetId = sheetId ?? _pages.Active?.SheetId;
        if (targetId is null || !store.Current.Sheets.TryGetValue(targetId.Value, out var target))
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.OpenPageFirst, "DELETEPAGE"), MessageSeverity.Warning);
            return;
        }

        if (store.Current.Sheets.Count <= 1)
        {
            _host.Report(SchematicStrings.Said("DELETEPAGE", SchematicStrings.MsgOnlyPage), MessageSeverity.Warning);
            return;
        }

        var result = store.Execute(new DeleteSheet(target.Id));
        if (!result.Succeeded)
        {
            _host.Report(SchematicStrings.Said("DELETEPAGE", string.Join("; ", result.Errors.Select(e => e.Message))), MessageSeverity.Error);
            return;
        }

        _host.CloseView(PageDocumentKind.KindId, SchematicPages.KeyOf(target.Id));
        Step(0);
    }

    /// <summary>PG-09: Renumbers pages 1..n starting from <paramref name="start"/> with step <paramref name="step"/>.</summary>
    public void RenumberPages(int start = 1, int step = 1)
    {
        if (_host.Store is not { } store || store.Current.Sheets.Count == 0)
        {
            return;
        }

        var ordered = store.Current.Sheets.Values.OrderBy(s => s.Number).ToList();
        var dict = new Dictionary<SheetId, int>();
        for (var i = 0; i < ordered.Count; i++)
        {
            dict[ordered[i].Id] = start + i * step;
        }

        var result = store.Execute(new RenumberSheets(ValueDictionary.Create(dict)));
        if (!result.Succeeded)
        {
            _host.Report(SchematicStrings.Said("RENUMBERPAGES", string.Join("; ", result.Errors.Select(e => e.Message))), MessageSeverity.Error);
        }
    }
}
