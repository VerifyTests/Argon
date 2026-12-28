// Copyright 2012 The Noda Time Authors. All rights reserved.
// Use of this source code is governed by the Apache License 2.0,
// as found in the LICENSE.txt file.

using Argon.NodaTime;
using NodaTime;
using NodaTime.Utility;
using static TestHelper;
using Formatting = Argon.Formatting;

public class NodaIntervalConverterTest
{
    readonly JsonSerializerSettings settings = new()
    {
        ContractResolver = new DefaultContractResolver(),
        Converters = {NodaConverters.IntervalConverter, NodaConverters.InstantConverter},
    };

    readonly JsonSerializerSettings settingsCamelCase = new()
    {
        ContractResolver = new CamelCasePropertyNamesContractResolver(),
        Converters = {NodaConverters.IntervalConverter, NodaConverters.InstantConverter},
    };

    [Fact]
    public void RoundTrip()
    {
        var startInstant = Instant.FromUtc(2012, 1, 2, 3, 4, 5) + Duration.FromMilliseconds(670);
        var endInstant = Instant.FromUtc(2013, 6, 7, 8, 9, 10) + Duration.FromNanoseconds(123456789);
        var interval = new Interval(startInstant, endInstant);
        AssertConversions(interval, "{\"Start\":\"2012-01-02T03:04:05.67Z\",\"End\":\"2013-06-07T08:09:10.123456789Z\"}", settings);
    }

    [Fact]
    public void RoundTrip_Infinite()
    {
        var instant = Instant.FromUtc(2013, 6, 7, 8, 9, 10) + Duration.FromNanoseconds(123456789);
        AssertConversions(new Interval(null, instant), "{\"End\":\"2013-06-07T08:09:10.123456789Z\"}", settings);
        AssertConversions(new Interval(instant, null), "{\"Start\":\"2013-06-07T08:09:10.123456789Z\"}", settings);
        AssertConversions(new Interval(null, null), "{}", settings);
    }

    [Fact]
    public void Serialize_InObject()
    {
        var startInstant = Instant.FromUtc(2012, 1, 2, 3, 4, 5);
        var endInstant = Instant.FromUtc(2013, 6, 7, 8, 9, 10);
        var interval = new Interval(startInstant, endInstant);

        var testObject = new TestObject {Interval = interval};

        var json = JsonConvert.SerializeObject(testObject, Formatting.None, settings);

        var expectedJson = "{\"Interval\":{\"Start\":\"2012-01-02T03:04:05Z\",\"End\":\"2013-06-07T08:09:10Z\"}}";
        Assert.Equal(expectedJson, json);
    }

    [Fact]
    public void Serialize_InObject_CamelCase()
    {
        var startInstant = Instant.FromUtc(2012, 1, 2, 3, 4, 5);
        var endInstant = Instant.FromUtc(2013, 6, 7, 8, 9, 10);
        var interval = new Interval(startInstant, endInstant);

        var testObject = new TestObject {Interval = interval};

        var json = JsonConvert.SerializeObject(testObject, Formatting.None, settingsCamelCase);

        var expectedJson = "{\"interval\":{\"start\":\"2012-01-02T03:04:05Z\",\"end\":\"2013-06-07T08:09:10Z\"}}";
        Assert.Equal(expectedJson, json);
    }

    [Fact]
    public void Deserialize_InObject()
    {
        var json = "{\"Interval\":{\"Start\":\"2012-01-02T03:04:05Z\",\"End\":\"2013-06-07T08:09:10Z\"}}";

        var testObject = JsonConvert.DeserializeObject<TestObject>(json, settings);

        var interval = testObject.Interval;

        var startInstant = Instant.FromUtc(2012, 1, 2, 3, 4, 5);
        var endInstant = Instant.FromUtc(2013, 6, 7, 8, 9, 10);
        var expectedInterval = new Interval(startInstant, endInstant);
        Assert.Equal(expectedInterval, interval);
    }

    [Fact]
    public void Deserialize_InObject_CamelCase()
    {
        var json = "{\"interval\":{\"start\":\"2012-01-02T03:04:05Z\",\"end\":\"2013-06-07T08:09:10Z\"}}";

        var testObject = JsonConvert.DeserializeObject<TestObject>(json, settingsCamelCase);

        var interval = testObject.Interval;

        var startInstant = Instant.FromUtc(2012, 1, 2, 3, 4, 5);
        var endInstant = Instant.FromUtc(2013, 6, 7, 8, 9, 10);
        var expectedInterval = new Interval(startInstant, endInstant);
        Assert.Equal(expectedInterval, interval);
    }

