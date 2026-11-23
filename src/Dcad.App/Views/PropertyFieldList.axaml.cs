// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;

namespace Dcad.App.Views;

/// <summary>CR-25 (D-110): the rows of property fields (its data context is a list of field view models).</summary>
public partial class PropertyFieldList : UserControl
{
    public PropertyFieldList() => InitializeComponent();
}
