// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;

namespace Dcad.Modules.Library.TitleBlocks;

/// <summary>The Title blocks tab: layout only; a double click on a card is Design.</summary>
public sealed partial class TitleBlocksView : UserControl
{
    public TitleBlocksView()
    {
        InitializeComponent();
        CardList.DoubleTapped += (_, _) =>
        {
            if (DataContext is TitleBlocksViewModel { DesignCommand: { } design } && design.CanExecute(null))
            {
                design.Execute(null);
            }
        };
    }
}