    [Fact]
    public void Deserialize_CaseInsensitive()
    {
        var json = "{\"Interval\":{\"Start\":\"2012-01-02T03:04:05Z\",\"End\":\"2013-06-07T08:09:10Z\"}}";

        var testObjectPascalCase = JsonConvert.DeserializeObject<TestObject>(json, settings);
        var testObjectCamelCase = JsonConvert.DeserializeObject<TestObject>(json, settingsCamelCase);

        var intervalPascalCase = testObjectPascalCase.Interval;
        var intervalCamelCase = testObjectCamelCase.Interval;

        var startInstant = Instant.FromUtc(2012, 1, 2, 3, 4, 5);
        var endInstant = Instant.FromUtc(2013, 6, 7, 8, 9, 10);
        var expectedInterval = new Interval(startInstant, endInstant);
        Assert.Equal(expectedInterval, intervalPascalCase);
        Assert.Equal(expectedInterval, intervalCamelCase);
    }

    [Fact]
    public void Deserialize_CaseInsensitive_CamelCase()
    {
        var json = "{\"interval\":{\"start\":\"2012-01-02T03:04:05Z\",\"end\":\"2013-06-07T08:09:10Z\"}}";

        var testObjectPascalCase = JsonConvert.DeserializeObject<TestObject>(json, settings);
        var testObjectCamelCase = JsonConvert.DeserializeObject<TestObject>(json, settingsCamelCase);

        var intervalPascalCase = testObjectPascalCase.Interval;
        var intervalCamelCase = testObjectCamelCase.Interval;

        var startInstant = Instant.FromUtc(2012, 1, 2, 3, 4, 5);
        var endInstant = Instant.FromUtc(2013, 6, 7, 8, 9, 10);
        var expectedInterval = new Interval(startInstant, endInstant);
        Assert.Equal(expectedInterval, intervalPascalCase);
        Assert.Equal(expectedInterval, intervalCamelCase);
    }

    public class TestObject
    {
        public Interval Interval { get; set; }
    }

    [Theory]
    [InlineData("5")]
    [InlineData("true")]
    [InlineData("[]")]
    [InlineData("\"2012-01-02T03:04:05Z/2013-06-07T08:09:10Z\"")]
    public void Deserialize_NotAnObject(string json)
    {
        var exception = Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<Interval>(json, settings));
        Assert.IsType<InvalidNodaDataException>(exception.InnerException);
        Assert.StartsWith("Unexpected token parsing Interval. Expected StartObject, got ", exception.InnerException.Message);
    }

    [Fact]
    public void Deserialize_Truncated()
    {
        const string json = "{\"Start\":\"2012-01-02T03:04:05Z\",\"End\":\"2013-06-07T08:09:10Z\"}";

        for (var length = 1; length < json.Length; length++)
        {
            var truncated = json[..length];
            Assert.ThrowsAny<JsonException>(() => JsonConvert.DeserializeObject<Interval>(truncated, settings));
        }
    }

    [Theory]
    [InlineData("{\"Start\":\"2012-01-02T03:04:05Z\",\"Meta\":{\"End\":\"2014-01-01T00:00:00Z\"},\"End\":\"2013-06-07T08:09:10Z\"}")]
    [InlineData("{\"Meta\":[{\"Start\":1},[2]],\"Start\":\"2012-01-02T03:04:05Z\",\"End\":\"2013-06-07T08:09:10Z\",\"Other\":{}}")]
    [InlineData("{/*c*/\"Start\":\"2012-01-02T03:04:05Z\",/*c*/\"End\":\"2013-06-07T08:09:10Z\"/*c*/}")]
    [InlineData("{\"Start\":/*c*/\"2012-01-02T03:04:05Z\",\"End\":/*c*/\"2013-06-07T08:09:10Z\"}")]
    public void Deserialize_SkipsOtherContent(string json)
    {
        var expected = new Interval(Instant.FromUtc(2012, 1, 2, 3, 4, 5), Instant.FromUtc(2013, 6, 7, 8, 9, 10));

        Assert.Equal(expected, JsonConvert.DeserializeObject<Interval>(json, settings));

        // the reader has to end up after the interval for the next item to be read
        var list = JsonConvert.DeserializeObject<List<Interval>>($"[{json},{json}]", settings);
        Assert.Equal([expected, expected], list);
    }
}