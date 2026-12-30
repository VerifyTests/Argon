// Copyright (c) 2007 James Newton-King. All rights reserved.
// Use of this source code is governed by The MIT License,
// as found in the license.md file.

// nullable annotations are enabled so that the union case parameters carry real nullability
// metadata, which is what decides whether a case can hold a null payload
#nullable enable

public class UnionTests : TestFixtureBase
{
    [Fact]
    public void SerializeNumberCase() =>
        Assert.Equal("42", JsonConvert.SerializeObject(new IntOrString(42)));

    [Fact]
    public void SerializeStringCase() =>
        Assert.Equal(
            """
            "hi"
            """,
            JsonConvert.SerializeObject(new IntOrString("hi")));

    [Fact]
    public void SerializeObjectCase() =>
        Assert.Equal(
            """{"Name":"Tibbles","Indoor":true}""",
            JsonConvert.SerializeObject(new UnionPet(new Cat("Tibbles", true))));

    [Fact]
    public void SerializeArrayCase() =>
        Assert.Equal("""["a","b"]""", JsonConvert.SerializeObject(new IntOrList(["a", "b"])));

    [Fact]
    public void DeserializeNumberCase() =>
        Assert.Equal(42, JsonConvert.DeserializeObject<IntOrString>("42").Value);

    [Fact]
    public void DeserializeStringCase() =>
        Assert.Equal(
            "hi",
            JsonConvert.DeserializeObject<IntOrString>(
                """
                "hi"
                """).Value);

    [Fact]
    public void DeserializeObjectCase() =>
        Assert.Equal(
            new Cat("Tibbles", true),
            JsonConvert.DeserializeObject<UnionPet>("""{"Name":"Tibbles","Indoor":true}""").Value);

    [Fact]
    public void DeserializeArrayCase() =>
        Assert.Equal(
            new List<string> {"a", "b"},
            JsonConvert.DeserializeObject<IntOrList>("""["a","b"]""").Value);

    // Cat and Dog both serialize as JSON objects, so the case is chosen by comparing the payload's
    // property names against each candidate
    [Fact]
    public void DeserializeAmbiguousObjectCases()
    {
        var cat = JsonConvert.DeserializeObject<UnionPet>("""{"Name":"Tibbles","Indoor":true}""");
        var dog = JsonConvert.DeserializeObject<UnionPet>("""{"Name":"Rex","GoodBoy":true}""");

        Assert.Equal(new Cat("Tibbles", true), cat.Value);
        Assert.Equal(new Dog("Rex", true), dog.Value);
    }

    [Fact]
    public void DeserializeObjectCaseMatchingNeither()
    {
        var exception = Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<UnionPet>("""{"Unknown":1}"""));

