// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Input;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>SC-TOOL-02: the options of the place tool in the Properties panel's Tool tab.</summary>
public sealed partial class PlaceToolOptionsView : UserControl
{
    private PlaceSymbolOptionsViewModel? _followed;

    public PlaceToolOptionsView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => FollowSymbolOptions();
        ValueBox.KeyDown += OnValueKeyDown;
        ValueBox.LostFocus += (_, _) => Symbol?.CommitValue();
    }

    private PlaceSymbolOptionsViewModel? Symbol => (DataContext as PlaceToolOptionsViewModel)?.Symbol;

    /// <summary>A pick is done: Space, R, M, Tab and Esc are the tool's again, not this drop-down's.</summary>
    private void OnDropDownClosed(object? sender, EventArgs e) => (DataContext as PlaceToolOptionsViewModel)?.ReturnKeysToPage();

    private void OnSymbolDropDownClosed(object? sender, EventArgs e) => Symbol?.ReturnKeysToPage();

    /// <summary>A preset was picked (SF-04): apply it and give the keys back to the page.</summary>
    private void OnValueDropDownClosed(object? sender, EventArgs e) => Symbol?.CommitValue();

    /// <summary>Enter or Tab applies the value, Esc restores the applied one; both return the focus to the page (SF-04).</summary>
    private void OnValueKeyDown(object? sender, KeyEventArgs e)
    {
        if (Symbol is not { } symbol)
        {
            return;
        }

        if (e.Key is Key.Enter or Key.Tab)
        {
            symbol.CommitValue();
            e.Handled = true;
        }
        else if (e.Key is Key.Escape)
        {
            symbol.RestoreValue();
            e.Handled = true;
        }
    }

    /// <summary>V on the page asks the value box for the focus (SF-04).</summary>
    private void FollowSymbolOptions()
    {
        if (_followed is not null)
        {
            _followed.FocusValueRequested -= OnFocusValueRequested;
        }

        _followed = Symbol;
        if (_followed is not null)
        {
            _followed.FocusValueRequested += OnFocusValueRequested;
        }
    }

    private void OnFocusValueRequested(object? sender, EventArgs e) => ValueBox.Focus();
}
