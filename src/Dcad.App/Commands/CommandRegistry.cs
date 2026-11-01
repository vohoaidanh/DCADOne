// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.App.Commands;

/// <summary>
/// The typed commands and their aliases, by scope (docs/ui SH-25): a command belongs to a workspace
/// (<c>schematic</c>, later <c>harness</c>) or to the global scope (<see cref="CommandDescriptor.Scope"/> null).
/// Typed text resolves in the <see cref="ActiveScope"/> first, then globally, so the same alias may mean
/// different commands in two workspaces (SP = splice on a wire / splice node). A name or alias registered twice
/// in the same scope is an error.
/// </summary>
public sealed class CommandRegistry
{
    private readonly Dictionary<(string Scope, string Key), CommandDescriptor> _byKey = new(ScopedKeyComparer.Instance);
    private readonly List<CommandDescriptor> _commands = [];

    /// <summary>Every registered command, all scopes.</summary>
    public IReadOnlyList<CommandDescriptor> Commands => _commands;

    /// <summary>The workspace whose commands resolve first (the active workspace, SH-04).</summary>
    public string? ActiveScope { get; set; } = CadCommands.SchematicScope;

    /// <summary>The commands that can be typed now: those of the active scope and the global ones.</summary>
    public IEnumerable<CommandDescriptor> VisibleCommands =>
        _commands.Where(c => c.Scope is null || string.Equals(c.Scope, ActiveScope, StringComparison.OrdinalIgnoreCase));

    /// <summary>Registers <paramref name="descriptor"/> in its scope.</summary>
    /// <exception cref="InvalidOperationException">Its name or an alias is already registered in the same scope by
    /// another descriptor (e.g. two plugins both claiming "L").</exception>
    public void Register(CommandDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        var scope = descriptor.Scope ?? string.Empty;
        foreach (var key in Keys(descriptor))
        {
            // Same scope: a clash. Global vs. a workspace: also a clash - the workspace command would hide the global
            // one (or the reverse) and one of them could never be typed. Two different workspaces may share a key.
            var existing = _byKey
                .Where(e => string.Equals(e.Key.Key, key, StringComparison.OrdinalIgnoreCase)
                            && (string.Equals(e.Key.Scope, scope, StringComparison.OrdinalIgnoreCase)
                                || e.Key.Scope.Length == 0 || scope.Length == 0))
                .Select(e => e.Value)
                .FirstOrDefault(d => d != descriptor);
            if (existing is not null)
            {
                throw new InvalidOperationException(
                    $"'{key}' is already registered by command '{existing.Name}' in scope '{existing.Scope ?? "global"}'.");
            }
        }

        _commands.Add(descriptor);
        foreach (var key in Keys(descriptor))
        {
            _byKey[(scope, key)] = descriptor;
        }
    }

    /// <summary>Resolves a typed name or alias: the active scope first, then the global scope.</summary>
    public bool TryResolve(string input, out CommandDescriptor? descriptor)
    {
        ArgumentNullException.ThrowIfNull(input);
        var key = input.Trim();
        if (ActiveScope is { } active && _byKey.TryGetValue((active, key), out descriptor))
        {
            return true;
        }

        return _byKey.TryGetValue((string.Empty, key), out descriptor);
    }

    /// <summary>Whether a name or alias can be typed in <paramref name="workspace"/> (its own commands and the global
    /// ones); for <see cref="Dcad.Sdk.Ui.UiScopes.AllWorkspaces"/> only the global ones.</summary>
    public bool CanType(string input, string workspace)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(workspace);
        var key = input.Trim();
        return _byKey.ContainsKey((string.Empty, key))
            || (workspace != Dcad.Sdk.Ui.UiScopes.AllWorkspaces && _byKey.ContainsKey((workspace, key)));
    }

    private static IEnumerable<string> Keys(CommandDescriptor descriptor)
    {
        yield return descriptor.Name;
        foreach (var alias in descriptor.Aliases)
        {
            yield return alias;
        }
    }

    /// <summary>Scope and key compared case-insensitively (typed "w" = "W").</summary>
    private sealed class ScopedKeyComparer : IEqualityComparer<(string Scope, string Key)>
    {
        public static readonly ScopedKeyComparer Instance = new();

        public bool Equals((string Scope, string Key) x, (string Scope, string Key) y) =>
            string.Equals(x.Scope, y.Scope, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.Key, y.Key, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string Scope, string Key) obj) =>
            HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Scope), StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Key));
    }
}
