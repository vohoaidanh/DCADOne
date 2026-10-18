// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Reflection;

namespace Dcad.Core.Tests;

/// <summary>All typed ids share one contract: UUID v7, text round-trip, ordering consistent with text.</summary>
public sealed class IdTypesTests
{
    public static TheoryData<Type> IdTypes => new(
        typeof(DeviceId).Assembly.GetTypes()
            .Where(t => t is { IsValueType: true, IsPublic: true } && t.Name.EndsWith("Id", StringComparison.Ordinal)
                        && t.GetProperty("Value")?.PropertyType == typeof(Guid))
            .OrderBy(t => t.Name, StringComparer.Ordinal));

    [Fact]
    public void AllThirteenIdTypesAreCovered() => Assert.Equal(13, IdTypes.Count);

    [Theory]
    [MemberData(nameof(IdTypes))]
    public void IdType_FollowsTheContract(Type type)
    {
        var create = type.GetMethod("New", BindingFlags.Public | BindingFlags.Static)!;
        var parse = type.GetMethod("Parse", BindingFlags.Public | BindingFlags.Static)!;
        var a = create.Invoke(null, null)!;
        var b = create.Invoke(null, null)!;
        var (low, high) = string.CompareOrdinal(a.ToString(), b.ToString()) < 0 ? (a, b) : (b, a);

        Assert.Equal(a, parse.Invoke(null, [a.ToString()!]));
        Assert.Equal(7, ((Guid)type.GetProperty("Value")!.GetValue(a)!).Version);
        Assert.True(Op(type, "op_LessThan", low, high));
        Assert.True(Op(type, "op_LessThanOrEqual", low, high));
        Assert.True(Op(type, "op_GreaterThan", high, low));
        Assert.True(Op(type, "op_GreaterThanOrEqual", high, low));
        Assert.False(Op(type, "op_LessThan", high, low));
        Assert.Equal(0, (int)type.GetMethod("CompareTo", [type])!.Invoke(a, [a])!);
        Assert.True(typeof(IComparable<>).MakeGenericType(type).IsAssignableFrom(type));
    }

    private static bool Op(Type type, string name, object left, object right) =>
        (bool)type.GetMethod(name, BindingFlags.Public | BindingFlags.Static)!.Invoke(null, [left, right])!;
}