        Assert.Contains("No case of union type", exception.Message);
        Assert.Contains("Cat", exception.Message);
        Assert.Contains("Dog", exception.Message);
    }

    [Fact]
    public void RoundTripThroughProperty()
    {
        var json = JsonConvert.SerializeObject(new HasUnion {Value = new(7)});

        Assert.Equal("""{"Value":7}""", json);
        Assert.Equal(7, JsonConvert.DeserializeObject<HasUnion>(json).Value.Value);
    }

    [Fact]
    public void CamelCaseAppliesToObjectCase()
    {
        var settings = new JsonSerializerSettings
        {
            ContractResolver = new CamelCasePropertyNamesContractResolver()
        };

        var json = JsonConvert.SerializeObject(new UnionPet(new Cat("Tibbles", true)), settings);

        Assert.Equal("""{"name":"Tibbles","indoor":true}""", json);
        Assert.Equal(new Cat("Tibbles", true), JsonConvert.DeserializeObject<UnionPet>(json, settings).Value);
    }

    // no case of IntOrString accepts null, so null reads back as the zero initialized union rather
    // than constructing a case, mirroring the write side
    [Fact]
    public void DeserializeNullWithNoNullCase() =>
        Assert.Equal(default, JsonConvert.DeserializeObject<IntOrString>("null"));

    // the string case is declared nullable, so it is the one that takes a null payload
    [Fact]
    public void DeserializeNullWithNullCase() =>
        Assert.Null(JsonConvert.DeserializeObject<IntOrNullableString>("null").Value);

    [Fact]
    public void SerializeDefaultUnion() =>
        Assert.Equal("null", JsonConvert.SerializeObject(default(IntOrString)));

    // TryDeserializeObject is used because DeserializeObject<T> throws on a null result for any
    // nullable type, union or not
    [Fact]
    public void RoundTripNullableUnion()
    {
        Assert.Equal("null", JsonConvert.SerializeObject(null));
        Assert.Null(JsonConvert.TryDeserializeObject<IntOrString?>("null"));
        Assert.Null(JsonConvert.TryDeserializeObject<int?>("null"));
    }

    // the built in converter is the last fallback, so a converter supplied by the caller wins
    [Fact]
    public void UserConverterWins()
    {
        var settings = new JsonSerializerSettings
        {
            Converters =
            {
                new FixedUnionConverter()
            }
        };

        Assert.Equal(
            """
            "fixed"
            """,
            JsonConvert.SerializeObject(new IntOrString(42), settings));
    }

    // the marker is matched by full name because the attribute definition can come from a polyfill
    // compiled into the declaring assembly rather than from the target framework
    [Fact]
    public void UnionAttributeIsMatchableByFullName()
    {
        var names = typeof(IntOrString).GetCustomAttributesData()
            .Select(_ => _.AttributeType.FullName)
            .ToList();

        Assert.Contains("System.Runtime.CompilerServices.UnionAttribute", names);
    }

    // metadata properties describe the payload, so they are not compared against the cases
    [Fact]
    public void PreserveReferencesWithAmbiguousObjectCases()
    {
        var settings = new JsonSerializerSettings
        {
            PreserveReferencesHandling = PreserveReferencesHandling.Objects
        };

        var json = JsonConvert.SerializeObject(new UnionPet(new Dog("Rex", true)), settings);

        Assert.Equal("""{"$id":"1","Name":"Rex","GoodBoy":true}""", json);
        Assert.Equal(new Dog("Rex", true), JsonConvert.DeserializeObject<UnionPet>(json, settings).Value);
    }

    [Fact]
    public void SharedReferenceBetweenUnions()
    {
        var settings = new JsonSerializerSettings
        {
            PreserveReferencesHandling = PreserveReferencesHandling.Objects
        };
        var cat = new Cat("Tibbles", true);

        var json = JsonConvert.SerializeObject(new List<UnionPet> {new(cat), new(cat)}, settings);

        Assert.Contains("\"$ref\"", json);

        var result = JsonConvert.DeserializeObject<List<UnionPet>>(json, settings);

        Assert.Same(result[0].Value, result[1].Value);
    }

    [Theory]
    [InlineData(TypeNameHandling.Objects)]
    [InlineData(TypeNameHandling.All)]
    [InlineData(TypeNameHandling.Auto)]
    public void TypeNameSelectsObjectCase(TypeNameHandling handling)
    {
        var settings = new JsonSerializerSettings
        {
            TypeNameHandling = handling
        };

        var json = JsonConvert.SerializeObject(new UnionTwins(new TwinB("x")), settings);

        Assert.Contains("\"$type\"", json);
        Assert.Equal(new TwinB("x"), JsonConvert.DeserializeObject<UnionTwins>(json, settings).Value);
    }

    // TwinA and TwinB have the same properties, so without a type name the payload is ambiguous
    [Fact]
    public void IdenticalObjectCasesWithoutTypeName()
    {
        var exception = Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<UnionTwins>("""{"Name":"x"}"""));

        Assert.Contains("equally well", exception.Message);
    }

    [Fact]
    public void TypeNameOutsideTheCasesIsNotUsed()
    {
        var settings = new JsonSerializerSettings
        {
            TypeNameHandling = TypeNameHandling.Objects
        };
        var json = $$"""{"$type":"{{typeof(Version).AssemblyQualifiedName}}","Name":"x"}""";

        Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<UnionTwins>(json, settings));
    }

    [Theory]
    [InlineData(TypeNameHandling.Arrays)]
    [InlineData(TypeNameHandling.All)]
    [InlineData(TypeNameHandling.Auto)]
    public void TypeNameWrappedArrayCase(TypeNameHandling handling)
    {
        var settings = new JsonSerializerSettings
        {
            TypeNameHandling = handling
        };

        var json = JsonConvert.SerializeObject(new IntOrList(["a", "b"]), settings);

        Assert.Contains("\"$values\"", json);
        Assert.Equal(new List<string> {"a", "b"}, JsonConvert.DeserializeObject<IntOrList>(json, settings).Value);
    }

    [Fact]
    public void ReferenceWrappedArrayCase()
    {
        var settings = new JsonSerializerSettings
        {
            PreserveReferencesHandling = PreserveReferencesHandling.All
        };

        var json = JsonConvert.SerializeObject(new IntOrList(["a", "b"]), settings);

        Assert.Equal("""{"$id":"1","$values":["a","b"]}""", json);
        Assert.Equal(new List<string> {"a", "b"}, JsonConvert.DeserializeObject<IntOrList>(json, settings).Value);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(1.5)]
    public void FloatingPointCase(double value)
    {
        var json = JsonConvert.SerializeObject(new DoubleOrBool(value));

        Assert.Equal(JsonConvert.SerializeObject(value), json);
        Assert.Equal(value, JsonConvert.DeserializeObject<DoubleOrBool>(json).Value);
    }

    // only NaN and the infinities are read from a string. any other string is not a number
    [Fact]
    public void OtherStringsDoNotSelectFloatingPointCase()
    {
        Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<DoubleOrBool>("\"1.5\""));
        Assert.Equal("1.5", JsonConvert.DeserializeObject<DoubleOrString>("\"1.5\"").Value);
        Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<DoubleOrString>("\"NaN\""));
    }

    [Fact]
    public void EnumCaseWithStringEnumConverter()
    {
        var settings = new JsonSerializerSettings
        {
            Converters =
            {
                new StringEnumConverter()
            }
        };

        var json = JsonConvert.SerializeObject(new EnumOrBool(DayOfWeek.Monday), settings);

        Assert.Equal(
            """
            "Monday"
            """,
            json);
        Assert.Equal(DayOfWeek.Monday, JsonConvert.DeserializeObject<EnumOrBool>(json, settings).Value);
        Assert.Equal(DayOfWeek.Tuesday, JsonConvert.DeserializeObject<EnumOrBool>("2", settings).Value);
        Assert.Equal(true, JsonConvert.DeserializeObject<EnumOrBool>("true", settings).Value);
    }

    // a converter decides its own JSON, so the case is matched whatever shape the payload has
    [Fact]
    public void CaseWithConverter()
    {
        var json = JsonConvert.SerializeObject(new MoneyOrInt(new Money(12, "USD")));

        Assert.Equal(
            """
            "12 USD"
            """,
            json);
        Assert.Equal(new Money(12, "USD"), JsonConvert.DeserializeObject<MoneyOrInt>(json).Value);
        Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<MoneyOrInt>("5"));
    }

    [Fact]
    public void LinqCases()
    {
        var o = JsonConvert.DeserializeObject<JObjectOrInt>("""{"a":1}""");

        Assert.Equal(1, (int) ((JObject) o.Value!)["a"]!);
        Assert.Equal(5, JsonConvert.DeserializeObject<JObjectOrInt>("5").Value);
        Assert.Equal("""{"a":1}""", JsonConvert.SerializeObject(o));
    }

    [Fact]
    public void ObjectCase()
    {
        Assert.Equal("text", JsonConvert.DeserializeObject<ObjectOrNothing>("\"text\"").Value);
        Assert.Equal(5L, JsonConvert.DeserializeObject<ObjectOrNothing>("5").Value);
    }

    // the payload is read before a case is chosen, so floats are parsed as double unless the
    // reader is told otherwise
    [Fact]
    public void DecimalCasePrecision()
    {
        const string json = "1.1234567890123456789012345";
        var settings = new JsonSerializerSettings
        {
            FloatParseHandling = FloatParseHandling.Decimal
        };

        Assert.Equal(1.1234567890123456789012345m, JsonConvert.DeserializeObject<DecimalOrString>(json, settings).Value);
        Assert.NotEqual(1.1234567890123456789012345m, JsonConvert.DeserializeObject<DecimalOrString>(json).Value);
    }


    // a scalar is read from the reader that the union is read from, which then has to continue after it
    [Fact]
    public void ScalarCasesInCollection()
    {
        var unions = JsonConvert.DeserializeObject<List<IntOrString>>("""[1,/*comment*/"a",2147483647,"",/*comment*/-1]""");

        Assert.Equal([1, "a", int.MaxValue, "", -1], unions.Select(_ => _.Value));
    }

    [Theory]
    [InlineData("2.5", 2)]
    [InlineData("1e3", 1000)]
    public void FloatForIntegerCase(string json, int expected) =>
        Assert.Equal(expected, JsonConvert.DeserializeObject<IntOrString>(json).Value);

    [Fact]
    public void DateCases()
    {
        var unions = JsonConvert.DeserializeObject<List<DateOrInt>>("""["2020-01-02T03:04:05Z",5,"2020-01-02T03:04:05"]""");

        var utc = Assert.IsType<DateTime>(unions[0].Value);
        Assert.Equal(new(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc), utc);
        Assert.Equal(DateTimeKind.Utc, utc.Kind);
        Assert.Equal(5, unions[1].Value);
        Assert.Equal(DateTimeKind.Unspecified, Assert.IsType<DateTime>(unions[2].Value).Kind);
    }

    [Fact]
    public void DecimalCases()
    {
        var unions = JsonConvert.DeserializeObject<List<DecimalOrString>>("""[1.5,2,"a"]""");

        Assert.Equal([1.5m, 2m, "a"], unions.Select(_ => _.Value));

        var exception = Assert.Throws<JsonReaderException>(() => JsonConvert.DeserializeObject<DecimalOrString>("1e300"));
        Assert.StartsWith("Could not convert to decimal: 1E+300.", exception.Message);
    }

    [Fact]
    public void ScalarCaseErrorHasPath()
    {
        var exception = Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<List<EnumOrInts>>("""[[1],"Nope"]""", new StringEnumConverter()));

        Assert.Contains("Path '[1]', line 1, position 11.", exception.Message);
    }

    // the error is handled inside the union, so the values after it are still read
    [Fact]
    public void ScalarCaseErrorCanBeHandled()
    {
        var paths = new List<string>();
        var settings = new JsonSerializerSettings
        {
            DeserializeError = (_, _, path, _, _, markAsHandled) =>
            {
                paths.Add(path);
                markAsHandled();
            }
        };

        var unions = JsonConvert.DeserializeObject<List<GuidOrNullableInt>>("""[1,"not a guid",2]""", settings);

        Assert.Equal([1, null, 2], unions.Select(_ => _.Value));
        Assert.Equal(["[1]"], paths);
    }

    // this serializer checks for content after the value, which must not be done with the reader of the union
    [Fact]
    public void ReadWithAnotherSerializer()
    {
        var serializer = JsonSerializer.Create(
            new()
            {
                CheckAdditionalContent = true
            });
        using var reader = new JsonTextReader(new StringReader("[1,2]"));
        reader.Read();
        reader.Read();

        var union = (IntOrString) new UnionConverter().ReadJson(reader, typeof(IntOrString), null, serializer)!;

        Assert.Equal(1, union.Value);
        Assert.Equal(2, reader.ReadAsInt32());
    }

    [Fact]
    public void LinqCaseKeepsLineInfo()
    {
        var unions = JsonConvert.DeserializeObject<List<TokenOrNothing>>("[1,\n2]");

        IJsonLineInfo lineInfo = Assert.IsType<JValue>(unions[1].Value);
        Assert.True(lineInfo.HasLineInfo());
        Assert.Equal(2, lineInfo.LineNumber);
    }

