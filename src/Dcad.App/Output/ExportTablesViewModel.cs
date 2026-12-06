// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Localization;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Reports;
using Dcad.Sdk.Reports;
using Dcad.Sdk.Ui;

namespace Dcad.App.Output;

/// <summary>A table the export can take, ticked or not.</summary>
public sealed partial class TableChoice(string id, string title) : ObservableObject
{
    public string Id { get; } = id;

    public string Title { get; } = title;

    [ObservableProperty]
    private bool _isChecked = true;
}

/// <summary>A file format the dialog lists: a renderer, or the xlsx row of a missing Excel plugin (shown, not choosable).</summary>
public sealed record TableFormat(string Id, string Name, IReportRenderer? Renderer)
{
    public bool IsAvailable => Renderer is not null;

    public string? Tip => IsAvailable ? null : Strings.TablesNoExcel;
}

/// <summary>A CSV separator as the dialog lists it.</summary>
public sealed record CsvSeparator(char Value, string Name);

/// <summary>
/// RP-05 Export tables: the device list, wire list and bill of materials (RP-03) of the snapshot it was opened with, in
/// the language chosen (the project's print language by default), to an xlsx workbook (the Excel plugin) or one CSV file
/// per table. Runs off the UI thread; every file is written beside its target and then moved over it, so a failure
/// leaves the old files as they were. The shell's: a module asks for it by command (<c>EXPORTTABLES [report id]</c>).
/// </summary>
public sealed partial class ExportTablesViewModel : ObservableObject
{
    /// <summary>The id of the Excel plugin's format.</summary>
    public const string XlsxId = "xlsx";

