// Copyright (c) 2007 James Newton-King. All rights reserved.
// Use of this source code is governed by The MIT License,
// as found in the license.md file.

using System.ComponentModel;
using TestObjects;

public class ConstructorHandlingTests : TestFixtureBase
{
    [Fact]
    public void ImmutableStructWithMultipleConstructorsRoundTrips()
    {
        var json = JsonConvert.SerializeObject(new MultiConstructorImmutable(42));
        var result = JsonConvert.DeserializeObject<MultiConstructorImmutable>(json);
        Assert.Equal(42, result.Value);
    }

    public readonly struct MultiConstructorImmutable
    {
        // declared before the matching constructor: before the fix a non-matching first
        // constructor aborted the whole search
        // ReSharper disable once UnusedParameter.Local
        public MultiConstructorImmutable(string ignored) =>
            Value = -1;

        public MultiConstructorImmutable(int value) =>
            Value = value;

        public int Value { get; }
    }

    // constructor parameters were matched to members by serialized name only, so a naming
    // strategy or an explicit name left the members of an immutable struct at their defaults
    [Fact]
    public void ImmutableStructRoundTripsWithNamingStrategy()
    {
        NamingStrategy[] strategies =
        [
            new SnakeCaseNamingStrategy(),
            new KebabCaseNamingStrategy(),
            new CamelCaseNamingStrategy()
        ];
        foreach (var strategy in strategies)
        {
            var settings = SettingsFor(strategy);

            var json = JsonConvert.SerializeObject(new ImmutablePoint(1, 2), settings);
            var result = JsonConvert.DeserializeObject<ImmutablePoint>(json, settings);

            Assert.Equal(1, result.PosX);
            Assert.Equal(2, result.PosY);
        }
    }

    [Fact]
    public void RenamedMembersRoundTripThroughConstructor()
    {
        NamingStrategy[] strategies =
        [
            new DefaultNamingStrategy(),
            new SnakeCaseNamingStrategy()
        ];
        foreach (var strategy in strategies)
        {
            var settings = SettingsFor(strategy);

            var structResult = JsonConvert.DeserializeObject<RenamedImmutablePoint>(
                JsonConvert.SerializeObject(new RenamedImmutablePoint(1, 2), settings),
                settings);
            Assert.Equal(1, structResult.PosX);
            Assert.Equal(2, structResult.PosY);

            var classResult = JsonConvert.DeserializeObject<RenamedImmutableClass>(
                JsonConvert.SerializeObject(new RenamedImmutableClass(1, 2), settings),
                settings);
            Assert.Equal(1, classResult.PosX);
            Assert.Equal(2, classResult.PosY);
        }
    }

    // JSON that uses the parameter's own name for a renamed member has always been read
    [Fact]
    public void RenamedMemberIsStillReadByParameterName()
    {
        var result = JsonConvert.DeserializeObject<RenamedImmutableClass>("""{"posX":1,"posY":2}""");

        Assert.Equal(1, result.PosX);
        Assert.Equal(2, result.PosY);
    }

    // an explicitly named parameter is separate from a member that shares its underlying name
    [Fact]
    public void ExplicitlyNamedParameterIsNotMatchedByUnderlyingName()
    {
        var result = JsonConvert.DeserializeObject<ExplicitParameterName>("""{"source":5,"Value":1}""");

        Assert.Equal(5, result.FromParameter);
        Assert.Equal(1, result.Value);
    }

    [Fact]
    public void ConstructorParameterInheritsMemberSettingsWithNamingStrategy()
    {
        var settings = SettingsFor(new SnakeCaseNamingStrategy());

        var json = JsonConvert.SerializeObject(new HexRecord(255), settings);
        Assert.Equal("""{"foo_bar":"0xff"}""", json);

        Assert.Equal(255, JsonConvert.DeserializeObject<HexRecord>(json, settings).FooBar);
    }

    [Fact]
    public void RenamedMemberWithConverterRoundTripsThroughConstructor()
    {
        var settings = SettingsFor(new SnakeCaseNamingStrategy());

        var json = JsonConvert.SerializeObject(new RenamedHexRecord(255), settings);
        Assert.Equal("""{"hex":"0xff"}""", json);

        Assert.Equal(255, JsonConvert.DeserializeObject<RenamedHexRecord>(json, settings).FooBar);
    }

    // the renamed member is missing here, which must not clear the value read for the parameter
    [Fact]
    public void ParameterNameIsReadWhenTheRenamedMemberIsMissing()
    {
        var settings = SettingsFor(new SnakeCaseNamingStrategy());
        settings.DefaultValueHandling = DefaultValueHandling.Populate;

        var result = JsonConvert.DeserializeObject<RenamedImmutableClass>("""{"pos_x":1,"pos_y":2}""", settings);

        Assert.Equal(1, result.PosX);
        Assert.Equal(2, result.PosY);
    }