#if NET11_0_OR_GREATER

    [Theory]
    [InlineData(42)]
    [InlineData("hi")]
    public void MatchesSystemTextJson(object value)
    {
        var union = value is int number ? new IntOrString(number) : new IntOrString((string) value);

        Assert.Equal(
            System.Text.Json.JsonSerializer.Serialize(union),
            JsonConvert.SerializeObject(union));
    }

#endif

    static JsonSerializerSettings InferClosedTypes =>
        new()
        {
            InferClosedTypePolymorphism = true
        };

    // the case is the declared type of the value it holds, so a closed case gets a discriminator just
    // as a property of that type does
    [Theory]
    [InlineData(null)]
    [InlineData(TypeNameHandling.Auto)]
    public void ClosedTypeCase(TypeNameHandling? handling)
    {
        var settings = InferClosedTypes;
        settings.TypeNameHandling = handling;
        var authorized = new PaymentAuthorized("p-1", 1.5m);

        var json = JsonConvert.SerializeObject(new EventOrString(authorized), settings);

        Assert.Equal("""{"$type":"PaymentAuthorized","Amount":1.5,"PaymentId":"p-1"}""", json);
        Assert.Equal(authorized, JsonConvert.DeserializeObject<EventOrString>(json, settings).Value);
    }

    // the discriminator picks the closed case, since the closed type itself does not have the
    // properties of the types derived from it
    [Fact]
    public void ClosedTypeCaseBesideObjectCase()
    {
        List<EventOrCat> values =
        [
            new(new PaymentAuthorized("p-1", 1.5m)),
            new(new Cat("Tibbles", true)),
            new(new PaymentCaptured("p-2", "r-2"))
        ];

        var json = JsonConvert.SerializeObject(values, InferClosedTypes);

        Assert.Equal(
            """[{"$type":"PaymentAuthorized","Amount":1.5,"PaymentId":"p-1"},{"Name":"Tibbles","Indoor":true},{"$type":"PaymentCaptured","Reference":"r-2","PaymentId":"p-2"}]""",
            json);
        Assert.Equal(
            values.Select(_ => _.Value),
            JsonConvert.DeserializeObject<List<EventOrCat>>(json, InferClosedTypes).Select(_ => _.Value));
    }

    // two closed cases can each have a derived type of the same name. those are told apart by their
    // properties, as other object cases are
    [Fact]
    public void ClosedTypeCasesSharingDiscriminator()
    {
        var first = new SharedNames.First.Square(1);
        var second = new SharedNames.Second.Square(2);

        var firstJson = JsonConvert.SerializeObject(new EitherShape(first), InferClosedTypes);
        var secondJson = JsonConvert.SerializeObject(new EitherShape(second), InferClosedTypes);

        Assert.Equal("""{"$type":"Square","Side":1}""", firstJson);
        Assert.Equal("""{"$type":"Square","Width":2}""", secondJson);
        Assert.Equal(first, JsonConvert.DeserializeObject<EitherShape>(firstJson, InferClosedTypes).Value);
        Assert.Equal(second, JsonConvert.DeserializeObject<EitherShape>(secondJson, InferClosedTypes).Value);
    }

    // both closed types have the derived type, so the nearest case holds it
    [Fact]
    public void ClosedTypeCaseNestedInAnother()
    {
        var union = new NodeOrBranch((Branch) new NamedLeaf("a"));

        var json = JsonConvert.SerializeObject(union, InferClosedTypes);

        Assert.Equal("""{"$type":"NamedLeaf","Name":"a"}""", json);
        Assert.Equal(new NamedLeaf("a"), JsonConvert.DeserializeObject<NodeOrBranch>(json, InferClosedTypes).Value);
    }

    // written by TypeNameHandling.Auto alone, before inference was turned on
    [Fact]
    public void ClosedTypeCaseWithFullTypeName()
    {
        var settings = InferClosedTypes;
        settings.TypeNameHandling = TypeNameHandling.Auto;
        var authorized = new PaymentAuthorized("p-1", 1.5m);

        var json = JsonConvert.SerializeObject(
            new EventOrString(authorized),
            new JsonSerializerSettings
            {
                TypeNameHandling = TypeNameHandling.Auto
            });

        Assert.Contains("PaymentAuthorized, ArgonTests", json);
        Assert.Equal(authorized, JsonConvert.DeserializeObject<EventOrString>(json, settings).Value);
    }

    [Fact]
    public void UnknownDiscriminatorForClosedTypeCase()
    {
        var exception = Assert.Throws<JsonSerializationException>(
            () => JsonConvert.DeserializeObject<EventOrString>("""{"$type":"Nonexistent","PaymentId":"p-1"}""", InferClosedTypes));

        Assert.Contains("'Nonexistent' is not a known derived type of closed type", exception.Message);
    }

    [Fact]
    public void ClosedTypeCaseWithoutInferenceHasNoDiscriminator() =>
        Assert.Equal(
            """{"Amount":1.5,"PaymentId":"p-1"}""",
            JsonConvert.SerializeObject(new EventOrString(new PaymentAuthorized("p-1", 1.5m))));

