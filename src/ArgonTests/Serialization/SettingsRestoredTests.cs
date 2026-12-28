// Copyright (c) 2007 James Newton-King. All rights reserved.
// Use of this source code is governed by The MIT License,
// as found in the license.md file.

using Formatting = Argon.Formatting;

// the serializer puts its settings on the reader or writer it is given, and has to put back what
// was there before
public class SettingsRestoredTests : TestFixtureBase
{
    public class Target
    {
        public double Value { get; set; } = 1.23456;
    }

    public class ThrowOnGet
    {
        public int First => 1;
        public int Second => throw new("boom");
    }

    [Theory]
    [InlineData(64, 64)]
    [InlineData(32, 64)]
    [InlineData(null, 64)]
    [InlineData(64, null)]
    [InlineData(null, null)]
    public void MaxDepth(int? readerDepth, int? serializerDepth)
    {
        using var reader = new JsonTextReader(new StringReader("""{"Value":1}{"Value":[[1]]}"""))
        {
            MaxDepth = readerDepth,
            SupportMultipleContent = true
        };
        var serializer = new JsonSerializer
        {
            MaxDepth = serializerDepth
        };

        Assert.Equal(1, serializer.Deserialize<Target>(reader).Value);

        Assert.Equal(readerDepth, reader.MaxDepth);
    }

    // with the limit removed, everything after the first document was read without one
    [Fact]
    public void MaxDepthLimitsTheNextDocument()
    {
        using var reader = new JsonTextReader(new StringReader("[1][[[1]]]"))
        {
            MaxDepth = 2,
            SupportMultipleContent = true
        };
        var serializer = new JsonSerializer
        {
            MaxDepth = 2
        };

        Assert.Single(serializer.Deserialize<List<int>>(reader));

        var exception = Assert.Throws<JsonReaderException>(() =>
        {
            while (reader.Read())
            {
            }
        });
        Assert.StartsWith("The reader's MaxDepth of 2 has been exceeded.", exception.Message);
    }

    [Theory]
    [InlineData("""{"Value":1}""")]
    [InlineData("""{"Value":"bad"}""")]
    [InlineData("""{"Value":""")]
    public void Reader(string json)
    {
        using var reader = new JsonTextReader(new StringReader(json))
        {
            MaxDepth = 10,
            FloatParseHandling = FloatParseHandling.Double
        };
        var serializer = new JsonSerializer
        {
            MaxDepth = 20,
            FloatParseHandling = FloatParseHandling.Decimal
        };

        try
        {
            serializer.Deserialize<Target>(reader);
        }
        catch (JsonException)
        {
        }

        Assert.Equal(10, reader.MaxDepth);
        Assert.Equal(FloatParseHandling.Double, reader.FloatParseHandling);
        Assert.Null(reader.PropertyNameTable);
    }

    [Fact]
    public void ReaderKeepsItsOwnPropertyNameTable()
    {
        var resolver = new DefaultContractResolver();
        var table = resolver.GetNameTable();
        using var reader = new JsonTextReader(new StringReader("""{"Value":1}"""))
        {
            PropertyNameTable = table
        };
        var serializer = new JsonSerializer
        {
            ContractResolver = resolver
        };

        serializer.Deserialize<Target>(reader);

        Assert.Same(table, reader.PropertyNameTable);
    }

    [Theory]
    [InlineData(null, (byte) 2, "1.23", "1.23456")]
    [InlineData((byte) 4, (byte) 2, "1.23", "1.2346")]
    [InlineData((byte) 2, (byte) 2, "1.23", "1.23")]
    [InlineData((byte) 2, null, "1.23", "1.23")]
    public void FloatPrecision(byte? writerPrecision, byte? serializerPrecision, string serialized, string written)
    {
        var stringWriter = new StringWriter();
        using (var writer = new JsonTextWriter(stringWriter)
               {
                   FloatPrecision = writerPrecision
               })
        {
            var serializer = new JsonSerializer
            {
                FloatPrecision = serializerPrecision
            };

            writer.WriteStartArray();
            serializer.Serialize(writer, new Target());
            Assert.Equal(writerPrecision, writer.FloatPrecision);
            writer.WriteValue(1.23456);
            writer.WriteEndArray();
        }

        Assert.Equal($$"""[{"Value":{{serialized}}},{{written}}]""", stringWriter.ToString());
    }

    [Theory]
    [InlineData(typeof(Target))]
    [InlineData(typeof(ThrowOnGet))]
    public void Writer(Type type)
    {
        using var writer = new JsonTextWriter(new StringWriter())
        {
            Formatting = Formatting.None,
            FloatFormatHandling = FloatFormatHandling.String,
            FloatPrecision = null,
            EscapeHandling = EscapeHandling.Default,
            OmitTrailingIndentSpace = false
        };
        var serializer = new JsonSerializer
        {
            Formatting = Formatting.Indented,
            FloatFormatHandling = FloatFormatHandling.Symbol,
            FloatPrecision = 2,
            EscapeHandling = EscapeHandling.EscapeHtml,
            OmitTrailingIndentSpace = true
        };

        try
        {
            serializer.Serialize(writer, Activator.CreateInstance(type));
            Assert.Equal(typeof(Target), type);
        }
        catch (JsonSerializationException)
        {
            Assert.Equal(typeof(ThrowOnGet), type);
        }

        Assert.Equal(Formatting.None, writer.Formatting);
        Assert.Equal(FloatFormatHandling.String, writer.FloatFormatHandling);
        Assert.Null(writer.FloatPrecision);
        Assert.Equal(EscapeHandling.Default, writer.EscapeHandling);
        Assert.False(writer.OmitTrailingIndentSpace);
    }
}