    static JsonSerializerSettings SettingsFor(NamingStrategy strategy) =>
        new()
        {
            ContractResolver = new DefaultContractResolver
            {
                NamingStrategy = strategy
            }
        };

    public readonly struct ImmutablePoint(int posX, int posY)
    {
        public int PosX { get; } = posX;

        public int PosY { get; } = posY;
    }

    public readonly struct RenamedImmutablePoint(int posX, int posY)
    {
        [JsonProperty("a")]
        public int PosX { get; } = posX;

        public int PosY { get; } = posY;
    }

    public class RenamedImmutableClass(int posX, int posY)
    {
        [JsonProperty("a")]
        public int PosX { get; } = posX;

        public int PosY { get; } = posY;
    }

    public class ExplicitParameterName([JsonProperty("source")] int value)
    {
        [JsonIgnore]
        public int FromParameter { get; } = value;

        public int Value { get; set; }
    }

    public record HexRecord(
        [property: JsonConverter(typeof(HexConverter))]
        int FooBar);

    public record RenamedHexRecord(
        [property: JsonProperty("hex"), JsonConverter(typeof(HexConverter))]
        int FooBar);

    public class HexConverter :
        JsonConverter
    {
        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer) =>
            writer.WriteValue($"0x{(int) value:x}");

        public override object ReadJson(JsonReader reader, Type type, object existingValue, JsonSerializer serializer) =>
            Convert.ToInt32((string) reader.Value, 16);