#if NET6_0_OR_GREATER
    // byte memory is written as base64
    [Fact]
    public void ByteMemoryCases()
    {
        var json = JsonConvert.SerializeObject(new ReadOnlyMemoryOrInt(new ReadOnlyMemory<byte>([1, 2])));

        Assert.Equal(
            """
            "AQI="
            """,
            json);
        var readOnlyMemory = Assert.IsType<ReadOnlyMemory<byte>>(JsonConvert.DeserializeObject<ReadOnlyMemoryOrInt>(json).Value);
        Assert.Equal([1, 2], readOnlyMemory.ToArray());

        var memory = Assert.IsType<Memory<byte>>(JsonConvert.DeserializeObject<NullableMemoryOrInt>(json).Value);
        Assert.Equal([1, 2], memory.ToArray());

        Assert.Equal(3, JsonConvert.DeserializeObject<ReadOnlyMemoryOrInt>("3").Value);
        Assert.Equal(3, JsonConvert.DeserializeObject<NullableMemoryOrInt>("3").Value);
    }

    // any other memory is written as an array
    [Fact]
    public void MemoryCase()
    {
        var json = JsonConvert.SerializeObject(new IntMemoryOrInt(new ReadOnlyMemory<int>([1, 2])));

        Assert.Equal("[1,2]", json);
        var memory = Assert.IsType<ReadOnlyMemory<int>>(JsonConvert.DeserializeObject<IntMemoryOrInt>(json).Value);
        Assert.Equal([1, 2], memory.ToArray());
    }
