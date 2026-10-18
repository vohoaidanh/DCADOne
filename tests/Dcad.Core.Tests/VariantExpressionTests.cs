// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Variants;

namespace Dcad.Core.Tests;

public sealed class VariantExpressionTests
{
    [Theory]
    [InlineData("LED", "LED", true)]
    [InlineData("LED", "", false)]
    [InlineData("!LED", "", true)]
    [InlineData("A | B & C", "A", true)]
    [InlineData("A | B & C", "B", false)]
    [InlineData("(A | B) & C", "A", false)]
    [InlineData("(A | B) & C", "A,C", true)]
    [InlineData("!(A & B)", "A,B", false)]
    [InlineData("!!A", "A", true)]
    [InlineData(" A&!B ", "A", true)]
    [InlineData("DIESEL_2", "DIESEL_2", true)]
    public void Evaluate_RespectsPrecedenceAndParentheses(string text, string enabled, bool expected)
    {
        var options = enabled.Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);

        Assert.Equal(expected, VariantExpression.Parse(text).Evaluate(options));
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("   ", 0)]
    [InlineData("A &", 3)]
    [InlineData("(A | B", 6)]
    [InlineData("A B", 2)]
    [InlineData("A + B", 2)]
    [InlineData("&A", 0)]
    public void TryParse_ReportsErrorPosition(string text, int position)
    {
        Assert.False(VariantExpression.TryParse(text, out var expression, out var error));
        Assert.Null(expression);
        Assert.Equal(position, error!.Position);
    }

    [Fact]
    public void Parse_ThrowsWithPosition()
    {
        var ex = Assert.Throws<FormatException>(() => VariantExpression.Parse("A |"));

        Assert.Contains("position 3", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ReferencedCodes_AndText()
    {
        var expression = VariantExpression.Parse(" LED & !(BASE | LED) ");

        Assert.Equal(["BASE", "LED"], expression.ReferencedCodes.Order(StringComparer.Ordinal).ToArray());
        Assert.Equal("LED & !(BASE | LED)", expression.ToString());
    }

    [Fact]
    public void IsPresent_TreatsEmptyAsAlways()
    {
        var none = new HashSet<string>();

        Assert.True(VariantExpression.IsPresent(null, none));
        Assert.True(VariantExpression.IsPresent(" ", none));
        Assert.False(VariantExpression.IsPresent("LED", none));
    }

    [Theory]
    [InlineData("LED", true)]
    [InlineData("A_1", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("A-1", false)]
    public void IsValidCode(string? code, bool valid) => Assert.Equal(valid, VariantExpression.IsValidCode(code));
}
