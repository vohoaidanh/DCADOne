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

namespace Dcad.Modules.Library.PlotFrames;

/// <summary>An orientation as the form lists it.</summary>
public sealed record OrientationChoice(PaperOrientation Value, string Label)
{
    public override string ToString() => Label;
}

/// <summary>
/// CR-34 T3: the New / Edit plot frame form. It holds a <see cref="PlotFrameDraft"/>, the place the frame is saved to
/// and a live preview; the checks are the draft's, the saving is <see cref="PlotFrameOperations.Save"/>. An id is suggested
/// from the name until it is typed by hand.
/// </summary>
public sealed partial class PlotFrameFormViewModel : ObservableObject, IDisposable
{
    private readonly IUiHost _host;
    private readonly string _language;
    private readonly Func<PlotFrame, ProjectDocument?, int, string, Bitmap?> _render;
    private bool _idTouched;
    private string _suggested = string.Empty;

    [ObservableProperty]
    private PlotFrameTarget? _target;

    [ObservableProperty]
    private OrientationChoice? _orientation;

    [ObservableProperty]
    private Bitmap? _preview;

    [ObservableProperty]
    private string? _error;

    /// <param name="render">Draws the preview; the page's own renderer unless a test supplies another.</param>
    public PlotFrameFormViewModel(IUiHost host, PlotFrameDraft draft, bool isNew, PlotFrameTarget? fixedTarget, string? language = null, Func<PlotFrame, ProjectDocument?, int, string, Bitmap?>? render = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(draft);
        _host = host;
        _language = language ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        _render = render ?? ((frame, document, width, language) => PlotFrameThumbnail.Render(frame, document, width, language));
        Draft = draft;
        IsNew = isNew;
        Targets = fixedTarget is null ? PlotFrameOperations.Targets(host) : [fixedTarget];
        _target = Targets is [var first, ..] ? first : null;
        OrientationChoices =
        [
            new OrientationChoice(PaperOrientation.Landscape, PlotFrameStrings.OrientationLandscape),
            new OrientationChoice(PaperOrientation.Portrait, PlotFrameStrings.OrientationPortrait),
        ];
        _orientation = OrientationChoices.First(c => c.Value == draft.Orientation);
        _idTouched = !isNew || draft.Id.Length > 0;
        if (Targets.Count == 0)
        {
            _error = PlotFrameStrings.NoWritableLibrary;
        }

        Draft.PropertyChanged += OnDraftChanged;
        RefreshPreview();
    }

    /// <summary>The dialog closes (the frame was saved, or the user cancelled).</summary>
    public event EventHandler? Closed;

    public PlotFrameDraft Draft { get; }

    public bool IsNew { get; }

    public string Title => IsNew ? PlotFrameStrings.FormTitleNew : PlotFrameStrings.FormTitleEdit;

    public IReadOnlyList<PlotFrameTarget> Targets { get; }

    public bool CanChooseTarget => IsNew && Targets.Count > 1;

    public IReadOnlyList<OrientationChoice> OrientationChoices { get; }

    public IReadOnlyList<string> PaperNames { get; } = PlotFrameDraft.PaperNames;

    /// <summary>Editing the project's own copy changes the pages that use it.</summary>
    public string? Note => !IsNew && Target is { IsProject: true } ? PlotFrameStrings.FormEditProjectNote : null;

    /// <summary>The id suggested for a frame of this name in <paramref name="target"/>: the library's namespace and the name as a slug.</summary>
    public static string SuggestId(string name, PlotFrameTarget? target, string fallback)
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
    public static Task ShowAsync(IUiHost host, PlotFrameDraft draft, bool isNew, PlotFrameTarget? fixedTarget)
    {
        ArgumentNullException.ThrowIfNull(host);
        var viewModel = new PlotFrameFormViewModel(host, draft, isNew, fixedTarget);
        return host.ShowDialogAsync(new PlotFrameFormDialog { DataContext = viewModel });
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
            Error = PlotFrameStrings.NoWritableLibrary;
            return;
        }

        if (Draft.Errors(forLibrary: !target.IsProject) is [var first, ..])
        {
            Error = first;
            return;
        }

        var frame = Draft.ToPlotFrame();
        if (IsNew && Taken(frame.Id, target) is { } taken)
        {
            Error = taken;
            return;
        }

        if (PlotFrameOperations.Save(_host, frame, target) is { } failed)
        {
            Error = failed;
            return;
        }

        _host.Report(target.IsProject ? PlotFrameStrings.Format(PlotFrameStrings.SavedProject, frame.Id) : PlotFrameStrings.Format(PlotFrameStrings.Saved, frame.Id, target.Label), MessageSeverity.Success);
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

    partial void OnTargetChanged(PlotFrameTarget? value)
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

    private string? Taken(string id, PlotFrameTarget target) =>
        target.IsProject
            ? _host.Store?.Current.PlotFrames.ContainsKey(id) == true ? PlotFrameStrings.Format(PlotFrameStrings.FormIdProjectTaken, id) : null
            : _host.Library.SourcesHavingPlotFrame(id).Contains(target.SourceId!) ? PlotFrameStrings.Format(PlotFrameStrings.FormIdTaken, id, target.Label) : null;

    private void OnDraftChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlotFrameDraft.Id) && Draft.Id != _suggested)
        {
            _idTouched = true;
        }
        else if (e.PropertyName == nameof(PlotFrameDraft.NameEn))
        {
            Suggest();
        }

        if (e.PropertyName == nameof(PlotFrameDraft.Orientation) && Orientation?.Value != Draft.Orientation)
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
            Preview = _render(Draft.ToPlotFrame(), PlotFrameCardViewModel.PreviewData(_host), 420, _language);
            old?.Dispose();
        }
        catch (ArgumentException)
        {
            // A half-typed size (no width yet) has no picture; the last one stays until the form is complete.
        }
    }
}
