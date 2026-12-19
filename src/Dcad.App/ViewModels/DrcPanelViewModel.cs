// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Localization;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Model;
using Dcad.Engine;
using Dcad.Plugins.DrcBasic;
using Dcad.Sdk.Drc;
using Dcad.Sdk.Ui;

namespace Dcad.App.ViewModels;

/// <summary>One row of the DRC panel.</summary>
public sealed record DrcIssueItem(DrcIssue Issue)
{
    public string Severity => Issue.Severity switch
    {
        DrcSeverity.Error => Strings.DrcSeverityError,
        DrcSeverity.Warning => Strings.DrcSeverityWarning,
        _ => Strings.DrcSeverityInfo,
    };

    public string RuleId => Issue.RuleId;

    public string Message => Issue.Message;
}

/// <summary>
/// The DRC panel (M5-T10): runs the registered design rules (<see cref="BasicDrcPlugin"/> and any plugin's) on the open project, lists the issues by severity, and shows an issue's subjects - devices and
/// wires, from the rules' "device:{id}..." / "wire:{id}" subject strings - by making them the shared selection
/// and asking the host to reveal them (open the sheet they are drawn on and zoom to them). DRC results are
/// derived data: never stored, and marked <see cref="IsStale"/> as soon as the document changes. Uses only the
/// <see cref="IUiHost"/>, as a module's panel would.
/// </summary>
public sealed partial class DrcPanelViewModel : ObservableObject
{
    private static readonly CompositeFormat SummaryFormat = CompositeFormat.Parse(Strings.DrcSummary);

    private readonly IUiHost _host;
    private readonly IReadOnlyList<IDrcRule> _rules;
    private DocumentStore? _attachedStore;

    [ObservableProperty]
    private string? _summary;

    [ObservableProperty]
    private bool _isStale;

    [ObservableProperty]
    private string? _notice;

    /// <param name="host">The open project, the shared selection and the shell revealing it.</param>
    /// <param name="rules">The registered rules (plugins, M5-T13); the basic rules when null.</param>
    public DrcPanelViewModel(IUiHost host, IEnumerable<IDrcRule>? rules = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _rules = rules?.ToList() ?? [.. BasicDrcRules.All];
        _host = host;
        _host.StoreChanged += (_, _) => Attach(_host.Store);
        Attach(_host.Store);
        Issues.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(BadgeText));
            OnPropertyChanged(nameof(HasIssues));
        };
    }

    /// <summary>The status bar's field (SH-13): "DRC" with no issues listed, else their number.</summary>
    public string BadgeText => Issues.Count == 0
        ? Strings.StatusDrc
        : Strings.StatusDrcIssues.Replace("{0}", Issues.Count.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);

    public bool HasIssues => Issues.Count > 0;

    public ObservableCollection<DrcIssueItem> Issues { get; } = [];

    /// <summary>The panel's Run DRC button.</summary>
    [RelayCommand]
    private void RunDrc() => Run();

    /// <summary>Runs every rule on the current document and replaces the list; returns the summary line.</summary>
    public string Run()
    {
        Issues.Clear();
        Notice = null;
        IsStale = false;
        if (_attachedStore is not { } store)
        {
            Summary = null;
            return Strings.DrcNoProject;
        }

        var document = store.Current;
        var catalog = store.Context.Parts;
        var issues = DrcRunner.Run(new DrcContext(document, DerivedModel.For(document, catalog), catalog), _rules);
        foreach (var issue in issues.OrderByDescending(i => i.Severity))
        {
            Issues.Add(new DrcIssueItem(issue));
        }

        Summary = string.Format(
            CultureInfo.CurrentCulture,
            SummaryFormat,
            issues.Count(i => i.Severity == DrcSeverity.Error),
            issues.Count(i => i.Severity == DrcSeverity.Warning),
            issues.Count(i => i.Severity == DrcSeverity.Info));
        return Summary;
    }

    /// <summary>"Click to zoom to entity": selects the issue's devices/wires everywhere and reveals them on a sheet.</summary>
    public bool Show(DrcIssueItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (_attachedStore is not { } store)
        {
            return false;
        }

        var targets = Targets(store.Current, item.Issue.Subjects);
        if (targets.Devices.Count == 0 && targets.Wires.Count == 0 && targets.Sheet is null)
        {
            Notice = Strings.DrcNothingToShow;
            return false;
        }

        _host.Selection.SelectEntities(targets, origin: this);
        Notice = _host.RevealSelection() ? null : Strings.DrcNothingToShow;
        return true;
    }

    /// <summary>
    /// The devices, the wires and the page an issue is about, from its subject strings ("device:{id}", "device:{id}:pin:...",
    /// "device:{id}:io:...", "wire:{id}", "part:{part id}" = every device of that part). Subjects that no longer
    /// exist, and kinds with no drawing (networks), are skipped.
    /// </summary>
    public static SelectionTarget Targets(ProjectDocument document, IEnumerable<string> subjects)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(subjects);
        var devices = ImmutableHashSet.CreateBuilder<DeviceId>();
        var wires = ImmutableHashSet.CreateBuilder<WireId>();
        SheetId? sheet = null;
        foreach (var subject in subjects)
        {
            if (subject.StartsWith("part:", StringComparison.Ordinal))
            {
                var partId = subject["part:".Length..];
                devices.UnionWith(document.Devices.Values.Where(d => DeviceParts.MainText(d) == partId).Select(d => d.Id));
            }
            else if (EntityRef.TryParse(subject, out var entity))
            {
                if (entity.Kind == EntityKind.Device && document.Devices.ContainsKey(new DeviceId(entity.Id)))
                {
                    devices.Add(new DeviceId(entity.Id));
                }
                else if (entity.Kind == EntityKind.Wire && document.Wires.ContainsKey(new WireId(entity.Id)))
                {
                    wires.Add(new WireId(entity.Id));
                }
                else if (entity.Kind == EntityKind.Sheet && document.Sheets.ContainsKey(new SheetId(entity.Id)))
                {
                    sheet = new SheetId(entity.Id); // a page itself (DATA010): its properties are shown
                }
            }
        }

        return new SelectionTarget { Devices = devices.ToImmutable(), Wires = wires.ToImmutable(), Sheet = sheet };
    }

    private void Attach(DocumentStore? store)
    {
        if (_attachedStore is { } previous)
        {
            previous.DocumentChanged -= OnDocumentChanged;
        }

        _attachedStore = store;
        if (store is not null)
        {
            store.DocumentChanged += OnDocumentChanged;
        }

        Issues.Clear();
        Summary = null;
        Notice = null;
        IsStale = false;
    }

    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e) => IsStale = Summary is not null;
}