    private readonly ProjectDocument _document;
    private readonly IPartCatalog _catalog;
    private readonly Action<string, MessageSeverity> _report;
    private readonly Action<string>? _rememberFolder;
    private readonly Func<DateTimeOffset> _now;
    private string _folder;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCsv), nameof(TargetCaption))]
    private TableFormat _format;

    [ObservableProperty]
    private CsvSeparator _separator;

    [ObservableProperty]
    private PdfLanguage _language;

    [ObservableProperty]
    private string _target = string.Empty;

    [ObservableProperty]
    private bool _openWhenDone = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _error;

    /// <param name="document">The snapshot to export: later edits do not change this export.</param>
    /// <param name="renderers">The formats of the plugins (<c>IPluginRegistry.ReportRenderers</c>); CSV is added here.</param>
    /// <param name="folder">Where the files go by default.</param>
    /// <param name="only">A report id from a table's *Export…*: only that table is ticked; null ticks them all.</param>
    public ExportTablesViewModel(ProjectDocument document, IPartCatalog catalog, IEnumerable<IReportRenderer> renderers, string folder,
        Action<string, MessageSeverity> report, string? only = null, Action<string>? rememberFolder = null, Func<DateTimeOffset>? now = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(renderers);
        ArgumentNullException.ThrowIfNull(report);
        _document = document;
        _catalog = catalog;
        _report = report;
        _rememberFolder = rememberFolder;
        _now = now ?? (() => DateTimeOffset.Now);
        _folder = folder ?? string.Empty;

        var ui = CultureInfo.CurrentUICulture;
        var formats = renderers.Where(r => r.Id != CsvReportRenderer.RendererId).Select(r => new TableFormat(r.Id, r.Name(ui), r)).ToList();
        if (!formats.Any(f => f.Id == XlsxId))
        {
            formats.Insert(0, new TableFormat(XlsxId, ReportText.Get("FormatXlsx", ui), null));
        }

        var csv = new CsvReportRenderer();
        formats.Add(new TableFormat(csv.Id, csv.Name(ui), csv));
        Formats = formats;
        _format = formats.First(f => f.IsAvailable);

        Languages = [new("en", Strings.LanguageNameEnglish), new("vi", Strings.LanguageNameVietnamese)];
        _language = Languages.FirstOrDefault(l => l.Code == document.Settings.Print.Language) ?? Languages[0];
        Separators = [new(',', ","), new(';', ";"), new('\t', Strings.TablesSeparatorTab)];
        _separator = SeparatorFor(_language.Code);

        var known = only is not null && ReportIds.All.Contains(only);
        Tables = [.. ReportIds.All.Select(id => new TableChoice(id, ReportText.Title(id, ui)) { IsChecked = !known || only == id })];
        _target = TargetFor(_format);
    }

    /// <summary>The export is done; the path is the workbook, or the folder of the CSV files.</summary>
    public event EventHandler<string>? Exported;

    /// <summary>Cancel: the dialog closes.</summary>
    public event EventHandler? Closed;

    public IReadOnlyList<TableChoice> Tables { get; }

    public IReadOnlyList<TableFormat> Formats { get; }

    public IReadOnlyList<CsvSeparator> Separators { get; }

    public IReadOnlyList<PdfLanguage> Languages { get; }

    public bool IsCsv => Format.Renderer?.OneFilePerReport == true;

    public string TargetCaption => IsCsv ? Strings.TablesFolder : Strings.TablesFile;

    public bool IsIdle => !IsBusy;

    public bool HasError => Error is not null;

    /// <summary>The files an export writes for <paramref name="tables"/>: one per table for CSV
    /// (<c>&lt;project&gt;-&lt;report id&gt;.csv</c>), else the target itself.</summary>
    public IReadOnlyList<string> FilesFor(IReadOnlyList<string> tables) =>
        Format.Renderer is { } renderer ? ReportFiles.FilesFor(renderer, Target.Trim(), _document.Meta.Name, tables) : [];

    /// <summary>The folder an export starts in: the last one of this project, else its <c>output</c> folder.</summary>
    public static string SuggestedFolder(string? projectFolder, string? lastFolder) =>
        !string.IsNullOrWhiteSpace(lastFolder) ? lastFolder
        : projectFolder is { } project ? Path.Combine(project, "output")
        : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    partial void OnFormatChanged(TableFormat? oldValue, TableFormat newValue)
    {
        if (!newValue.IsAvailable)
        {
            Format = oldValue is { IsAvailable: true } ? oldValue : Formats.First(f => f.IsAvailable); // a missing plugin's row is not a choice
            return;
        }

        if (oldValue is not null)
        {
            // Keep the folder the user picked: a file target gives its folder, a folder stays.
            var current = Target.Trim();
            if (current.Length > 0)
            {
                _folder = oldValue.Renderer?.OneFilePerReport == true ? current : Path.GetDirectoryName(current) ?? _folder;
            }

            Target = TargetFor(newValue);
        }
    }

    partial void OnLanguageChanged(PdfLanguage value) => Separator = SeparatorFor(value.Code);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ExportAsync()
    {
        Error = null;
        var tables = Tables.Where(t => t.IsChecked).Select(t => t.Id).ToList();
        if (tables.Count == 0)
        {
            Error = Strings.TablesNoneChosen;
            return;
        }

        if (Target.Trim().Length == 0 || Format.Renderer is not { } format)
        {
            Error = Strings.TablesNoTarget;
            return;
        }

        var renderer = format.OneFilePerReport ? new CsvReportRenderer(Separator.Value) : format;
        var files = FilesFor(tables);
        var language = Language.Code;
        var info = ReportText.InfoOf(_document, _now(), language);
        var csv = IsCsv;
        IsBusy = true;
        try
        {
            await Task.Run(() => Write(renderer, tables, files, language, info)).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Error = Strings.Format(Strings.TablesWriteFailed, Target.Trim(), ex.Message);
            return;
        }
        finally
        {
            IsBusy = false;
        }

        var shown = Path.GetFullPath(csv ? Target.Trim() : files[0]);
        _rememberFolder?.Invoke(csv ? shown : Path.GetDirectoryName(shown)!);
        _report(Strings.Format(Strings.TablesExported, shown, tables.Count), MessageSeverity.Success);
        Exported?.Invoke(this, shown);
    }

    [RelayCommand]
    private void Cancel() => Closed?.Invoke(this, EventArgs.Empty);

    private void Write(IReportRenderer renderer, IReadOnlyList<string> tables, IReadOnlyList<string> files, string language, ReportInfo info) =>
        ReportFiles.Write(renderer, [.. tables.Select(id => ReportText.Localize(ReportBuilder.Build(id, _document, _catalog)!, language, _catalog))], files, info);

    private CsvSeparator SeparatorFor(string language) =>
        Separators.First(s => s.Value == CsvReportRenderer.SeparatorFor(language));

    private string TargetFor(TableFormat format) =>
        format.Renderer?.OneFilePerReport == true
            ? _folder
            : Path.Combine(_folder, $"{ReportFiles.SafeName(_document.Meta.Name)}-tables{format.Renderer?.Extension ?? ".xlsx"}");
}
