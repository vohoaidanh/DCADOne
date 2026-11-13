// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Validation;

namespace Dcad.Core.Tests;

/// <summary>CORE-D1: the project's tag format (category default symbols were removed by ADR 0020).</summary>
public sealed class DrawingSettingsTests
{
    [Theory]
    [InlineData("{tag}", "A", "K1")]
    [InlineData("-{tag}", "A", "-K1")]
    [InlineData("+{location}-{tag}", "A", "+A-K1")]
    [InlineData("+{location}-{tag}", null, "-K1")]
    public void FormatTag_FollowsTheProjectOption(string format, string? location, string expected) =>
        Assert.Equal(expected, new DrawingSettings { TagFormat = format }.FormatTag("K1", location));

    [Fact]
    public void Validator_RejectsAnUnknownTagFormat()
    {
        var document = Fixture.Empty();
        document = document with { Settings = document.Settings with { Drawing = new DrawingSettings { TagFormat = "{oops}" } } };

        Assert.Contains(DocumentValidator.Validate(document, new InMemoryPartCatalog([])), e => e.Code == "SETTINGS_TAG_FORMAT_INVALID");
    }
}
