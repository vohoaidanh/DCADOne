// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Localization;
using Dcad.App.Ribbon;

namespace Dcad.App.ViewModels;

/// <summary>One ribbon button, toggle or combo (SH-05). An item without an action is disabled and its tooltip
/// names the plan step that delivers it, so the whole specified ribbon is visible from the first step.</summary>
public sealed partial class RibbonItemViewModel : ObservableObject
{
    private static readonly ICommand Unavailable = new RelayCommand(() => { }, () => false);

    private readonly RibbonAction? _action;

    internal RibbonItemViewModel(RibbonItemDefinition definition, RibbonAction? action)
    {
        Definition = definition;
        _action = action;
        Label = RibbonStrings.Get(RibbonStrings.ItemKey(definition.Id));
        Command = action switch
        {
            RibbonAction.Command c => c.Run,
            RibbonAction.Toggle t => new RelayCommand(() => IsChecked = !t.Get()),
            RibbonAction.Choice => new RelayCommand(() => { }), // enabled: the button opens its options
            _ => Unavailable,
        };

        var tip = string.IsNullOrEmpty(definition.Shortcut) ? Label : $"{Label} ({definition.Shortcut})";
        ToolTip = IsAvailable
            ? tip
            : tip + Environment.NewLine + Strings.RibbonNotAvailableYet.Replace("{0}", definition.Step, StringComparison.Ordinal);
    }

    /// <summary>Pressed look (SH-05, spec.css .rb.on): this item's tool is the one running now.</summary>
    [ObservableProperty]
    private bool _isActive;

    public RibbonItemDefinition Definition { get; }

    /// <summary>The KeyTip of the item within its tab (Alt, tab letter, then this runs it - SH-05).</summary>
    public string KeyTip { get; internal set; } = string.Empty;

    /// <summary>The typed command a tool item runs (WIRE, SELECT, …), or null.</summary>
    public string? CommandName => (_action as RibbonAction.Command)?.CommandName;

    public string Id => Definition.Id;

    public string Label { get; }

    /// <summary>Material Symbols icon name (SH-22).</summary>
    public string Icon => Definition.Icon;

    /// <summary>The value shown in a combo's box: the current option of a choice combo, else the spec's sample
    /// value (e.g. <c>1.5 mm²</c>); null for other items.</summary>
    public string? Value => _action is RibbonAction.Choice c ? c.Current() : Definition.Value;

    /// <summary>The options a choice combo opens (Theme, Language); empty for other items.</summary>
    public IReadOnlyList<RibbonChoice> Choices => (_action as RibbonAction.Choice)?.Options ?? [];

    public string ToolTip { get; }

    /// <summary>Whether the item does something in this build (has a bound action).</summary>
    public bool IsAvailable => _action is not null;

    public ICommand Command { get; }

    public bool IsLarge => Definition.Size == RibbonItemSize.Large;

    public bool IsSmall => Definition.Size == RibbonItemSize.Small;

    public bool IsToggle => Definition.Size == RibbonItemSize.Toggle;

    public bool IsCombo => Definition.Size == RibbonItemSize.Combo;

    /// <summary>On/off state of a toggle item; always false for other items.</summary>
    public bool IsChecked
    {
        get => _action is RibbonAction.Toggle t && t.Get();
        set
        {
            if (_action is RibbonAction.Toggle t && t.Get() != value)
            {
                t.Set(value);
                OnPropertyChanged();
            }
        }
    }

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
