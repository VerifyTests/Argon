// the overloads that take a TextReader create the JsonTextReader, so no one else can close it

public class DeserializeTextReaderTests : TestFixtureBase
{
    class TrackingReader(string text) : StringReader(text)
    {
        public bool Closed { get; private set; }
        public char[] LastBuffer { get; private set; }

        public override int Read(char[] buffer, int index, int count)
        {
            LastBuffer = buffer;
            return base.Read(buffer, index, count);
        }

        protected override void Dispose(bool disposing)
        {
            Closed = true;
            base.Dispose(disposing);
        }
    }

    class Target
    {
        public string Value { get; set; }
        public Target Inner { get; set; }
    }

    [Fact]
    public void TextReaderIsLeftOpen()
    {
        var serializer = new JsonSerializer();

        var reader = new TrackingReader("""{"Value":"a\nb"}""");
        Assert.Equal("a\nb", ((Target) serializer.Deserialize(reader, typeof(Target))).Value);
        Assert.False(reader.Closed);
        Assert.Equal(-1, reader.Read());

        reader = new("""{"Value":"a"}""");
        Assert.Equal("a", ((Target) serializer.TryDeserialize(reader, typeof(Target))).Value);
        Assert.False(reader.Closed);

        reader = new("null");
        Assert.Null(serializer.TryDeserialize(reader, typeof(Target)));
        Assert.False(reader.Closed);
    }

    [Fact]
    public void TextReaderIsLeftOpenAfterAnError()
    {
        var serializer = new JsonSerializer();

        var reader = new TrackingReader("""{"Value":tru}""");
        var exception = Assert.Throws<JsonReaderException>(() => serializer.TryDeserialize(reader, typeof(Target)));
        Assert.Equal("Value", exception.Path);
        Assert.Equal(1, exception.LineNumber);
        Assert.False(reader.Closed);

        reader = new("null");
        Assert.Throws<Exception>(() => serializer.Deserialize(reader, typeof(Target)));
        Assert.False(reader.Closed);
    }

    class NestedJsonConverter : JsonConverter<Target>
    {
        public override void WriteJson(JsonWriter writer, Target value, JsonSerializer serializer) =>
            throw new NotImplementedException();

        public override Target ReadJson(JsonReader reader, Type type, Target existingValue, bool hasExisting, JsonSerializer serializer)
        {
            var nested = new StringReader((string) reader.Value);
            return new()
            {
                Value = (string) serializer.Deserialize(nested, typeof(string))
            };
        }
    }

    // the outer reader is still in use when the inner one is done
    [Fact]
    public void NestedInAConverter()
    {
        var serializer = new JsonSerializer();
        serializer.Converters.Add(new NestedJsonConverter());

        var reader = new StringReader("""["\"a\\nb\"","\"c\"","\"\\u0064\""]""");
        var result = (List<Target>) serializer.Deserialize(reader, typeof(List<Target>));

        Assert.Equal(["a\nb", "c", "d"], result.Select(_ => _.Value));
    }

#if NET
    // the pool hands a thread the last array of a size that the same thread returned
    [Fact]
    public void BufferIsReturnedToThePool()
    {
        var serializer = new JsonSerializer();
        // larger than the buffers of other tests start out as, so nothing else is in the way
        var json = $$"""{"Value":"{{new string('a', 100_000)}}"}""";

        var reader = new TrackingReader(json);
        serializer.Deserialize(reader, typeof(Target));
        AssertReturned(reader);

        reader = new(json);
        serializer.TryDeserialize(reader, typeof(Target));
        AssertReturned(reader);

        reader = new(json.Substring(0, json.Length - 1));
        Assert.Throws<JsonSerializationException>(() => serializer.Deserialize(reader, typeof(Target)));
        AssertReturned(reader);

        static void AssertReturned(TrackingReader reader)
        {
            var length = reader.LastBuffer.Length;
            Assert.True(length > 100_000);
            var rented = ArrayPool<char>.Shared.Rent(length);
            ArrayPool<char>.Shared.Return(rented);
            Assert.Same(reader.LastBuffer, rented);
        }
    }
#endif
}
