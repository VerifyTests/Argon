/// <summary>
/// A value that can't be converted is reported as a <see cref="JsonException" /> that has the path and
/// line, instead of as the exception of the framework method that converts it.
/// </summary>
public class InvalidValueTests : TestFixtureBase
{
    class Target<T>
    {
        public T Value { get; set; }
    }

    static JsonException Read<T>(string value, params JsonConverter[] converters)
    {
        var json = $$"""
                     {
                       "Value": {{value}}
                     }
                     """;

        // from text, and from tokens
        var exception = Assert.ThrowsAny<JsonException>(() => JsonConvert.DeserializeObject<Target<T>>(json, converters));
        Assert.Contains(" Path 'Value", exception.Message);
        Assert.Contains(", line 2, position ", exception.Message);

        var serializer = JsonSerializer.Create(
            new()
            {
                Converters = [.. converters]
            });
        var tokenException = Assert.ThrowsAny<JsonException>(() => JObject.Parse(json).ToObject<Target<T>>(serializer));
        Assert.Contains(" Path 'Value", tokenException.Message);
        Assert.Contains(", line 2, position ", tokenException.Message);

        return exception;
    }

    [Theory]
    [InlineData("'!'")]
    [InlineData("'abc'")]
    [InlineData("'AQ='")]
    [InlineData("'00000000-0000-0000-0000-00000000000Z'")]
    public void Base64(string value)
    {
        var exception = Read<byte[]>(value);

        Assert.StartsWith("Error reading bytes. The string is not valid base64. Path 'Value', line 2, position ", exception.Message);
        Assert.IsType<FormatException>(exception.InnerException);
    }

    [Theory]
    [InlineData("300")]
    [InlineData("256")]
    [InlineData("-1")]
    [InlineData("99999999999999999999")]
    [InlineData("-99999999999999999999")]
    public void ByteInArray(string value)
    {
        var exception = Read<byte[]>($"[1, {value}]");

        Assert.StartsWith($"Could not convert integer to byte: {value}. Path 'Value[1]', line 2, position ", exception.Message);
        Assert.IsType<OverflowException>(exception.InnerException);
    }

    [Fact]
    public void ByteArrayConstructorParameter()
    {
        var exception = Assert.Throws<JsonReaderException>(() => JsonConvert.DeserializeObject<BytesRecord>("{'Bytes':'!'}"));
        Assert.Equal("Error reading bytes. The string is not valid base64. Path 'Bytes', line 1, position 12.", exception.Message);
    }

    record BytesRecord(byte[] Bytes);

    [Fact]
    public void Base64WithTypeName()
    {
        const string json = """{"$type":"System.Byte[]","$value":"!"}""";

        var exception = Assert.ThrowsAny<JsonException>(() => JsonConvert.DeserializeObject(
            json,
            new JsonSerializerSettings
            {
                TypeNameHandling = TypeNameHandling.All
            }));
        Assert.Contains("Path '$value', line 1, position 37.", exception.Message);
        Assert.IsType<FormatException>(exception.InnerException);
    }

    // reading carries on with the next value when the error is handled
    [Fact]
    public void HandledErrors()
    {
        var errors = new List<string>();
        var settings = new JsonSerializerSettings
        {
            DeserializeError = (_, _, _, _, exception, markAsHandled) =>
            {
                errors.Add(exception.GetType().Name);
                markAsHandled();
            }
        };

        var result = JsonConvert.DeserializeObject<List<byte[]>>("""["AQ==","!",[2],[1,300,3],"Aw=="]""", settings);

        Assert.Equal(["JsonReaderException", "JsonReaderException"], errors);
        Assert.Equal([1, 2, 3], result.Select(_ => (int) _.Single()));
    }

    [Theory]
    [InlineData("1e2147483647")]
    [InlineData("1e2147483646")]
    [InlineData("1.5e2147483647")]
    [InlineData("-1e2147483647")]
    [InlineData("1e99999999999")]
    [InlineData("123456789012345678901234567890e2147483647")]
    [InlineData("79228162514264337593543950336")]
    [InlineData("-79228162514264337593543950336")]
    [InlineData("88800036379031568009576096006")]
    [InlineData("8880003637903156800957609600e1")]
    [InlineData("99999999999999999999999999999.5")]
    public void DecimalThatIsTooLarge(string value)
    {
        var exception = Assert.Throws<JsonReaderException>(() => JsonConvert.DeserializeObject<Target<decimal>>($$"""{"Value":{{value}}}"""));
        Assert.StartsWith($"Input string '{value}' is not a valid decimal. Path 'Value', line 1, position ", exception.Message);
    }