#endif

    public class FixedUnionConverter : JsonConverter
    {
        public override bool CanConvert(Type type) =>
            type == typeof(IntOrString);

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer) =>
            writer.WriteValue("fixed");

        public override object ReadJson(JsonReader reader, Type type, object? existingValue, JsonSerializer serializer) =>
            new IntOrString(0);
    }

    public class HasUnion
    {
        public IntOrString Value { get; set; }
    }

    // an ignored property is never read, so it does not tell which case was written
    [Fact]
    public void IgnoredPropertyDoesNotSelectCase()
    {
        Assert.Equal(new Cat("a", true), JsonConvert.DeserializeObject<CatOrPlain>("""{"Name":"a","Indoor":true}""").Value);
        Assert.Equal(new Cat("a", true), JsonConvert.DeserializeObject<CatOrPlain>("""{"Indoor":true,"Name":"a"}""").Value);

        // it is still no reason to reject the case
        var plain = Assert.IsType<Plain>(JsonConvert.DeserializeObject<CatOrPlain>("""{"Indoor":true,"Size":2}""").Value);
        Assert.Equal(2, plain.Size);
        Assert.False(plain.Indoor);
    }

    [Fact]
    public void NestedUnionCase()
    {
        AssertRoundTrips(new NestedOrBool(true), "true");
        AssertRoundTrips(new NestedOrBool(new IntOrString(5)), "5");
        AssertRoundTrips(new NestedOrBool(new IntOrString("a")), "\"a\"");

        var exception = Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<NestedOrInt>("5"));
        Assert.Contains("is ambiguous", exception.Message);
        exception = Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<NestedOrBool>("[]"));
        Assert.Contains("No case of union type", exception.Message);
    }

    [Fact]
    public void NestedUnionWithObjectCases()
    {
        AssertRoundTrips(new PetOrOrder(new UnionPet(new Cat("a", true))), """{"Name":"a","Indoor":true}""");
        AssertRoundTrips(new PetOrOrder(new UnionPet(new Dog("a", true))), """{"Name":"a","GoodBoy":true}""");
        AssertRoundTrips(new PetOrOrder(new Order(1)), """{"Id":1}""");
        AssertRoundTrips(new PetOrderOrBool(new PetOrOrder(new UnionPet(new Dog("a", true)))), """{"Name":"a","GoodBoy":true}""");
        AssertRoundTrips(new PetOrderOrBool(true), "true");

        // Name alone is in both cases of the nested union
        var exception = Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<PetOrOrder>("""{"Name":"a"}"""));
        Assert.Contains("equally well", exception.Message);
        exception = Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<PetOrOrder>("""{"Other":"a"}"""));
        Assert.Contains("No case of union type", exception.Message);
    }

    // a case of the union itself is used before the same one in a nested union
    [Fact]
    public void ObjectCaseBesideNestedUnionWithTheSameCase()
    {
        AssertRoundTrips(new PetOrCat(new Cat("a", true)), """{"Name":"a","Indoor":true}""");
        AssertRoundTrips(new PetOrCat(new UnionPet(new Dog("a", true))), """{"Name":"a","GoodBoy":true}""");
        Assert.Equal(new Cat("a", false), JsonConvert.DeserializeObject<PetOrCat>("""{"Name":"a"}""").Value);
    }

    // the type name is that of the innermost case
    [Theory]
    [InlineData(TypeNameHandling.Objects)]
    [InlineData(TypeNameHandling.Auto)]
    public void NestedUnionWithTypeName(TypeNameHandling handling)
    {
        var settings = new JsonSerializerSettings
        {
            TypeNameHandling = handling
        };
        var union = new TwinsOrCounts(new UnionTwins(new TwinB("x")));

        var json = JsonConvert.SerializeObject(union, settings);

        Assert.Contains("\"$type\"", json);
        Assert.Equal(union, JsonConvert.DeserializeObject<TwinsOrCounts>(json, settings));
    }

    [Fact]
    public void SharedReferenceBetweenNestedUnions()
    {
        var settings = new JsonSerializerSettings
        {
            PreserveReferencesHandling = PreserveReferencesHandling.Objects
        };
        var cat = new Cat("Tibbles", true);

        var unions = new List<PetOrOrder>
        {
            new(new UnionPet(cat)),
            new(new UnionPet(cat))
        };

        var json = JsonConvert.SerializeObject(unions, settings);

        Assert.Contains("\"$ref\"", json);

        var result = JsonConvert.DeserializeObject<List<PetOrOrder>>(json, settings);

        Assert.Equal(new UnionPet(cat), result[0].Value);
        Assert.Same(((UnionPet) result[0].Value!).Value, ((UnionPet) result[1].Value!).Value);
    }

    // the discriminator selects a type with properties that the closed type does not have
    [Fact]
    public void NestedUnionWithClosedType()
    {
        var settings = new JsonSerializerSettings
        {
            InferClosedTypePolymorphism = true
        };
        var union = new VehicleOrBoolOrCounts(new VehicleOrBool(new Truck("a", 3)));

        var json = JsonConvert.SerializeObject(union, settings);

        Assert.Contains("\"$type\":\"Truck\"", json);
        Assert.Equal(union, JsonConvert.DeserializeObject<VehicleOrBoolOrCounts>(json, settings));
    }

    // each is a case of the other
    [Fact]
    public void RecursiveUnions()
    {
        Assert.Equal(5, ((RightUnion) JsonConvert.DeserializeObject<LeftUnion>("5").Value!).Value);
        Assert.Equal("a", JsonConvert.DeserializeObject<LeftUnion>("\"a\"").Value);
    }

    // the contracts of the cases are kept on that of the union, so they are new every time as well
    [Fact]
    public void ResolverThatDoesNotKeepContracts()
    {
        var settings = new JsonSerializerSettings
        {
            ContractResolver = new ForgetfulResolver()
        };

        Assert.Equal(5, ((RightUnion) JsonConvert.DeserializeObject<LeftUnion>("5", settings).Value!).Value);
        Assert.Equal("a", JsonConvert.DeserializeObject<LeftUnion>("\"a\"", settings).Value);
        Assert.Equal(new Dog("a", true), JsonConvert.DeserializeObject<UnionPet>("""{"Name":"a","GoodBoy":true}""", settings).Value);
    }

    class ForgetfulResolver :
        DefaultContractResolver
    {
        public override JsonContract ResolveContract(Type type) =>
            CreateContract(type);
    }

    [Fact]
    public void ResolversWithDifferentNames()
    {
        var snakeCase = new JsonSerializerSettings
        {
            ContractResolver = new DefaultContractResolver
            {
                NamingStrategy = new SnakeCaseNamingStrategy()
            }
        };

        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(new Dog("a", true), JsonConvert.DeserializeObject<UnionPet>("""{"Name":"a","GoodBoy":true}""").Value);
            Assert.Equal(new Dog("a", true), JsonConvert.DeserializeObject<UnionPet>("""{"name":"a","good_boy":true}""", snakeCase).Value);
            Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<UnionPet>("""{"Name":"a","GoodBoy":true}""", snakeCase));
        }
    }

    // each converter was asked about each case, for every value
    [Fact]
    public void ConverterIsAskedOncePerCase()
    {
        var converter = new CountingConverter();
        var settings = new JsonSerializerSettings
        {
            Converters =
            {
                converter
            }
        };

        var result = JsonConvert.DeserializeObject<List<IntOrString>>("""[1,"a",2,"b"]""", settings);

        Assert.Equal([1, "a", 2, "b"], result.Select(_ => _.Value));
        Assert.Distinct(converter.Types);
    }

    class CountingConverter :
        JsonConverter
    {
        public List<Type> Types { get; } = [];

        public override bool CanConvert(Type type)
        {
            Types.Add(type);
            return false;
        }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer) =>
            throw new NotImplementedException();

        public override object ReadJson(JsonReader reader, Type type, object? existingValue, JsonSerializer serializer) =>
            throw new NotImplementedException();
    }

