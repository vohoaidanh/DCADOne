// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Templates;

namespace Dcad.App.Views;

/// <summary>CR-25 (D-110): the rows of property fields (its data context is a list of field view models).</summary>
public partial class PropertyFieldList : UserControl
{
    /// <summary>A longer list (the technical data of a controller) makes only the rows in view.</summary>
    private const int MostRowsMadeAtOnce = 30;

    private static readonly FuncTemplate<Panel?> InView = new(() => new VirtualizingStackPanel());

    public PropertyFieldList()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is ICollection { Count: > MostRowsMadeAtOnce })
            {
                FieldRows.ItemsPanel = InView;
            }
            else
            {
                FieldRows.ClearValue(ItemsControl.ItemsPanelProperty);
            }
        };
    }
}
