// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Commands.Extensions;

namespace Dcad.Core.Tests;

public sealed class ExtensionKeysTests
{
    [Theory]
    [InlineData("acme.panel/rails.json")]
    [InlineData("acme/sub/dir/items.v2.json")]
    [InlineData("a/b_c-d.json")]
    public void IsValidFilePath_AcceptsPortablePaths(string path) => Assert.True(ExtensionKeys.IsValidFilePath(path));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("rails.json")]
    [InlineData("acme/rails.txt")]
    [InlineData("acme/../rails.json")]
    [InlineData("acme/./rails.json")]
    [InlineData("/acme/rails.json")]
    [InlineData("acme//rails.json")]
    [InlineData("acme\rails.json")]
    [InlineData("Acme/rails.json")]
    [InlineData("acme/Rails.json")]
    [InlineData("acme/nul.json")]
    [InlineData("com1/rails.json")]
    [InlineData("acme/.hidden.json")]
    [InlineData("acme./rails.json")]
    [InlineData("acme/r..json")]
    public void IsValidFilePath_RejectsUnsafeOrNonPortablePaths(string? path) => Assert.False(ExtensionKeys.IsValidFilePath(path));

    [Fact]
    public void IsValidFilePath_RejectsVeryLongPaths() =>
        Assert.False(ExtensionKeys.IsValidFilePath("acme/" + new string('a', 200) + ".json"));

    [Theory]
    [InlineData("acme.rail", "acme")]
    [InlineData("acme.panel.rail", "acme.panel")]
    [InlineData("nodot", "nodot")]
    public void PluginIdOf_IsEverythingBeforeTheLastDot(string key, string pluginId) => Assert.Equal(pluginId, ExtensionKeys.PluginIdOf(key));

    [Theory]
    [InlineData("acme.panel/rails.json", "acme.panel")]
    [InlineData("acme/a/b.json", "acme")]
    [InlineData("noslash", "noslash")]
    public void PluginIdOfFile_IsTheFirstFolder(string path, string pluginId) => Assert.Equal(pluginId, ExtensionKeys.PluginIdOfFile(path));

    [Theory]
    [InlineData("con", true)]
    [InlineData("CON", true)]
    [InlineData("nul.json", true)]
    [InlineData("lpt9.tar.gz", true)]
    [InlineData(".git", true)]
    [InlineData("name.", true)]
    [InlineData(" name", true)]
    [InlineData("name ", true)]
    [InlineData("", true)]
    [InlineData("console", false)]
    [InlineData("com10", false)]
    [InlineData("bosch", false)]
    public void PortableFileNames_IsReserved(string name, bool reserved) => Assert.Equal(reserved, PortableFileNames.IsReserved(name));

    [Fact]
    public void NullArguments_AreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => ExtensionKeys.PluginIdOf(null!));
        Assert.Throws<ArgumentNullException>(() => ExtensionKeys.PluginIdOfFile(null!));
        Assert.Throws<ArgumentNullException>(() => PortableFileNames.IsReserved(null!));
    }
}