#if NET6_0_OR_GREATER
    [Fact]
    public void HalfCase()
    {
        AssertRoundTrips(new HalfOrBool((Half) 1.5), "1.5");
        AssertRoundTrips(new HalfOrBool(Half.NaN), "\"NaN\"");
        AssertRoundTrips(new HalfOrBool(Half.PositiveInfinity), "\"Infinity\"");
        AssertRoundTrips(new HalfOrBool(Half.NegativeInfinity), "\"-Infinity\"");
        AssertRoundTrips(new HalfOrBool(true), "true");
    }

    public union HalfOrBool(Half, bool);
#endif

    // a dictionary takes every property, so it is used when no other case has all of them
    [Fact]
    public void DictionaryCaseBesideObjectCase()
    {
        AssertRoundTrips(new CatOrCounts(new Cat("a", true)), """{"Name":"a","Indoor":true}""");

        var counts = JsonConvert.DeserializeObject<CatOrCounts>("""{"x":1,"Name":2}""").Value;
        Assert.Equal(
            new Dictionary<string, int>
            {
                ["x"] = 1,
                ["Name"] = 2
            },
            counts);

        var token = JsonConvert.DeserializeObject<CatOrJObject>("""{"x":1}""").Value;
        Assert.Equal(1, (int) Assert.IsType<JObject>(token)["x"]!);
        Assert.IsType<Cat>(JsonConvert.DeserializeObject<CatOrJObject>("""{"Name":"a","Indoor":true}""").Value);

        token = JsonConvert.DeserializeObject<CatOrObject>("""{"x":1}""").Value;
        Assert.Equal(1, (int) Assert.IsType<JObject>(token)["x"]!);
        Assert.IsType<Cat>(JsonConvert.DeserializeObject<CatOrObject>("""{"Name":"a","Indoor":true}""").Value);
        Assert.IsType<JObject>(JsonConvert.DeserializeObject<ObjectOrVersion>("{}").Value);

        // the content of an object is up to a converter
        Assert.Equal(new Point(1, 2), JsonConvert.DeserializeObject<CatOrPoint>("""{"x":1,"y":2}""").Value);
        Assert.Equal(new Cat("a", true), JsonConvert.DeserializeObject<CatOrPoint>("""{"Name":"a","Indoor":true}""").Value);

        var exception = Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<CountsOrNames>("""{"x":1}"""));
        Assert.Contains("equally well", exception.Message);
    }

    static void AssertRoundTrips<T>(T union, string json)
    {
        Assert.Equal(json, JsonConvert.SerializeObject(union));
        Assert.Equal(union, JsonConvert.DeserializeObject<T>(json));
    }
}

