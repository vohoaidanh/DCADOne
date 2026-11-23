// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Dcad.App.ViewModels;

namespace Dcad.App.Views;

/// <summary>CR-20: a command's question in a dialog; closes once answered or cancelled (the title bar's X cancels). A
/// one-letter question also takes the letter from the keyboard; a typed one starts in its text box.</summary>
public sealed partial class CommandQuestionDialog : Window
{
    private CommandQuestionViewModel? _viewModel;
    private bool _closing;

    public CommandQuestionDialog()
    {
        InitializeComponent();
        Opened += (_, _) =>
        {
            if (_viewModel?.TakesText == true)
            {
                AnswerBox.Focus();
            }
        };
        // CR-30: a value double-clicked is the answer; Down in the text box moves into the list.
        ValueList.DoubleTapped += (_, _) =>
        {
            if (_viewModel is { } question && ValueList.SelectedItem is Dcad.Sdk.Ui.CommandValue value)
            {
                question.Pick(value);
            }
        };
        AnswerBox.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Down && _viewModel is { HasValues: true } && ValueList.ItemCount > 0)
            {
                ValueList.SelectedIndex = Math.Max(ValueList.SelectedIndex, 0);
                ValueList.ContainerFromIndex(ValueList.SelectedIndex)?.Focus();
                e.Handled = true;
            }
        };
        KeyDown += (_, e) =>
        {
            if (_viewModel is { HasChoices: true } question && e.KeySymbol is { Length: 1 } letter && question.ChooseKey(letter[0]))
            {
                e.Handled = true;
            }
        };
        Closing += (_, _) =>
        {
            if (!_closing && _viewModel is { Answer: null } open)
            {
                _closing = true;
                open.CancelCommand.Execute(null);
            }
        };
        DataContextChanged += (_, _) =>
        {
            if (_viewModel is not null)
            {
                _viewModel.Closed -= OnClosed;
            }

            _viewModel = DataContext as CommandQuestionViewModel;
            if (_viewModel is not null)
            {
                _viewModel.Closed += OnClosed;
            }
        };
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        if (!_closing)
        {
            _closing = true;
            Close();
        }
    }
}
