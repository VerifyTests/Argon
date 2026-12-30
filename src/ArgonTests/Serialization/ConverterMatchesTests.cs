// Copyright (c) 2007 James Newton-King. All rights reserved.
// Use of this source code is governed by The MIT License,
// as found in the license.md file.

public class ConverterMatchesTests : TestFixtureBase
{
    // more types than fit in the array of matches
    [Fact]
    public void ConverterIsAskedOncePerType()
    {
        var converter = new CountingConverter();
        var settings = new JsonSerializerSettings
        {
            Converters =
            {
                converter
            }
        };
        object[] items =
        [
            (byte) 1,
            (sbyte) 2,
            (short) 3,
            (ushort) 4,
            5,
            6u,
            7L,
            8ul,
            9d,
            10m,
            true,
            'c',
            "s",
            Guid.Empty
        ];
        object[] values = [.. items, .. items, .. items];

        var json = JsonConvert.SerializeObject(values, settings);

        const string expected = "1,2,3,4,\"converted\",6,7,8,9.0,10.0,\"converted\",\"c\",\"s\",\"00000000-0000-0000-0000-000000000000\"";
        Assert.Equal($"[{expected},{expected},{expected}]", json);
        Assert.Equal(items.Length + 1, converter.Types.Count);
        Assert.Distinct(converter.Types);

        // the tokens of a JArray too
        converter.Types.Clear();
        JsonConvert.SerializeObject(new JArray(1, "a", 2, "b", true), settings);
        Assert.Distinct(converter.Types);
    }

    class CountingConverter :
        JsonConverter
    {
        public List<Type> Types { get; } = [];

        public override bool CanConvert(Type type)
        {
            Types.Add(type);
            // one that is in the array, and one that is only in the dictionary
            return type == typeof(int) || type == typeof(bool);
        }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer) =>
            writer.WriteValue("converted");

        public override object ReadJson(JsonReader reader, Type type, object existingValue, JsonSerializer serializer) =>
            throw new NotImplementedException();
    }
}