public union IntOrString(int, string);

public union CatOrPlain(Cat, Plain);

public class Plain
{
    public string? Name { get; set; }
    public int Size { get; set; }

    [JsonIgnore]
    public bool Indoor { get; set; }
}

public union NestedOrBool(IntOrString, bool);

public union NestedOrInt(IntOrString, int);

public union PetOrOrder(UnionPet, Order);

public union PetOrderOrBool(PetOrOrder, bool);

public record Order(int Id);

public union PetOrCat(UnionPet, Cat);

public union TwinsOrCounts(UnionTwins, Dictionary<string, object>);

public closed record Vehicle(string Name);

public sealed record Car(string Name) : Vehicle(Name);

public sealed record Truck(string Name, int Axles) : Vehicle(Name);

public union VehicleOrBool(Vehicle, bool);

public union VehicleOrBoolOrCounts(VehicleOrBool, Dictionary<string, object>);

public union LeftUnion(RightUnion, string);

public union RightUnion(LeftUnion, int);

public union CatOrCounts(Cat, Dictionary<string, int>);

public union CatOrJObject(Cat, JObject);

public union CatOrObject(Cat, object);

public union ObjectOrVersion(object, Version);

public union CatOrPoint(Cat, Point);

[JsonConverter(typeof(PointConverter))]
public record Point(int X, int Y);

