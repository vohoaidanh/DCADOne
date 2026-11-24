// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Canvas.Avalonia;
using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Templates;

/// <summary>An orientation as the form lists it.</summary>
public sealed record OrientationChoice(PaperOrientation Value, string Label)
{
    public override string ToString() => Label;
}

/// <summary>
/// CR-34 T3: the New / Edit page template form. It holds a <see cref="TemplateDraft"/>, the place the template is saved to
/// and a live preview; the checks are the draft's, the saving is <see cref="TemplateOperations.Save"/>. An id is suggested
/// from the name until it is typed by hand.
/// </summary>
public sealed partial class TemplateFormViewModel : ObservableObject, IDisposable
{
    private readonly IUiHost _host;
    private readonly string _language;
    private readonly Func<SheetTemplate, ProjectDocument?, int, string, Bitmap?> _render;
    private bool _idTouched;
    private string _suggested = string.Empty;

    [ObservableProperty]
    private TemplateTarget? _target;

    [ObservableProperty]
    private OrientationChoice? _orientation;

    [ObservableProperty]
    private Bitmap? _preview;

    [ObservableProperty]
    private string? _error;

    /// <param name="render">Draws the preview; the page's own renderer unless a test supplies another.</param>
    public TemplateFormViewModel(IUiHost host, TemplateDraft draft, bool isNew, TemplateTarget? fixedTarget, string? language = null, Func<SheetTemplate, ProjectDocument?, int, string, Bitmap?>? render = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(draft);
        _host = host;
        _language = language ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        _render = render ?? TemplateThumbnail.Render;
        Draft = draft;
        IsNew = isNew;
        Targets = fixedTarget is null ? TemplateOperations.Targets(host) : [fixedTarget];
        _target = Targets is [var first, ..] ? first : null;
        OrientationChoices =
        [
            new OrientationChoice(PaperOrientation.Landscape, TemplateStrings.OrientationLandscape),
            new OrientationChoice(PaperOrientation.Portrait, TemplateStrings.OrientationPortrait),
        ];
        _orientation = OrientationChoices.First(c => c.Value == draft.Orientation);
        _idTouched = !isNew || draft.Id.Length > 0;
        if (Targets.Count == 0)
        {
            _error = TemplateStrings.NoWritableLibrary;
        }

        Draft.PropertyChanged += OnDraftChanged;
        RefreshPreview();
    }

    /// <summary>The dialog closes (the template was saved, or the user cancelled).</summary>
    public event EventHandler? Closed;

    public TemplateDraft Draft { get; }

    public bool IsNew { get; }

    public string Title => IsNew ? TemplateStrings.FormTitleNew : TemplateStrings.FormTitleEdit;

    public IReadOnlyList<TemplateTarget> Targets { get; }

    public bool CanChooseTarget => IsNew && Targets.Count > 1;

    public IReadOnlyList<OrientationChoice> OrientationChoices { get; }

    public IReadOnlyList<string> PaperNames { get; } = TemplateDraft.PaperNames;

    /// <summary>Editing the project's own copy changes the pages that use it.</summary>
    public string? Note => !IsNew && Target is { IsProject: true } ? TemplateStrings.FormEditProjectNote : null;

    /// <summary>The id suggested for a template of this name in <paramref name="target"/>: the library's namespace and the name as a slug.</summary>
    public static string SuggestId(string name, TemplateTarget? target, string fallback)
    {
        var slug = Slug(name);
        if (slug.Length == 0)
        {
            return fallback;
        }

        var space = target?.SourceId is { } source ? Slug(source.Split('.')[0]) : "mine";
        return $"{(space.Length == 0 ? "mine" : space)}/{slug}";
    }

    /// <summary>Opens the form as a dialog.</summary>
    public static Task ShowAsync(IUiHost host, TemplateDraft draft, bool isNew, TemplateTarget? fixedTarget)
    {
        ArgumentNullException.ThrowIfNull(host);
        var viewModel = new TemplateFormViewModel(host, draft, isNew, fixedTarget);
        return host.ShowDialogAsync(new TemplateFormDialog { DataContext = viewModel });
    }

    public void Dispose()
    {
        Draft.PropertyChanged -= OnDraftChanged;
        Preview?.Dispose();
        Preview = null;
    }

    [RelayCommand]
    private void Save()
    {
        Error = null;
        if (Target is not { } target)
        {
            Error = TemplateStrings.NoWritableLibrary;
            return;
        }

        if (Draft.Errors(forLibrary: !target.IsProject) is [var first, ..])
        {
            Error = first;
            return;
        }

        var template = Draft.ToTemplate();
        if (IsNew && Taken(template.Id, target) is { } taken)
        {
            Error = taken;
            return;
        }

        if (TemplateOperations.Save(_host, template, target) is { } failed)
        {
            Error = failed;
            return;
        }

        _host.Report(target.IsProject ? TemplateStrings.Format(TemplateStrings.SavedProject, template.Id) : TemplateStrings.Format(TemplateStrings.Saved, template.Id, target.Label), MessageSeverity.Success);
        Closed?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel() => Closed?.Invoke(this, EventArgs.Empty);

    partial void OnOrientationChanged(OrientationChoice? value)
    {
        if (value is not null && Draft.Orientation != value.Value)
        {
            Draft.Orientation = value.Value;
        }
    }

    partial void OnTargetChanged(TemplateTarget? value)
    {
        OnPropertyChanged(nameof(Note));
        Suggest();
    }

    private static string Slug(string text)
    {
        var slug = new StringBuilder();
        foreach (var c in text.Trim().ToLowerInvariant())
        {
            slug.Append(c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '.' or '_' ? c : '-');
        }

        return string.Join("-", slug.ToString().Split('-', StringSplitOptions.RemoveEmptyEntries));
    }

    private string? Taken(string id, TemplateTarget target) =>
        target.IsProject
            ? _host.Store?.Current.SheetTemplates.ContainsKey(id) == true ? TemplateStrings.Format(TemplateStrings.FormIdProjectTaken, id) : null
            : _host.Library.Templates.Any(t => t.Id == id && t.SourceLibrary == target.SourceId) ? TemplateStrings.Format(TemplateStrings.FormIdTaken, id, target.Label) : null;

    private void OnDraftChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TemplateDraft.Id) && Draft.Id != _suggested)
        {
            _idTouched = true;
        }
        else if (e.PropertyName == nameof(TemplateDraft.NameEn))
        {
            Suggest();
        }

        if (e.PropertyName == nameof(TemplateDraft.Orientation) && Orientation?.Value != Draft.Orientation)
        {
            Orientation = OrientationChoices.First(c => c.Value == Draft.Orientation);
        }

        RefreshPreview();
    }

    private void Suggest()
    {
        if (_idTouched || !IsNew)
        {
            return;
        }

        _suggested = SuggestId(Draft.NameEn, Target, string.Empty);
        Draft.Id = _suggested;
    }

    private void RefreshPreview()
    {
        try
        {
            var old = Preview;
            Preview = _render(Draft.ToTemplate(), TemplateCardViewModel.PreviewData(_host), 420, _language);
            old?.Dispose();
        }
        catch (ArgumentException)
        {
            // A half-typed size (no width yet) has no picture; the last one stays until the form is complete.
        }
    }
}
