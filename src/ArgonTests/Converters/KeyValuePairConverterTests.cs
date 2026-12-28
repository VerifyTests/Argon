using Formatting = Argon.Formatting;

public class KeyValuePairConverterTests : TestFixtureBase
{
    [Fact]
    public void SerializeUsingInternalConverter()
    {
        var contractResolver = new DefaultContractResolver();
        var contract = (JsonObjectContract) contractResolver.ResolveContract(typeof(KeyValuePair<string, int>));

        Assert.Equal(typeof(KeyValuePairConverter), contract.InternalConverter.GetType());

        var values = new List<KeyValuePair<string, int>>
        {
            new("123", 123),
            new("456", 456)
        };

        var json = JsonConvert.SerializeObject(values, Formatting.Indented);

        XUnitAssert.AreEqualNormalized(
            """
            [
              {
                "Key": "123",
                "Value": 123
              },
              {
                "Key": "456",
                "Value": 456
              }
            ]
            """,
            json);

        var v2 = JsonConvert.DeserializeObject<IList<KeyValuePair<string, int>>>(json);

        Assert.Equal(2, v2.Count);
        Assert.Equal("123", v2[0].Key);
        Assert.Equal(123, v2[0].Value);
        Assert.Equal("456", v2[1].Key);
        Assert.Equal(456, v2[1].Value);
    }

    [Fact]
    public void DeserializeUnexpectedEnd()
    {
        var exception = Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<KeyValuePair<string, int>>("""{"Key": "123","""));
        Assert.Equal("Unexpected end when reading JSON. Path 'Key', line 1, position 14.", exception.Message);
    }

    [Theory]
    [InlineData("[]", "StartArray", 1)]
    [InlineData("""["a",1]""", "StartArray", 1)]
    [InlineData("5", "Integer", 1)]
    [InlineData("true", "Boolean", 4)]
    [InlineData("\"a\"", "String", 3)]
    public void DeserializeUnexpectedToken(string json, string token, int position)
    {
        var expected = $"Unexpected JSON token when reading KeyValuePair. Expected StartObject, got {token}. Path '', line 1, position {position}.";

        var exception = Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<KeyValuePair<string, int>>(json));
        Assert.Equal(expected, exception.Message);

        exception = Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<KeyValuePair<string, int>?>(json));
        Assert.Equal(expected, exception.Message);
    }

    [Theory]
    [InlineData("""{/*c*/"Key":"a","Value":2}""")]
    [InlineData("""{"Key":/*c*/"a","Value":2}""")]
    [InlineData("""{"Key":"a",/*c*/"Value":2}""")]
    [InlineData("""{"Key":"a","Value":/*c*/2}""")]
    [InlineData("""{"Key":"a","Value":2/*c*/}""")]
    [InlineData("""{"Key":"a",/*c*//*d*/"Other":{"Value":3},/*e*/"Value":2}""")]
    public void DeserializeWithComments(string json)
    {
        var pair = JsonConvert.DeserializeObject<KeyValuePair<string, int>>(json);

        Assert.Equal("a", pair.Key);
        Assert.Equal(2, pair.Value);
    }
}