        public override bool CanConvert(Type type) =>
            type == typeof(int);
    }

    [Fact]
    public void UsePrivateConstructorIfThereAreMultipleConstructorsWithParametersAndNothingToFallbackTo()
    {
        var json = """{Name:"Name!"}""";

        var c = JsonConvert.DeserializeObject<PrivateConstructorTestClass>(json);

        Assert.Equal("Name!", c.Name);
    }

    [Fact]
    public void SuccessWithPrivateConstructorAndAllowNonPublic()
    {
        var json = """{Name:"Name!"}""";

        var c = JsonConvert.DeserializeObject<PrivateConstructorTestClass>(json,
            new JsonSerializerSettings
            {
                ConstructorHandling = ConstructorHandling.AllowNonPublicDefaultConstructor
            });
        Assert.NotNull(c);
        Assert.Equal("Name!", c.Name);
    }

    [Fact]
    public void FailWithPrivateConstructorPlusParameterizedAndDefault()
    {
        var json = """{Name:"Name!"}""";
        Assert.Throws<Exception>(() => JsonConvert.DeserializeObject<PrivateConstructorWithPublicParameterizedConstructorTestClass>(json));
    }

    [Fact]
    public void SuccessWithPrivateConstructorPlusParameterizedAndAllowNonPublic()
    {
        var json = """{Name:"Name!"}""";

        var c = JsonConvert.DeserializeObject<PrivateConstructorWithPublicParameterizedConstructorTestClass>(json,
            new JsonSerializerSettings
            {
                ConstructorHandling = ConstructorHandling.AllowNonPublicDefaultConstructor
            });
        Assert.NotNull(c);
        Assert.Equal("Name!", c.Name);
        Assert.Equal(1, c.Age);
    }

    [Fact]
    public void SuccessWithPublicParameterizedConstructor()
    {
        var json = """{Name:"Name!"}""";

        var c = JsonConvert.DeserializeObject<PublicParameterizedConstructorTestClass>(json);
        Assert.NotNull(c);
        Assert.Equal("Name!", c.Name);
    }

    [Fact]
    public void SuccessWithPublicParameterizedConstructorWhenParameterIsNotAProperty()
    {
        var json = """{nameParameter:"Name!"}""";

        var c = JsonConvert.DeserializeObject<PublicParameterizedConstructorWithNonPropertyParameterTestClass>(json);
        Assert.NotNull(c);
        Assert.Equal("Name!", c.Name);
    }

    [Fact]
    public void SuccessWithPublicParameterizedConstructorWhenParameterRequiresAConverter()
    {
        var json = """{nameParameter:"Name!"}""";

        var c = JsonConvert.DeserializeObject<PublicParameterizedConstructorRequiringConverterTestClass>(json, new NameContainerConverter());
        Assert.NotNull(c);
        Assert.Equal("Name!", c.Name.Value);
    }

    [Fact]
    public void SuccessWithPublicParameterizedConstructorWhenParameterRequiresAConverterWithParameterAttribute()
    {
        var json = """{nameParameter:"Name!"}""";

        var c = JsonConvert.DeserializeObject<PublicParameterizedConstructorRequiringConverterWithParameterAttributeTestClass>(json);
        Assert.NotNull(c);
        Assert.Equal("Name!", c.Name.Value);
    }

    [Fact]
    public void SuccessWithPublicParameterizedConstructorWhenParameterRequiresAConverterWithPropertyAttribute()
    {
        var json = """{name:"Name!"}""";

        var c = JsonConvert.DeserializeObject<PublicParameterizedConstructorRequiringConverterWithPropertyAttributeTestClass>(json);
        Assert.NotNull(c);
        Assert.Equal("Name!", c.Name.Value);
    }

    [Fact]
    public void SuccessWithPublicParameterizedConstructorWhenParameterNameConflictsWithPropertyName()
    {
        var json = """{name:"1"}""";

        var c = JsonConvert.DeserializeObject<PublicParameterizedConstructorWithPropertyNameConflict>(json);
        Assert.NotNull(c);
        Assert.Equal(1, c.Name);
    }

    [Fact]
    public void PublicParameterizedConstructorWithPropertyNameConflictWithAttribute()
    {
        var json = """{name:"1"}""";

        var c = JsonConvert.DeserializeObject<PublicParameterizedConstructorWithPropertyNameConflictWithAttribute>(json);
        Assert.NotNull(c);
        Assert.Equal(1, c.Name);
    }

    public class ConstructorParametersRespectDefaultValueAttributes(string parameter1, string parameter2, string parameter3)
    {
        [DefaultValue("parameter1_default")]
        public string Parameter1 { get; } = parameter1;

        [DefaultValue("parameter2_default")]
        public string Parameter2 { get; } = parameter2;

        [DefaultValue("parameter3_default")]
        public string Parameter3 { get; set; } = parameter3;

        [DefaultValue("parameter4_default")]
        public string Parameter4 { get; set; }
    }

    [Fact]
    public void ConstructorParametersRespectDefaultValueTest_Attributes()
    {
        var testObject = JsonConvert.DeserializeObject<ConstructorParametersRespectDefaultValueAttributes>("{'Parameter2':'value!'}", new JsonSerializerSettings
        {
            DefaultValueHandling = DefaultValueHandling.Populate
        });

        Assert.Equal("parameter1_default", testObject.Parameter1);
        Assert.Equal("value!", testObject.Parameter2);
        Assert.Equal("parameter3_default", testObject.Parameter3);
        Assert.Equal("parameter4_default", testObject.Parameter4);
    }

    [Fact]
    public void ConstructorParametersRespectDefaultValueTest()
    {
        var testObject = JsonConvert.DeserializeObject<ConstructorParametersRespectDefaultValue>("{}", new JsonSerializerSettings
        {
            ContractResolver = ConstructorParameterDefaultStringValueContractResolver.Instance
        });

        Assert.Equal("Default Value", testObject.Parameter1);
        Assert.Equal("Default Value", testObject.Parameter2);
    }

    public class ConstructorParametersRespectDefaultValue(string parameter1, string parameter2)
    {
        public const string DefaultValue = "Default Value";

        public string Parameter1 { get; } = parameter1;
        public string Parameter2 { get; } = parameter2;
    }

    public class ConstructorParameterDefaultStringValueContractResolver : DefaultContractResolver
    {
        public new static ConstructorParameterDefaultStringValueContractResolver Instance = new();

        protected override IList<JsonProperty> CreateProperties(Type type, MemberSerialization memberSerialization)
        {
            var properties = base.CreateProperties(type, memberSerialization);

            foreach (var property in properties.Where(_ => _.PropertyType == typeof(string)))
            {
                property.DefaultValue = ConstructorParametersRespectDefaultValue.DefaultValue;
                property.DefaultValueHandling = DefaultValueHandling.Populate;
            }

            return properties;
        }
    }

    // the first constructor whose parameters are all properties was used, which lost the others
    [Fact]
    public void ImmutableStructUsesTheConstructorWithTheMostParameters()
    {
        const string json = """{"Start":1,"End":5}""";

        var shortFirst = JsonConvert.DeserializeObject<ShortConstructorFirst>(json);
        Assert.Equal(1, shortFirst.Start);
        Assert.Equal(5, shortFirst.End);

        var longFirst = JsonConvert.DeserializeObject<LongConstructorFirst>(json);
        Assert.Equal(1, longFirst.Start);
        Assert.Equal(5, longFirst.End);

        var nullable = JsonConvert.DeserializeObject<List<ShortConstructorFirst?>>($"[{json},null]");
        Assert.Equal(5, nullable[0]!.Value.End);
        Assert.Null(nullable[1]);
    }

    public readonly struct ShortConstructorFirst
    {
        public ShortConstructorFirst(int start) :
            this(start, start)
        {
        }

        public ShortConstructorFirst(int start, int end)
        {
            Start = start;
            End = end;
        }

        // not every parameter is a property
        public ShortConstructorFirst(int start, int end, string other) :
            this(start, end) =>
            throw new(other);

        public int Start { get; }
        public int End { get; }
    }

    public readonly struct LongConstructorFirst
    {
        public LongConstructorFirst(int start, int end)
        {
            Start = start;
            End = end;
        }

        public LongConstructorFirst(int start) :
            this(start, start)
        {
        }

        public int Start { get; }
        public int End { get; }
    }

    // the parameterless constructor, which has the initializers, never ran
    [Fact]
    public void StructParameterlessConstructor()
    {
        var value = JsonConvert.DeserializeObject<StructWithInitializers>("""{"Set":1}""");
        Assert.Equal(1, value.Set);
        Assert.Equal(5, value.Initialized);
        Assert.Equal("constructor", value.Text);

        var items = JsonConvert.DeserializeObject<List<StructWithInitializers?>>("""[{},null,{"Initialized":6}]""");
        Assert.Equal(5, items[0]!.Value.Initialized);
        Assert.Null(items[1]);
        Assert.Equal(6, items[2]!.Value.Initialized);

        var dictionary = JsonConvert.DeserializeObject<Dictionary<string, StructWithInitializers>>("""{"a":{}}""");
        Assert.Equal(5, dictionary["a"].Initialized);

        var withoutConstructor = JsonConvert.DeserializeObject<StructWithoutConstructor>("{}");
        Assert.Equal(0, withoutConstructor.Value);
    }

    public struct StructWithInitializers
    {
        public StructWithInitializers() =>
            Text = "constructor";

        public int Set { get; set; }
        public int Initialized { get; set; } = 5;
        public string Text { get; set; }
    }

    public struct StructWithoutConstructor
    {
        public int Value { get; set; }
    }

    // the settings for the items of a property were not used for the parameter that sets it
    [Fact]
    public void RecordPropertyItemConverter()
    {
        var value = new RecordWithItemConverter(
            [
                1,
                255
            ],
            new()
            {
                {
                    "a", 16
                }
            });

        var json = JsonConvert.SerializeObject(value);
        Assert.Equal("""{"Items":["0x1","0xFF"],"Map":{"a":"0x10"}}""", json);

        var result = JsonConvert.DeserializeObject<RecordWithItemConverter>(json);
        Assert.Equal([1, 255], result.Items);
        Assert.Equal(16, result.Map["a"]);
    }

    public record RecordWithItemConverter(
        [property: JsonProperty(ItemConverterType = typeof(HexItemConverter))]
        List<int> Items,
        [property: JsonProperty(ItemConverterType = typeof(HexItemConverter))]
        Dictionary<string, int> Map);

    public class HexItemConverter : JsonConverter<int>
    {
        public override void WriteJson(JsonWriter writer, int value, JsonSerializer serializer) =>
            writer.WriteValue($"0x{value:X}");

        public override int ReadJson(JsonReader reader, Type type, int existingValue, bool hasExisting, JsonSerializer serializer) =>
            Convert.ToInt32(reader.StringValue, 16);
    }

    [Fact]
    public void ConstructorParameterInheritsItemSettings()
    {
        var contract = (JsonObjectContract) new DefaultContractResolver().ResolveContract(typeof(RecordWithItemSettings));

        var inherited = contract.CreatorParameters["Inherited"];
        Assert.IsType<HexItemConverter>(inherited.ItemConverter);
        Assert.True(inherited.ItemIsReference);
        Assert.Equal(ReferenceLoopHandling.Serialize, inherited.ItemReferenceLoopHandling);
        Assert.Equal(TypeNameHandling.All, inherited.ItemTypeNameHandling);

        // those of the parameter itself come first
        var specified = contract.CreatorParameters["Specified"];
        Assert.False(specified.ItemIsReference);
        Assert.Equal(ReferenceLoopHandling.Ignore, specified.ItemReferenceLoopHandling);
        Assert.Equal(TypeNameHandling.None, specified.ItemTypeNameHandling);
    }

    public record RecordWithItemSettings(
        [property: JsonProperty(ItemConverterType = typeof(HexItemConverter), ItemIsReference = true, ItemReferenceLoopHandling = ReferenceLoopHandling.Serialize, ItemTypeNameHandling = TypeNameHandling.All)]
        List<int> Inherited,
        [property: JsonProperty(ItemIsReference = true, ItemReferenceLoopHandling = ReferenceLoopHandling.Serialize, ItemTypeNameHandling = TypeNameHandling.All)]
        [param: JsonProperty(ItemIsReference = false, ItemReferenceLoopHandling = ReferenceLoopHandling.Ignore, ItemTypeNameHandling = TypeNameHandling.None)]
        List<int> Specified);
}
