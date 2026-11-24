// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Localization;
using Dcad.App.Ribbon;
using Dcad.Sdk.Ui;

namespace Dcad.App.ViewModels;

/// <summary>One ribbon button, toggle or combo (SH-05) of a contributed <see cref="RibbonItemSpec"/>. An item without an
/// action is disabled and its tooltip names the plan step that delivers it, so the whole specified ribbon is visible
/// from the first step.</summary>
public sealed partial class RibbonItemViewModel : ObservableObject
{
    private static readonly ICommand Unavailable = new RelayCommand(() => { }, () => false);

    private readonly RibbonAction? _action;
    private IReadOnlyList<RibbonChoice> _sourceChoices = [];

    /// <param name="label">The label in the UI language.</param>
    /// <param name="searchText">The label in every UI language, for the command palette.</param>
    /// <param name="help">CR-29: what the item does and how to use it (its tooltip), in the UI language; null = none.</param>
    internal RibbonItemViewModel(RibbonItemSpec spec, string label, string searchText, RibbonAction? action, string? help = null)
    {
        Spec = spec;
        _action = action;
        Label = label;
        SearchText = searchText;
        Command = action switch
        {
            RibbonAction.Command c => c.Run,
            RibbonAction.Pressed p => p.Run,
            RibbonAction.Toggle t => new RelayCommand(() => IsChecked = !t.Get()),
            RibbonAction.Choice or RibbonAction.Source => new RelayCommand(() => { }), // enabled: the button opens its options
            _ => Unavailable,
        };

        if (action is RibbonAction.Source source)
        {
            _sourceChoices = SourceChoices(source.Choices);
            // Lives as long as the ribbon (the shell's); the source belongs to the module, which outlives no ribbon.
            source.Choices.Changed += (_, _) =>
            {
                OnPropertyChanged(nameof(Value));
                // A source may say "changed" on every document edit: rebuild the menu only when its options did.
                if (!source.Choices.Options.SequenceEqual(_sourceChoices.Select(c => c.Label), StringComparer.Ordinal))
                {
                    _sourceChoices = SourceChoices(source.Choices);
                    OnPropertyChanged(nameof(Choices));
                }
            };
        }

        if (action is RibbonAction.Pressed pressed)
        {
            // Lives as long as the ribbon, like a combo's source.
            pressed.State.Changed += (_, _) => OnPropertyChanged(nameof(IsChecked));
        }

        var tip = string.IsNullOrEmpty(spec.Shortcut) ? Label : $"{Label} ({spec.Shortcut})";
        var note = IsAvailable || string.IsNullOrEmpty(spec.AvailableIn)
            ? null
            : Strings.RibbonNotAvailableYet.Replace("{0}", spec.AvailableIn, StringComparison.Ordinal);
        ToolTip = note is null ? tip : tip + Environment.NewLine + note;
        Tip = new RibbonTip(Label, spec.Shortcut, help, note);
    }

    private bool _isRunning;

    /// <summary>Pressed look (SH-05, spec.css .rb.on): this item's tool is the one running now. A toggle shows its
    /// state through <see cref="IsChecked"/>.</summary>
    public bool IsActive
    {
        get => _isRunning;
        set
        {
            if (_isRunning != value)
            {
                _isRunning = value;
                OnPropertyChanged();
            }
        }
    }

    public RibbonItemSpec Spec { get; }

    /// <summary>The KeyTip of the item within its tab (Alt, tab letter, then this runs it - SH-05).</summary>
    public string KeyTip { get; internal set; } = string.Empty;

    /// <summary>The whole line of an item that runs a command with an option ("ZOOM W"); null when it is the command alone.</summary>
    public string? OptionLine => _action is RibbonAction.Command { Line: { } line } && !string.Equals(line, CommandName, StringComparison.OrdinalIgnoreCase) ? line : null;

    /// <summary>The typed command a tool item runs (WIRE, SELECT, …), or null.</summary>
    public string? CommandName => _action switch
    {
        RibbonAction.Command c => c.CommandName,
        RibbonAction.Pressed p => p.CommandName,
        _ => null,
    };

