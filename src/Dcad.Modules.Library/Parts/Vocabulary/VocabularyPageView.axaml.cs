// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data;

namespace Dcad.Modules.Library.Parts.Vocabulary;

/// <summary>P9: a vocabulary table; the grid's columns are built from the view model's.</summary>
public sealed partial class VocabularyPageView : UserControl
{
    public VocabularyPageView() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Grid.Columns.Clear();
        if (DataContext is not VocabularyPageViewModel viewModel)
        {
            return;
        }

        for (var i = 0; i < viewModel.Columns.Count; i++)
        {
            Grid.Columns.Add(new DataGridTextColumn
            {
                Header = viewModel.Columns[i].Header,
                Binding = new Binding($"{nameof(VocabularyRowViewModel.Cells)}[{i.ToString(CultureInfo.InvariantCulture)}].{nameof(VocabularyCellViewModel.Text)}") { Mode = BindingMode.TwoWay },
            });
        }
    }
}
