// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.App.ViewModels;

/// <summary>A piece of a line's message: plain text, or (naming an entity) a link.</summary>
public sealed record OutputLinePart(string Text, EntityRef? Entity = null)
{
    public bool IsLink => Entity is not null;
}

/// <summary>A line of the Output panel (SH-12): time, source, message.</summary>
public sealed record OutputLine(DateTime Time, string Source, MessageSeverity Severity, IReadOnlyList<OutputLinePart> Parts)
{
    public string TimeText => Time.ToString("HH:mm:ss", CultureInfo.InvariantCulture);

    public bool IsError => Severity == MessageSeverity.Error;

    public bool IsWarning => Severity == MessageSeverity.Warning;

    public bool IsSuccess => Severity == MessageSeverity.Success;
}

/// <summary>A list of lines shown by <see cref="Views.OutputLinesView"/>: the Output tab's, the Command history tab's.</summary>
public sealed partial class OutputLogViewModel
{
    /// <summary>A link was clicked.</summary>
    public event EventHandler<EntityRef>? EntityClicked;

    public ObservableCollection<OutputLine> Lines { get; } = [];

    [RelayCommand]
    private void OpenEntity(OutputLinePart part)
    {
        if (part.Entity is { } entity)
        {
            EntityClicked?.Invoke(this, entity);
        }
    }
}
