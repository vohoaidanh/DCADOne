// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Tests;

/// <summary>
/// ADR 0023 §8 (step P6 a): a part's fields are its group's (the whole item) and its blocks' (each piece's electrical data);
/// a property definition no longer lists its groups.
/// </summary>
public sealed class PartFieldsTests
{
    private static readonly FunctionDefinition CoilType = new() { Id = FunctionTypeId.Parse("dcad/coil"), Points = ["A1", "A2"], Properties = ["coilVoltage", "coilPower"] };

    private static readonly FunctionDefinition ContactType = new() { Id = FunctionTypeId.Parse("dcad/contact-co"), Points = ["11", "12", "14"], Properties = ["ratedCurrentNO", "coilPower"] };

    private static readonly InMemoryPartCatalog Catalog = new(
        [],
        attributeDefs: [new AttributeDef("ipRating", AttributeKind.Text), new AttributeDef("coilVoltage", AttributeKind.Number) { Quantity = "voltage" }],
        functionTypes: [CoilType, ContactType],
        productGroups:
        [
            new ProductGroup { Id = ProductGroupId.Parse("electrical"), Kind = PartKind.Device, Properties = ["ipRating"] },
            new ProductGroup { Id = ProductGroupId.Relay, Functions = [CoilType.Id, ContactType.Id] },
        ]);

    private static Part Relay(params FunctionTypeId[] types) => TestParts.Relay with
    {
        Group = ProductGroupId.Relay,
        Properties = ValueDictionary.Create([new KeyValuePair<string, string>("weight", "12")]),
        FreeProperties = [],
        Functions = [.. types.Select((t, i) => new PartFunction { Id = $"f{i}", Type = t, Symbol = TestParts.RelayCoil.Id })],
    };

    [Fact]
    public void APartsFields_AreItsGroupsThenItsBlocks_EachOnce()
    {
        Assert.Equal(["ipRating", "coilVoltage", "coilPower", "ratedCurrentNO"], PartAttributes.FieldsOf(Relay(CoilType.Id, ContactType.Id), Catalog));
        Assert.Equal(["ipRating", "coilVoltage", "coilPower"], PartAttributes.FieldsOf(Relay(CoilType.Id), Catalog));
    }

    [Fact]
    public void APartWithNoFunctionsYet_HasTheFieldsOfTheBlocksItsGroupStartsWith() =>
        Assert.Equal(["ipRating", "coilVoltage", "coilPower", "ratedCurrentNO"], PartAttributes.FieldsOf(Relay(), Catalog));

    [Fact]
    public void APartsKeys_AreItsFields_ThenAnyOtherKeyItHasAValueFor()
    {
        Assert.Equal(["ipRating", "coilVoltage", "coilPower", "weight"], PartAttributes.Keys(Relay(CoilType.Id), Catalog));
        Assert.Equal(["ipRating", "coilVoltage"], PartAttributes.DefinitionsOf(Relay(CoilType.Id), Catalog, Catalog.AttributeDefs).Select(d => d.Key));
    }

    [Fact]
    public void ADefinition_IsFoundByItsKey_WhateverTheGroup() =>
        Assert.NotNull(PartAttributes.DefinitionOf(TestParts.Lamp, Catalog.AttributeDefs, "coilVoltage"));

    [Theory]
    [InlineData("f")]
    [InlineData("ABCD")]
    [InlineData("A1")]
    [InlineData("")]
    public void PartValidator_ChecksTheTagPrefix(string prefix) =>
        Assert.Contains(PartValidator.Validate(TestParts.Lamp with { TagPrefix = prefix }).Errors, e => e.Code == "PART_TAG_PREFIX_INVALID");

    [Theory]
    [InlineData("F")]
    [InlineData("GP")]
    [InlineData("ABC")]
    public void PartValidator_AcceptsOneToThreeCapitals(string prefix) =>
        Assert.DoesNotContain(PartValidator.Validate(TestParts.Lamp with { TagPrefix = prefix }).Errors, e => e.Code == "PART_TAG_PREFIX_INVALID");
}
