// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Logging;

namespace Dcad.App.Tests;

/// <summary>
/// CR-57: hears what Avalonia says of bindings. A binding that finds nothing leaves its place empty and the application goes on - the parts
/// table stood empty for two weeks that way with every test green. A value that is null on the way (nothing selected yet) is no fault.
/// </summary>
internal sealed class BindingWatch : ILogSink, IDisposable
{
    private readonly ILogSink? _before = Logger.Sink;
    private readonly SortedSet<string> _broken = new(StringComparer.Ordinal);

    public BindingWatch() => Logger.Sink = this;

    /// <summary>Each binding that found nothing, once.</summary>
    public IReadOnlyCollection<string> Broken => _broken;

    public bool IsEnabled(LogEventLevel level, string area) =>
        (area == LogArea.Binding && level >= LogEventLevel.Warning) || _before?.IsEnabled(level, area) == true;

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate) => Log(level, area, source, messageTemplate, []);

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues)
    {
        var said = string.Join(" | ", propertyValues.Select(v => v?.ToString()));
        if (area == LogArea.Binding && level >= LogEventLevel.Warning && !said.Contains("is null", StringComparison.Ordinal))
        {
            _broken.Add($"{source?.GetType().Name}: {said}");
        }

        if (_before?.IsEnabled(level, area) == true)
        {
            _before.Log(level, area, source, messageTemplate, propertyValues);
        }
    }

    public void Dispose() => Logger.Sink = _before;
}