    [Theory]
    [InlineData("79228162514264337593543950335")]
    [InlineData("-79228162514264337593543950335")]
    [InlineData("7922816251426433759354395033e1")]
    public void LargeDecimal(string value) =>
        Assert.Equal(decimal.Parse(value, NumberStyles.Float, InvariantCulture), JsonConvert.DeserializeObject<Target<decimal>>($$"""{"Value":{{value}}}""").Value);

    [Theory]
    [InlineData("1e-2147483647")]
    [InlineData("1.55e-2147483647")]
    [InlineData("1.55e-2147483648")]
    [InlineData("1.55e-99999999999")]
    [InlineData("123456789012345678901234567890e-2147483647")]
    public void DecimalWithSmallExponent(string value) =>
        Assert.Equal(0m, JsonConvert.DeserializeObject<Target<decimal>>($$"""{"Value":{{value}}}""").Value);

    [Fact]
    public void TokenThatIsTooLarge()
    {
        var large = new JObject
        {
            ["Value"] = new JValue(BigInteger.Pow(10, 40))
        };

        var exception = Assert.Throws<JsonReaderException>(() => large.ToObject<Target<int>>());
        Assert.Equal("Could not convert to integer: 10000000000000000000000000000000000000000. Path 'Value'.", exception.Message);

        exception = Assert.Throws<JsonReaderException>(() => large.ToObject<Target<decimal>>());
        Assert.Equal("Could not convert to decimal: 10000000000000000000000000000000000000000. Path 'Value'.", exception.Message);
    }

    [Theory]
    [InlineData("'abc'")]
    [InlineData("'1'")]
    [InlineData("'1.-2'")]
    [InlineData("'1.99999999999'")]
    [InlineData("''")]
    public void VersionText(string value) =>
        AssertConverterMessage(Read<Version>(value), value, "System.Version");

    [Theory]
    [InlineData("'Nowhere/Land'")]
    [InlineData("''")]
    public void TimeZoneText(string value) =>
        AssertConverterMessage(Read<TimeZoneInfo>(value), value, "System.TimeZoneInfo");

    [Theory]
    [InlineData("'not-an-encoding'")]
    [InlineData("''")]
    public void EncodingText(string value) =>
        AssertConverterMessage(Read<Encoding>(value), value, "System.Text.Encoding");

    [Fact]
    public void DriveText() =>
        AssertConverterMessage(Read<DriveInfo>("''"), "''", "System.IO.DriveInfo");

    [Fact]
    public void PathText()
    {
        AssertConverterMessage(Read<FileInfo>("''"), "''", "System.IO.FileInfo");
        AssertConverterMessage(Read<DirectoryInfo>("''"), "''", "System.IO.DirectoryInfo");
        AssertConverterMessage(Read<FileInfo>(@"'a\u0000b'"), "'a\0b'", "System.IO.FileInfo");
    }

    [Theory]
    [InlineData("'/(/'")]
    [InlineData("{'Pattern':'('}")]
    [InlineData("{'Pattern':'a','Options':123456}")]
    public void RegexText(string value)
    {
        var exception = Read<Regex>(value, new RegexConverter());

        Assert.IsType<JsonSerializationException>(exception);
        Assert.IsAssignableFrom<ArgumentException>(exception.InnerException);
    }

    [Fact]
    public void RegexMessage()
    {
        var exception = Read<Regex>("'/(/i'", new RegexConverter());
        Assert.StartsWith("Error converting value \"(\" to type 'System.Text.RegularExpressions.Regex'. Path 'Value', line 2, position ", exception.Message);
    }

    [Theory]
    [InlineData("5")]
    [InlineData("true")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("null")]
    public void RegexPatternThatIsNotText(string value)
    {
        var exception = Read<Regex>($$"""{"Pattern":{{value}},"Options":0}""", new RegexConverter());
        Assert.IsType<JsonSerializationException>(exception);
    }

    [Fact]
    public void RegexWithComments()
    {
        var regex = JsonConvert.DeserializeObject<Regex>("""{/*a*/"Pattern":/*b*/"c"/*d*/,"Options":/*e*/1}""", new RegexConverter())!;
        Assert.Equal("c", regex.ToString());
        Assert.Equal(RegexOptions.IgnoreCase, regex.Options);
    }

    static void AssertConverterMessage(JsonException exception, string value, string type)
    {
        Assert.IsType<JsonSerializationException>(exception);
        Assert.StartsWith($"Error converting value \"{value.Trim('\'')}\" to type '{type}'. Path 'Value', line 2, position ", exception.Message);
        Assert.NotNull(exception.InnerException);
    }
}
