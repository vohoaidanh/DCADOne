// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Input;
using Dcad.Canvas.Avalonia;
using Dcad.Modules.Library.TitleBlocks;

namespace Dcad.Modules.Library.PlotFrames.Editor;

/// <summary>The gallery of title blocks: a click (or Enter) takes a card in hand, a drag carries its id as text to the page
/// (<see cref="BlockIdOf"/>).</summary>
public sealed partial class TitleBlockGalleryView : UserControl
{
    private const string DragPrefix = "titleblock:";

    public TitleBlockGalleryView()
    {
        InitializeComponent();
        CardList.Tapped += (_, e) => Take(RowDrag.RowAt<TitleBlockCardViewModel>(e));
        CardList.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && CardList.SelectedItem is TitleBlockCardViewModel card)
            {
                Take(card);
                e.Handled = true;
            }
        };
        RowDrag.Attach<TitleBlockCardViewModel>(CardList, card => DragPrefix + card.Id, _ => { }); // a drag that could not start is no loss: a click works
    }

    /// <summary>The block id a drag's text carries; null when it is not one of these.</summary>
    public static string? BlockIdOf(string? text) =>
        text is not null && text.StartsWith(DragPrefix, StringComparison.Ordinal) ? text[DragPrefix.Length..] : null;

    private void Take(TitleBlockCardViewModel? card)
    {
        if (card is not null && DataContext is TitleBlockGalleryViewModel gallery)
        {
            gallery.Take(card);
        }
    }
}