    public string Id => Spec.Id;

    public string Label { get; }

    /// <summary>The label in every UI language (en and vi), so the palette finds an item in either.</summary>
    public string SearchText { get; }

    /// <summary>Shortcut or alias text ("Ctrl+V", "W"), or null.</summary>
    public string? Shortcut => Spec.Shortcut;

    /// <summary>Material Symbols icon name (SH-22).</summary>
    public string Icon => Spec.Icon;

    /// <summary>The value shown in a combo's box: the current option of a choice combo, else the spec's sample
    /// value (e.g. <c>1.5 mm²</c>); null for other items.</summary>
    public string? Value => _action switch
    {
        RibbonAction.Choice c => c.Current(),
        RibbonAction.Source s => s.Choices.Current,
        _ => Spec.Value,
    };

    /// <summary>The options a choice combo opens (Theme, Language, a module's CSA); empty for other items.</summary>
    public IReadOnlyList<RibbonChoice> Choices => _action switch
    {
        RibbonAction.Choice c => c.Options,
        RibbonAction.Source => _sourceChoices,
        _ => [],
    };

    public string ToolTip { get; }

    /// <summary>CR-29: the item's tooltip as shown on the ribbon - name, shortcut, how to use it.</summary>
    public RibbonTip Tip { get; }

    /// <summary>Whether the item does something in this build (has a bound action).</summary>
    public bool IsAvailable => _action is not null;

    public ICommand Command { get; }

    public bool IsLarge => Spec.Kind == RibbonItemKind.Large;

    public bool IsSmall => Spec.Kind == RibbonItemKind.Small;

    public bool IsToggle => Spec.Kind == RibbonItemKind.Toggle;

    public bool IsCombo => Spec.Kind == RibbonItemKind.Combo;

    /// <summary>On/off state of a toggle item; always false for other items.</summary>
    public bool IsChecked
    {
        get => _action switch
        {
            RibbonAction.Toggle t => t.Get(),
            RibbonAction.Pressed p => p.State.IsOn,
            _ => false,
        };
        set
        {
            if (_action is RibbonAction.Toggle t && t.Get() != value)
            {
                t.Set(value);
                OnPropertyChanged();
            }
            else if (_action is RibbonAction.Pressed p && p.State.IsOn != value)
            {
                p.Run.Execute(null); // the command flips the state; Changed re-reads it
                OnPropertyChanged();
            }
            else if (_action is RibbonAction.Command c && IsToggle)
            {
                // A toggle-shaped item bound to a command with no state to show: a click runs it, the box stays up.
                c.Run.Execute(null);
                OnPropertyChanged();
            }
        }
    }

    private static IReadOnlyList<RibbonChoice> SourceChoices(IRibbonChoices source) =>
        [.. source.Options.Select(o => new RibbonChoice(o, new RelayCommand(() => source.Choose(o))) { Swatch = SwatchBrush.Of(source.ColourOf(o)) })];

    /// <summary>Re-reads the toggle state when the state source changed one of its properties.</summary>
    internal void OnStateChanged(string? propertyName)
    {
        if (_action is RibbonAction.Toggle t && (propertyName is null || t.PropertyNames.Contains(propertyName)))
        {
            OnPropertyChanged(nameof(IsChecked));
        }

        if (_action is RibbonAction.Choice c && (propertyName is null || c.PropertyNames.Contains(propertyName)))
        {
            OnPropertyChanged(nameof(Value));
        }
    }
}

/// <summary>CR-29: a ribbon item's tooltip - its name and shortcut, what it does and how (from the contribution's
/// <c>&lt;label key&gt;_Help</c> text), and why it is not available yet.</summary>
public sealed record RibbonTip(string Title, string? Shortcut, string? Help, string? Note)
{
    public bool HasShortcut => !string.IsNullOrEmpty(Shortcut);

    public bool HasHelp => !string.IsNullOrEmpty(Help);

    public bool HasNote => !string.IsNullOrEmpty(Note);
}
