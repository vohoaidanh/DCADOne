// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.App.Commands;

/// <summary>
/// Resolves typed text (a command's name or one of its aliases, case-insensitive) to its
/// <see cref="CommandDescriptor"/>. The single source both the command line and any menu/toolbar
/// item invoke, per docs/07-ui-ux.md section 4: "Command line and toolbar invoke the same command
/// objects."
/// </summary>
public sealed class CommandRegistry
{
    private readonly Dictionary<string, CommandDescriptor> _byKey = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<CommandDescriptor> _commands = [];

    public IReadOnlyList<CommandDescriptor> Commands => _commands;

    /// <summary>Registers <paramref name="descriptor"/>.</summary>
    /// <exception cref="InvalidOperationException">Its name or an alias is already registered by another descriptor (e.g. two plugins both claiming "L").</exception>
    public void Register(CommandDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        foreach (var key in Keys(descriptor))
        {
            if (_byKey.TryGetValue(key, out var existing) && existing != descriptor)
            {
                throw new InvalidOperationException($"'{key}' is already registered by command '{existing.Name}'.");
            }
        }

        _commands.Add(descriptor);
        foreach (var key in Keys(descriptor))
        {
            _byKey[key] = descriptor;
        }
    }

    private static IEnumerable<string> Keys(CommandDescriptor descriptor)
    {
        yield return descriptor.Name;
        foreach (var alias in descriptor.Aliases)
        {
            yield return alias;
        }
    }

    public bool TryResolve(string input, out CommandDescriptor? descriptor) =>
        _byKey.TryGetValue(input.Trim(), out descriptor);
}
