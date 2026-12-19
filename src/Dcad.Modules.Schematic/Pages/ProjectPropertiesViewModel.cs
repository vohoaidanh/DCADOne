// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Project;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>One custom property row in the Project properties dialog.</summary>
public sealed partial class CustomPropertyRow : ObservableObject
{
    [ObservableProperty]
    private string _key = string.Empty;

    [ObservableProperty]
    private string _value = string.Empty;

    public CustomPropertyRow(string key, string value)
    {
        _key = key;
        _value = value;
    }
}

/// <summary>
/// View model for the Project properties dialog (PR-02, CORE-A7, SR-DEV-15).
/// Edits project meta, well-known properties (company, customer, number, vehicle), custom variables,
/// and displays project revisions and statistics.
/// </summary>
public sealed partial class ProjectPropertiesViewModel : ObservableObject
{
    private static readonly HashSet<string> WellKnownKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "company", "customer", "number", "vehicle", "approvedBy", "logo",
    };

    private const string DateFormat = "yyyy-MM-dd";

    private readonly DocumentStore _store;

    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    private string _description;

    [ObservableProperty]
    private string _author;

    [ObservableProperty]
    private string _projectNumber;

    [ObservableProperty]
    private string _customer;

    [ObservableProperty]
    private string _company;

    [ObservableProperty]
    private string _vehicle;

    [ObservableProperty]
    private string _approvedBy;

    [ObservableProperty]
    private string _createdAt;

    [ObservableProperty]
    private int _pageCount;

    [ObservableProperty]
    private int _deviceCount;

    [ObservableProperty]
    private int _wireCount;

    [ObservableProperty]
    private int _cableCount;

    [ObservableProperty]
    private int _harnessCount;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private string _newestIndex = string.Empty;

    [ObservableProperty]
    private string _newestDate = string.Empty;

    [ObservableProperty]
    private string _newestAuthor = string.Empty;

    [ObservableProperty]
    private string _newestText = string.Empty;

    /// <summary>CR-48: the newest revision goes when the dialog is accepted.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCorrect))]
    private bool _isTakenBack;

    public ProjectPropertiesViewModel(DocumentStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;

        var doc = store.Current;
        var meta = doc.Meta;

        _name = meta.Name;
        _description = meta.Description;
        _author = meta.Author;
        _createdAt = meta.CreatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

        _projectNumber = meta.Properties.TryGetValue("number", out var pNum) ? pNum : string.Empty;
        _customer = meta.Properties.TryGetValue("customer", out var cust) ? cust : string.Empty;
        _company = meta.Properties.TryGetValue("company", out var comp) ? comp : string.Empty;
        _vehicle = meta.Properties.TryGetValue("vehicle", out var veh) ? veh : string.Empty;
        _approvedBy = meta.Properties.TryGetValue("approvedBy", out var app) ? app : string.Empty;

        // Custom variables
        foreach (var (k, v) in meta.Properties)
        {
            if (!WellKnownKeys.Contains(k))
            {
                var displayKey = k.StartsWith("custom.", StringComparison.OrdinalIgnoreCase) ? k["custom.".Length..] : k;
                CustomProperties.Add(new CustomPropertyRow(displayKey, v));
            }
        }

        // CR-46: the fields the project's plot frames define and the project fills in: offered empty, so nobody has to know their keys.
        foreach (var field in doc.PlotFrames.Values.SelectMany(FrameFields.Of).Where(f => !f.IsStandard && f.Owner is not FieldOwner.Page).DistinctBy(f => f.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (!CustomProperties.Any(p => string.Equals(p.Key, field.Key, StringComparison.OrdinalIgnoreCase)))
            {
                CustomProperties.Add(new CustomPropertyRow(field.Key, string.Empty));
            }
        }

        // Revisions (CR-48): the newest can be corrected or taken back, the older ones are read only, newest first.
        Revisions = new ReadOnlyCollection<Revision>([.. doc.Revisions.Take(doc.Revisions.Count - 1).Reverse()]);
        if (doc.Revisions.Count > 0)
        {
            var newest = doc.Revisions[^1];
            HasRevision = true;
            _newestIndex = newest.Rev;
            _newestDate = newest.Date.ToString(DateFormat, CultureInfo.InvariantCulture);
            _newestAuthor = newest.Author;
            _newestText = newest.Description;
            TakeBackText = SchematicStrings.Format(SchematicStrings.RevisionTakeBack, newest.Rev);
        }

        // Statistics
        _pageCount = doc.Sheets.Count;
        _deviceCount = doc.Devices.Count;
        _wireCount = doc.Wires.Count;
        _cableCount = doc.Cables.Count;
        _harnessCount = doc.Harnesses.Count;
    }

    public ObservableCollection<CustomPropertyRow> CustomProperties { get; } = [];

    /// <summary>The revisions before the newest, newest first.</summary>
    public ReadOnlyCollection<Revision> Revisions { get; }

    public bool HasRevision { get; }

    public bool HasOlderRevisions => Revisions.Count > 0;

    public bool CanCorrect => !IsTakenBack;

    public string TakeBackText { get; } = string.Empty;

    public event EventHandler? Applied;

    [RelayCommand]
    public void AddCustomProperty()
    {
        CustomProperties.Add(new CustomPropertyRow($"Property{CustomProperties.Count + 1}", string.Empty));
    }

    [RelayCommand]
    public void RemoveCustomProperty(CustomPropertyRow row)
    {
        if (row is not null)
        {
            CustomProperties.Remove(row);
        }
    }

    [RelayCommand]
    public void Apply()
    {
        Error = null;
        if (string.IsNullOrWhiteSpace(Name))
        {
            Error = SchematicStrings.ProjectNameEmpty;
            return;
        }

        var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Keep existing logo hash if present
        if (_store.Current.Meta.Properties.TryGetValue("logo", out var logo))
        {
            props["logo"] = logo;
        }

        SetIfNotEmpty(props, "number", ProjectNumber);
        SetIfNotEmpty(props, "customer", Customer);
        SetIfNotEmpty(props, "company", Company);
        SetIfNotEmpty(props, "vehicle", Vehicle);
        SetIfNotEmpty(props, "approvedBy", ApprovedBy);

        // Custom properties
        foreach (var row in CustomProperties)
        {
            var key = row.Key.Trim();
            if (!string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(row.Value))
            {
                props[key] = row.Value.Trim();
            }
        }

        var updated = _store.Current.Meta with
        {
            Name = Name.Trim(),
            Description = Description.Trim(),
            Author = Author.Trim(),
            Properties = ValueDictionary.Create(props),
        };

        List<IDocumentCommand> commands = [new UpdateMeta(updated)];
        if (HasRevision && _store.Current.Revisions is { Count: > 0 } revisions)
        {
            var newest = revisions[^1];
            if (IsTakenBack)
            {
                commands.Add(new TakeBackRevision(newest.Rev));
            }
            else if (!DateTime.TryParseExact(NewestDate.Trim(), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            {
                Error = SchematicStrings.RevisionBadDate;
                return;
            }
            else
            {
                // The time of day of a revision made elsewhere stays while its day does.
                var date = day == newest.Date.Date ? newest.Date : new DateTimeOffset(day, TimeSpan.Zero);
                var corrected = new CorrectRevision(NewestIndex.Trim(), date, NewestAuthor.Trim(), NewestText.Trim());
                if ((corrected.Rev, corrected.Date, corrected.Author, corrected.Text) != (newest.Rev, newest.Date, newest.Author, newest.Description))
                {
                    commands.Add(corrected);
                }
            }
        }

        var result = _store.Execute(commands.Count == 1 ? commands[0] : new Transaction(SchematicStrings.UiProjectPropertiesTitle, commands));
        if (!result.Succeeded)
        {
            Error = string.Join("; ", result.Errors.Select(e => e.Message));
            return;
        }

        Applied?.Invoke(this, EventArgs.Empty);
    }

    private static void SetIfNotEmpty(Dictionary<string, string> dict, string key, string value)
    {
        var trimmed = value.Trim();
        if (!string.IsNullOrEmpty(trimmed))
        {
            dict[key] = trimmed;
        }
    }
}