public class PointConverter :
    JsonConverter<Point>
{
    public override void WriteJson(JsonWriter writer, Point value, JsonSerializer serializer) =>
        throw new NotImplementedException();

    public override Point ReadJson(JsonReader reader, Type type, Point? existingValue, bool hasExisting, JsonSerializer serializer)
    {
        var o = JObject.Load(reader);
        return new((int) o["x"]!, (int) o["y"]!);
    }
}

public union CountsOrNames(Dictionary<string, int>, Dictionary<string, string>);

public union IntOrNullableString(int, string?);

public union IntOrList(int, List<string>);

public union UnionPet(Cat, Dog);

public record Cat(string Name, bool Indoor);

public record Dog(string Name, bool GoodBoy);

public union UnionTwins(TwinA, TwinB);

public record TwinA(string Name);

public record TwinB(string Name);

public union DoubleOrBool(double, bool);

public union DoubleOrString(double, string);

public union EnumOrBool(DayOfWeek, bool);

public union MoneyOrInt(Money, int);

public union JObjectOrInt(JObject, int);

public union ObjectOrNothing(object);

public union DecimalOrString(decimal, string);

public union DateOrInt(DateTime, int);

public union EnumOrInts(DayOfWeek, List<int>);

public union GuidOrNullableInt(Guid, int?);

public union TokenOrNothing(JToken);

public union EventOrString(PaymentEvent, string);

public union EventOrCat(PaymentEvent, Cat);

public union NodeOrBranch(Node, Branch);

public union EitherShape(SharedNames.First.Shape, SharedNames.Second.Shape);

#if NET6_0_OR_GREATER
public union ReadOnlyMemoryOrInt(ReadOnlyMemory<byte>, int);

public union NullableMemoryOrInt(Memory<byte>?, int);

public union IntMemoryOrInt(ReadOnlyMemory<int>, int);
#endif

public static class SharedNames
{
    public static class First
    {
        public closed record Shape;

        public sealed record Square(int Side) : Shape;
    }

    public static class Second
    {
        public closed record Shape;

        public sealed record Square(int Width) : Shape;
    }
}

[JsonConverter(typeof(MoneyConverter))]
public record Money(decimal Amount, string Currency);

public class MoneyConverter : JsonConverter
{
    public override bool CanConvert(Type type) =>
        type == typeof(Money);

    public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
    {
        var money = (Money) value;
        writer.WriteValue($"{money.Amount.ToString(InvariantCulture)} {money.Currency}");
    }

    public override object ReadJson(JsonReader reader, Type type, object? existingValue, JsonSerializer serializer)
    {
        if (reader.Value is not string text)
        {
            throw new JsonSerializationException("Expected a string.");
        }

        var parts = text.Split(' ');
        return new Money(decimal.Parse(parts[0], InvariantCulture), parts[1]);
    }
}
