// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core;

/// <summary>
/// CR-57: a task somebody starts and does not wait for (a command that opens a dialog). Discarding it (<c>BackgroundTask.Run(OpenAsync()</c>)) would hide what
/// goes wrong in it: the user presses, nothing happens, and nobody knows why. An architecture test keeps it to this one way.
/// </summary>
public static class BackgroundTask
{
    /// <summary>Lets <paramref name="task"/> run. What it throws goes to where it was started from: the application's own handler of what nothing
    /// else caught, which says it and writes it down. A cancelled task is no failure.</summary>
    /// <param name="task">Null does nothing, for <c>viewModel?.SaveAsync()</c>.</param>
    public static void Run(Task? task)
    {
        if (task is null || task.IsCompletedSuccessfully)
        {
            return;
        }

        if (SynchronizationContext.Current is null)
        {
            return; // on no particular thread (a timer): throwing there would end the process; the application hears of it as an unobserved task
        }

        Wait(task);
    }

    private static async void Wait(Task task)
    {
        try
        {
            await task.ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
        }
    }
}
