// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Dcad.App.ViewModels;

/// <summary>
/// The toast at the bottom-left of the drawing (SH-16): a success message fades after 3 s; an error stays until it
/// is dismissed (and the shell opens the Output panel with the details). One toast at a time, the newest wins.
/// </summary>
public sealed partial class ToastViewModel(TimeProvider? timeProvider = null) : ObservableObject, IDisposable
{
    /// <summary>How long a success toast stays (SH-16).</summary>
    public static readonly TimeSpan SuccessDuration = TimeSpan.FromSeconds(3);

    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    private ITimer? _timer;
    private int _generation;

    [ObservableProperty]
    private string? _text;

    [ObservableProperty]
    private bool _isError;

    [ObservableProperty]
    private bool _isVisible;

    public void ShowSuccess(string text) => Show(text, isError: false);

    public void ShowError(string text) => Show(text, isError: true);

    [RelayCommand]
    private void Dismiss()
    {
        _timer?.Dispose();
        _timer = null;
        IsVisible = false;
    }

    private void Show(string text, bool isError)
    {
        _timer?.Dispose();
        _timer = null;
        Text = text;
        IsError = isError;
        IsVisible = true;
        if (isError)
        {
            return;
        }

        // Hide on the thread that showed it (the UI thread); an older timer never hides a newer toast.
        var generation = ++_generation;
        var context = SynchronizationContext.Current;
        _timer = _time.CreateTimer(
            _ =>
            {
                void Hide()
                {
                    if (generation == _generation)
                    {
                        IsVisible = false;
                    }
                }

                if (context is null)
                {
                    Hide();
                }
                else
                {
                    context.Post(_ => Hide(), null);
                }
            },
            null,
            SuccessDuration,
            Timeout.InfiniteTimeSpan);
    }

    public void Dispose() => _timer?.Dispose();
}
