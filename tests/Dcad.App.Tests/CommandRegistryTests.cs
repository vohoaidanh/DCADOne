// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Commands;
using Dcad.Sdk.Ui;

namespace Dcad.App.Tests;

/// <summary>M5-T4: alias resolution, the registry's core job.</summary>
public sealed class CommandRegistryTests
{
    private sealed class NoopSession : ICommandSession
    {
        public string? Start(string arguments) => null;

        public string? HandleInput(string input) => null;
    }

    private static CommandDescriptor NewDescriptor(string name, params string[] aliases) =>
        new(name, aliases, () => new NoopSession());

    [Fact]
    public void TryResolve_ByCanonicalName_Succeeds()
    {
        var registry = new CommandRegistry();
        registry.Register(NewDescriptor("WIRE", "W"));

        Assert.True(registry.TryResolve("WIRE", out var descriptor));
        Assert.Equal("WIRE", descriptor!.Name);
    }

    [Fact]
    public void TryResolve_ByAlias_ResolvesTheSameDescriptorAsTheName()
    {
        var registry = new CommandRegistry();
        registry.Register(NewDescriptor("WIRE", "W"));

        Assert.True(registry.TryResolve("W", out var byAlias));
        Assert.True(registry.TryResolve("WIRE", out var byName));
        Assert.Same(byName, byAlias);
    }

    [Theory]
    [InlineData("wire")]
    [InlineData("Wire")]
    [InlineData("  WIRE  ")]
    public void TryResolve_IsCaseInsensitiveAndTrimsWhitespace(string input)
    {
        var registry = new CommandRegistry();
        registry.Register(NewDescriptor("WIRE", "W"));

        Assert.True(registry.TryResolve(input, out var descriptor));
        Assert.Equal("WIRE", descriptor!.Name);
    }

    [Fact]
    public void TryResolve_UnknownInput_ReturnsFalse()
    {
        var registry = new CommandRegistry();
        registry.Register(NewDescriptor("WIRE", "W"));

        Assert.False(registry.TryResolve("NOSUCHCOMMAND", out var descriptor));
        Assert.Null(descriptor);
    }

    [Fact]
    public void Commands_ListsEveryRegisteredDescriptorOnce()
    {
        var registry = new CommandRegistry();
        registry.Register(NewDescriptor("WIRE", "W"));
        registry.Register(NewDescriptor("UNDO"));

        Assert.Equal(2, registry.Commands.Count);
    }

    [Fact]
    public void Register_WithAnAliasAlreadyClaimedByAnotherCommand_Throws()
    {
        var registry = new CommandRegistry();
        registry.Register(NewDescriptor("MOVE", "M"));

        var ex = Assert.Throws<InvalidOperationException>(() => registry.Register(NewDescriptor("MIRROR", "M")));
        Assert.Contains("MOVE", ex.Message);
    }

    [Fact]
    public void Register_WithANameAlreadyClaimedAsAnotherCommandsAlias_Throws()
    {
        var registry = new CommandRegistry();
        registry.Register(NewDescriptor("WIRE", "W"));

        Assert.Throws<InvalidOperationException>(() => registry.Register(NewDescriptor("W")));
    }

    [Fact]
    public void Register_DoesNotPartiallyApplyARejectedDescriptor()
    {
        // MOVE collides via its second alias ("M"); neither "MOVE" nor its first alias ("MV") should
        // end up resolvable; a partial registration would leave the registry in an inconsistent state.
        var registry = new CommandRegistry();
        registry.Register(NewDescriptor("MIRROR", "M"));

        Assert.Throws<InvalidOperationException>(() => registry.Register(NewDescriptor("MOVE", "MV", "M")));

        Assert.False(registry.TryResolve("MOVE", out _));
        Assert.False(registry.TryResolve("MV", out _));
    }

    // docs/ui SH-25: (active workspace, alias) first, then the global scope.
    [Theory]
    [InlineData("schematic", "SP", "SPLICE")]
    [InlineData("harness", "SP", "SPLICENODE")]
    [InlineData("schematic", "U", "UNDO")]
    [InlineData("harness", "U", "UNDO")]
    public void TryResolve_UsesTheActiveScopeFirst_ThenTheGlobalScope(string activeScope, string typed, string expected)
    {
        var registry = new CommandRegistry { ActiveScope = activeScope };
        registry.Register(NewDescriptor("SPLICE", "SP") with { Scope = "schematic" });
        registry.Register(NewDescriptor("SPLICENODE", "SP") with { Scope = "harness" });
        registry.Register(NewDescriptor("UNDO", "U"));

        Assert.True(registry.TryResolve(typed, out var descriptor));
        Assert.Equal(expected, descriptor!.Name);
    }

    [Fact]
    public void ACommandOfAnotherWorkspace_DoesNotResolve_AndIsNotVisible()
    {
        var registry = new CommandRegistry { ActiveScope = "schematic" };
        registry.Register(NewDescriptor("SEGMENT", "SG") with { Scope = "harness" });

        Assert.False(registry.TryResolve("SG", out _));
        Assert.DoesNotContain(registry.VisibleCommands, c => c.Name == "SEGMENT");
    }

    [Fact]
    public void Register_TheSameAliasTwiceInOneScope_Throws()
    {
        var registry = new CommandRegistry();
        registry.Register(NewDescriptor("SPLICE", "SP") with { Scope = "schematic" });

        Assert.Throws<InvalidOperationException>(() => registry.Register(NewDescriptor("SPLIT", "sp") with { Scope = "schematic" }));
    }

    [Fact]
    public void TheBuiltInCommands_AreScoped_GlobalOnesStayGlobal()
    {
        var path = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json");
        var commands = new Dcad.App.ViewModels.MainWindowViewModel(new Dcad.App.Settings.AppSettingsStore(path)).CommandLine.Registry.Commands;
        string? ScopeOf(string name) => commands.Single(c => c.Name == name).Scope;

        Assert.Null(ScopeOf("UNDO"));
        Assert.Null(ScopeOf("DRC"));
        Assert.Null(ScopeOf("ZOOM")); // the module's, still global
        Assert.Equal(Dcad.Modules.Schematic.SchematicModule.WorkspaceId, ScopeOf("WIRE"));
    }
}
