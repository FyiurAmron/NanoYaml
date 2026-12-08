using System;
using System.Collections.Generic;
using System.Globalization;
using Xunit;

namespace Vaxquis.NanoYaml.Tests;

public class NanoYamlScalarCodecTests {
    public record Address(string? Area, string Id);
    public record Start(Address? Location);
    public record Count(int Value);
    public record Label(string Name);
    public record struct Token(string Text);

    const string InvalidAddress = "Expected `id` or `area/id`";

    static bool IsComponent(string? value) =>
        value is { Length: > 0 } && !value.Contains('/');

    static readonly ScalarCodec<Address> addressCodec = new(
        read: text => text.Split('/') switch {
            [string id] when IsComponent(id) => new Address(null, id),
            [string area, string id] when IsComponent(area) && IsComponent(id) => new Address(area, id),
            _ => throw new FormatException(InvalidAddress),
        },
        write: address => address switch {
            { Area: null, Id: var id } when IsComponent(id) => id,
            { Area: string area, Id: var id } when IsComponent(area) && IsComponent(id) => $"{area}/{id}",
            _ => throw new FormatException(InvalidAddress),
        });

    static readonly NanoYaml.Deserializer reader = new(scalarCodecs: [addressCodec]);
    static readonly NanoYaml.Serializer writer = new(scalarCodecs: [addressCodec]);

    [Theory]
    [InlineData(null, "street")]
    [InlineData("oldschool", "oldschool/street")]
    [InlineData(null, "~")]
    [InlineData(null, "a: b")]
    public void CodecRoundTripsAnAddressField(string? area, string scalar) {
        Start expected = new(new Address(area, area is null ? scalar : "street"));
        string yaml = writer.Serialize(expected);
        Assert.Equal(scalar, NanoYaml.Deserialize<Dictionary<string, string>>(yaml)["Location"]);
        Assert.Equal(expected, reader.Deserialize<Start>(yaml));
    }

    [Fact]
    public void CodecLeavesNullsAndDefaultBindingAlone() {
        const string mapping = "Location: {Area: oldschool, Id: street}";
        Start expected = new(new Address("oldschool", "street"));
        Assert.Equal(expected, reader.Deserialize<Start>("Location: oldschool/street"));
        Assert.Equal(new Start(new Address(null, "street")), reader.Deserialize<Start>("Location: street"));
        Assert.Null(reader.Deserialize<Start>("Location: ~").Location);
        Assert.Null(reader.Deserialize<Start>(writer.Serialize(new Start(null))).Location);
        Assert.Equal(expected, NanoYaml.Deserialize<Start>(mapping));
        Assert.Equal(expected, NanoYaml.Deserialize<Start>(NanoYaml.Serialize(expected)));
        Assert.Throws<NanoYamlException>(() => reader.Deserialize<Start>(mapping));
    }

    [Theory]
    [InlineData("oldschool//street")]
    [InlineData("/street")]
    [InlineData("oldschool/")]
    [InlineData("\"\"")]
    public void InvalidScalarIsRejectedByTheReader(string scalar) {
        var error = Assert.Throws<FormatException>(() => reader.Deserialize<Start>($"Location: {scalar}"));
        Assert.Equal(InvalidAddress, error.Message);
    }

    [Fact]
    public void InvalidAddressIsRejectedByTheWriter() {
        var error = Assert.Throws<FormatException>(() => writer.Serialize(new Address(null, "")));
        Assert.Equal(InvalidAddress, error.Message);
    }

    [Fact]
    public void CodecDelegateExceptionsPropagateUnchanged() {
        ArgumentException rejectedText = new("Codec reader failed");
        NanoYamlException rejectedValue = new("Codec writer failed");
        ScalarCodec<Token> codec = new(_ => throw rejectedText, _ => throw rejectedValue);
        NanoYaml.Deserializer deserializer = new(scalarCodecs: [codec]);
        NanoYaml.Serializer serializer = new(scalarCodecs: [codec]);
        var readError = Assert.Throws<ArgumentException>(() => deserializer.Deserialize<Token>("text"));
        var writeError = Assert.Throws<NanoYamlException>(() => serializer.Serialize(new Token("text")));
        Assert.Same(rejectedText, readError);
        Assert.Same(rejectedValue, writeError);
    }

    [Fact]
    public void CodecTreatsCollectionElementsAsScalarsInBlockAndFlow() {
        NanoYaml.Serializer flow = new(new(AutoFlowListCount: 2), [addressCodec]);
        List<Address?> addresses = [new(null, "street"), null];
        string yaml = flow.Serialize(addresses);
        Assert.EndsWith("[street, ~]", yaml);
        Assert.Equal(addresses, reader.Deserialize<List<Address?>>(yaml));
        Assert.Equal(addresses, reader.Deserialize<List<Address?>>(writer.Serialize(addresses)));
        Assert.Throws<NanoYamlException>(() => reader.Deserialize<List<Address?>>("[[street]]"));
    }

    [Fact]
    public void CodecRoundTripsNullableStructs() {
        ScalarCodec<Token> codec = new(text => new Token(text), token => token.Text);
        NanoYaml.Serializer serializer = new(scalarCodecs: [codec]);
        NanoYaml.Deserializer deserializer = new(scalarCodecs: [codec]);
        Token? token = new Token("null");
        Assert.Equal(token, deserializer.Deserialize<Token?>(serializer.Serialize(token)));
        Assert.Null(deserializer.Deserialize<Token?>(serializer.Serialize(null)));
        Assert.Throws<NanoYamlException>(() => deserializer.Deserialize<Token>("~"));
    }

    [Fact]
    public void CodecTakesPrecedenceOverBuiltInScalarWriters() {
        ScalarCodec<int> codec = new(
            text => int.Parse(text.AsSpan(1), CultureInfo.InvariantCulture),
            value => $"n{value.ToString(CultureInfo.InvariantCulture)}");
        NanoYaml.Serializer serializer = new(scalarCodecs: [codec]);
        NanoYaml.Deserializer deserializer = new(scalarCodecs: [codec]);
        Count expected = new(7);
        string yaml = serializer.Serialize(expected);
        Assert.EndsWith("Value: n7", yaml);
        Assert.Equal(expected, deserializer.Deserialize<Count>(yaml));
        string map = serializer.Serialize(new Dictionary<int, int> { [7] = 8 });
        Assert.EndsWith("n7: n8", map);
        Assert.Equal(8, deserializer.Deserialize<Dictionary<int, int>>(map)[7]);
    }

    [Fact]
    public void StringCodecDoesNotRewriteMemberNames() {
        ScalarCodec<string> codec = new(text => text[1..], text => $"@{text}");
        NanoYaml.Serializer flow = new(new(AutoFlowMapCount: 1), [codec]);
        NanoYaml.Deserializer deserializer = new(scalarCodecs: [codec]);
        Label expected = new("test");
        string yaml = flow.Serialize(expected);
        Assert.EndsWith("{Name: \"@test\"}", yaml);
        Assert.Equal(expected, deserializer.Deserialize<Label>(yaml));
    }
}
