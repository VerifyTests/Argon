// Copyright (c) 2007 James Newton-King. All rights reserved.
// Use of this source code is governed by The MIT License,
// as found in the license.md file.

using TestObjects;
using Formatting = Argon.Formatting;

// ReSharper disable PossibleMultipleEnumeration

public class DynamicContractResolver(char startingWithChar) : DefaultContractResolver
{
    protected override IList<JsonProperty> CreateProperties(Type type, MemberSerialization memberSerialization)
    {
        var properties = base.CreateProperties(type, memberSerialization);

        // only serializer properties that start with the specified character
        properties =
            properties.Where(_ => _.PropertyName.StartsWith(startingWithChar.ToString())).ToList();

        return properties;
    }
}

public class EscapedPropertiesContractResolver : DefaultContractResolver
{
    public string PropertyPrefix { get; set; }
    public string PropertySuffix { get; set; }

    protected override string ResolvePropertyName(string propertyName) =>
        base.ResolvePropertyName(PropertyPrefix + propertyName + PropertySuffix);
}

public class Book
{
    public string BookName { get; set; }
    public decimal BookPrice { get; set; }
    public string AuthorName { get; set; }
    public int AuthorAge { get; set; }
    public string AuthorCountry { get; set; }
}

public class IPersonContractResolver : DefaultContractResolver
{
    protected override JsonContract CreateContract(Type type)
    {
        if (type == typeof(Employee))
        {
            type = typeof(IPerson);
        }

        return base.CreateContract(type);
    }
}

public class AddressWithDataMember
{
    [DataMember(Name = "CustomerAddress1")]
    public string AddressLine1 { get; set; }
}

public class ContractResolverTests : TestFixtureBase
{
    // CreateProperties used List.Sort (unstable introsort) so properties without an explicit Order
    // lost their declaration order once the type had more than 16 members and any property carried an Order.
    [Fact]
    public void PropertyOrderIsStableWhenAPropertyHasOrder()
    {
        var json = JsonConvert.SerializeObject(new ManyProperties());
        var names = JObject.Parse(json)
            .Properties()
            .Select(_ => _.Name)
            .ToList();

        var expected = new List<string>();
        for (var i = 1; i <= 18; i++)
        {
            expected.Add($"P{i:D2}");
        }

        // The ordered property sorts last (Order 1 > the implicit -1 of the rest),
        // and the unordered properties keep declaration order.
        expected.Add("Ordered");

        Assert.Equal(expected, names);
    }

    [Fact]
    public void DefaultConvertersContainsASingleEncodingConverter()
    {
        var count = DefaultContractResolver.Converters.Count(_ => _.GetType().Name == "EncodingConverter");

        Assert.Equal(1, count);
    }

    public class ManyProperties
    {
        public int P01 { get; set; }
        public int P02 { get; set; }
        public int P03 { get; set; }
        public int P04 { get; set; }
        public int P05 { get; set; }
        public int P06 { get; set; }
        public int P07 { get; set; }
        public int P08 { get; set; }
        public int P09 { get; set; }
        public int P10 { get; set; }
        public int P11 { get; set; }
        public int P12 { get; set; }
        public int P13 { get; set; }
        public int P14 { get; set; }
        public int P15 { get; set; }
        public int P16 { get; set; }
        public int P17 { get; set; }
        public int P18 { get; set; }

        [JsonProperty(Order = 1)]
        public int Ordered { get; set; }
    }

    [Fact]
    public void BuiltInConvertersAreExposedAsList()
    {
        // Converters is typed as List<JsonConverter> for binary compatibility with
        // assemblies compiled against the original signature (e.g. Verify.EntityFramework).
        var propertyType = typeof(DefaultContractResolver)
            .GetProperty(nameof(DefaultContractResolver.Converters))!
            .PropertyType;

        Assert.Equal(typeof(List<JsonConverter>), propertyType);
        Assert.NotEmpty(DefaultContractResolver.Converters);
    }

    [Fact]
    public void FieldsSerializationIncludesBaseClassPrivateFields()
    {
        var model = new FieldsModel(baseValue: 7, derivedValue: 9);

        var json = JsonConvert.SerializeObject(model);
        // Type.GetFields does not return inherited private fields, so before the fix baseField was dropped
        Assert.Contains("baseField", json);

        var roundTripped = JsonConvert.DeserializeObject<FieldsModel>(json)!;
        Assert.Equal(7, roundTripped.GetBaseValue());
        Assert.Equal(9, roundTripped.DerivedValue);
    }

    [JsonObject(MemberSerialization.Fields)]
    public class FieldsModel : FieldsModelBase
    {
        public int DerivedValue;

        public FieldsModel()
        {
        }

        public FieldsModel(int baseValue, int derivedValue)
        {
            SetBaseValue(baseValue);
            DerivedValue = derivedValue;
        }
    }

    public class FieldsModelBase
    {
        int baseField;

        protected void SetBaseValue(int value) =>
            baseField = value;

        public int GetBaseValue() =>
            baseField;
    }

    [Fact]
    public void JsonPropertyDefaultValue()
    {
        var p1 = new JsonProperty(typeof(object), typeof(Object));

        Assert.Null(p1.GetResolvedDefaultValue());
        Assert.Null(p1.DefaultValue);

        var p2 = new JsonProperty(typeof(int), typeof(Object));

        Assert.Equal(0, p2.GetResolvedDefaultValue());
        Assert.Null(p2.DefaultValue);

        var p3 = new JsonProperty(typeof(DateTime), typeof(Object));

        Assert.Equal(new DateTime(), p3.GetResolvedDefaultValue());
        Assert.Null(p3.DefaultValue);

        var p4 = new JsonProperty(typeof(CompareOptions), typeof(Object));

        Assert.Equal(CompareOptions.None, (CompareOptions) p4.GetResolvedDefaultValue());
        Assert.Null(p4.DefaultValue);
    }

    [Fact]
    public void ListInterface()
    {
        var resolver = new DefaultContractResolver();
        var contract = (JsonArrayContract) resolver.ResolveContract(typeof(IList<int>));

        Assert.True(contract.IsInstantiable);
        Assert.Equal(typeof(List<int>), contract.CreatedType);
        Assert.NotNull(contract.DefaultCreator);
    }

    [Fact]
    public void AbstractTestClass()
    {
        var resolver = new DefaultContractResolver();
        var contract = (JsonObjectContract) resolver.ResolveContract(typeof(AbstractTestClass));

        Assert.False(contract.IsInstantiable);
        Assert.Null(contract.DefaultCreator);
        Assert.Null(contract.OverrideCreator);

        var settings = new JsonSerializerSettings
        {
            ContractResolver = resolver
        };
        var exception = Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<AbstractTestClass>("{Value:'Value!'}", settings));
        Assert.Equal("Could not create an instance of type TestObjects.AbstractTestClass. Type is an interface or abstract class and cannot be instantiated. Path 'Value', line 1, position 7.", exception.Message);

        contract.DefaultCreator = () => new AbstractImplementationTestClass();

        var o = JsonConvert.DeserializeObject<AbstractTestClass>(
            "{Value:'Value!'}",
            settings);

        Assert.Equal("Value!", o.Value);
    }

    [Fact]
    public void AbstractListTestClass()
    {
        var resolver = new DefaultContractResolver();
        var contract = (JsonArrayContract) resolver.ResolveContract(typeof(AbstractListTestClass<int>));

        Assert.False(contract.IsInstantiable);
        Assert.Null(contract.DefaultCreator);
        Assert.False(contract.HasParameterizedCreatorInternal);

        var settings = new JsonSerializerSettings
        {
            ContractResolver = resolver
        };
        var exception = Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<AbstractListTestClass<int>>("[1,2]", settings));
        Assert.Equal("Could not create an instance of type TestObjects.AbstractListTestClass`1[System.Int32]. Type is an interface or abstract class and cannot be instantiated. Path '', line 1, position 1.", exception.Message);

        contract.DefaultCreator = () => new AbstractImplementationListTestClass<int>();

        var l = JsonConvert.DeserializeObject<AbstractListTestClass<int>>("[1,2]",
            settings);

        Assert.Equal(2, l.Count);
        Assert.Equal(1, l[0]);
        Assert.Equal(2, l[1]);
    }

    public class CustomList<T> : List<T>;

    [Fact]
    public void ListInterfaceDefaultCreator()
    {
        var resolver = new DefaultContractResolver();
        var contract = (JsonArrayContract) resolver.ResolveContract(typeof(IList<int>));

        Assert.True(contract.IsInstantiable);
        Assert.NotNull(contract.DefaultCreator);

        contract.DefaultCreator = () => new CustomList<int>();

        var l = JsonConvert.DeserializeObject<IList<int>>(
            "[1,2,3]",
            new JsonSerializerSettings
            {
                ContractResolver = resolver
            });

        Assert.Equal(typeof(CustomList<int>), l.GetType());
        Assert.Equal(3, l.Count);
        Assert.Equal(1, l[0]);
        Assert.Equal(2, l[1]);
        Assert.Equal(3, l[2]);
    }

    public class CustomDictionary<TKey, TValue> : Dictionary<TKey, TValue>;

    [Fact]
    public void DictionaryInterfaceDefaultCreator()
    {
        var resolver = new DefaultContractResolver();
        var contract = (JsonDictionaryContract) resolver.ResolveContract(typeof(IDictionary<string, int>));

        Assert.True(contract.IsInstantiable);
        Assert.NotNull(contract.DefaultCreator);

        contract.DefaultCreator = () => new CustomDictionary<string, int>();

        var d = JsonConvert.DeserializeObject<IDictionary<string, int>>("{key1:1,key2:2}", new JsonSerializerSettings
        {
            ContractResolver = resolver
        });

        Assert.Equal(typeof(CustomDictionary<string, int>), d.GetType());
        Assert.Equal(2, d.Count);
        Assert.Equal(1, d["key1"]);
        Assert.Equal(2, d["key2"]);
    }

    [Fact]
    public void AbstractDictionaryTestClass()
    {
        var resolver = new DefaultContractResolver();
        var contract = (JsonDictionaryContract) resolver.ResolveContract(typeof(AbstractDictionaryTestClass<string, int>));

        Assert.False(contract.IsInstantiable);
        Assert.Null(contract.DefaultCreator);
        Assert.False(contract.HasParameterizedCreatorInternal);

        var settings = new JsonSerializerSettings
        {
            ContractResolver = resolver
        };
        var exception = Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<AbstractDictionaryTestClass<string, int>>("{key1:1,key2:2}", settings));
        Assert.Equal("Could not create an instance of type TestObjects.AbstractDictionaryTestClass`2[System.String,System.Int32]. Type is an interface or abstract class and cannot be instantiated. Path 'key1', line 1, position 6.", exception.Message);

        contract.DefaultCreator = () => new AbstractImplementationDictionaryTestClass<string, int>();

        var d = JsonConvert.DeserializeObject<AbstractDictionaryTestClass<string, int>>("{key1:1,key2:2}", settings);

        Assert.Equal(2, d.Count);
        Assert.Equal(1, d["key1"]);
        Assert.Equal(2, d["key2"]);
    }

    [Fact]
    public void SerializeWithEscapedPropertyName()
    {
        var json = JsonConvert.SerializeObject(
            new AddressWithDataMember
            {
                AddressLine1 = "value!"
            },
            new JsonSerializerSettings
            {
                ContractResolver = new EscapedPropertiesContractResolver
                {
                    PropertySuffix = @"-'-""-"
                }
            });

        Assert.Equal("""{"AddressLine1-'-\"-":"value!"}""", json);

        var reader = new JsonTextReader(new StringReader(json));
        reader.Read();
        reader.Read();

        Assert.Equal(@"AddressLine1-'-""-", reader.Value);
    }

    [Fact]
    public void SerializeWithHtmlEscapedPropertyName()
    {
        var json = JsonConvert.SerializeObject(
            new AddressWithDataMember
            {
                AddressLine1 = "value!"
            },
            new JsonSerializerSettings
            {
                ContractResolver = new EscapedPropertiesContractResolver
                {
                    PropertyPrefix = "<b>",
                    PropertySuffix = "</b>"
                },
                EscapeHandling = EscapeHandling.EscapeHtml
            });

        Assert.Equal("""{"\u003cb\u003eAddressLine1\u003c/b\u003e":"value!"}""", json);

        var reader = new JsonTextReader(new StringReader(json));
        reader.Read();
        reader.Read();

        Assert.Equal("<b>AddressLine1</b>", reader.Value);
    }

    [Fact]
    public void CalculatingPropertyNameEscapedSkipping()
    {
        var p = new JsonProperty(typeof(Object),typeof(Object)) {PropertyName = "abc"};
        Assert.True(p.skipNameEscape);

        p = new(typeof(Object),typeof(Object)) {PropertyName = "123"};
        Assert.True(p.skipNameEscape);

        p = new(typeof(Object),typeof(Object)) {PropertyName = "._-"};
        Assert.True(p.skipNameEscape);

        p = new(typeof(Object),typeof(Object)) {PropertyName = "!@#"};
        Assert.True(p.skipNameEscape);

        p = new(typeof(Object),typeof(Object)) {PropertyName = "$%^"};
        Assert.True(p.skipNameEscape);

        p = new(typeof(Object),typeof(Object)) {PropertyName = "?*("};
        Assert.True(p.skipNameEscape);

        p = new(typeof(Object),typeof(Object)) {PropertyName = ")_+"};
        Assert.True(p.skipNameEscape);

        p = new(typeof(Object),typeof(Object)) {PropertyName = "=:,"};
        Assert.True(p.skipNameEscape);

        p = new(typeof(Object),typeof(Object)) {PropertyName = null};
        Assert.True(p.skipNameEscape);

        p = new(typeof(Object),typeof(Object)) {PropertyName = "&"};
        Assert.False(p.skipNameEscape);

        p = new(typeof(Object),typeof(Object)) {PropertyName = "<"};
        Assert.False(p.skipNameEscape);

        p = new(typeof(Object),typeof(Object)) {PropertyName = ">"};
        Assert.False(p.skipNameEscape);

        p = new(typeof(Object),typeof(Object)) {PropertyName = "'"};
        Assert.False(p.skipNameEscape);

        p = new(typeof(Object),typeof(Object)) {PropertyName = @""""};
        Assert.False(p.skipNameEscape);

        p = new(typeof(Object),typeof(Object)) {PropertyName = Environment.NewLine};
        Assert.False(p.skipNameEscape);

        p = new(typeof(Object),typeof(Object)) {PropertyName = "\0"};
        Assert.False(p.skipNameEscape);

        p = new(typeof(Object),typeof(Object)) {PropertyName = "\n"};
        Assert.False(p.skipNameEscape);

        p = new(typeof(Object),typeof(Object)) {PropertyName = "\v"};
        Assert.False(p.skipNameEscape);

        p = new(typeof(Object),typeof(Object)) {PropertyName = "\u00B9"};
        Assert.False(p.skipNameEscape);
    }

    [Fact]
    public void DeserializeDataMemberClassWithNoDataContract()
    {
        var resolver = new DefaultContractResolver();
        var contract = (JsonObjectContract) resolver.ResolveContract(typeof(AddressWithDataMember));

        Assert.Equal("AddressLine1", contract.Properties[0].PropertyName);
    }

    [Fact]
    public void ResolveProperties_IgnoreStatic()
    {
        var resolver = new DefaultContractResolver();
        var contract = (JsonObjectContract) resolver.ResolveContract(typeof(NumberFormatInfo));

        Assert.DoesNotContain(contract.Properties, _ => _.PropertyName == "InvariantInfo");
    }

    [Fact]
    public void ParameterizedCreator()
    {
        var resolver = new DefaultContractResolver();
        var contract = (JsonObjectContract) resolver.ResolveContract(typeof(PublicParameterizedConstructorWithPropertyNameConflictWithAttribute));

        Assert.Null(contract.DefaultCreator);
        Assert.NotNull(contract.ParameterizedCreator);
        Assert.Single(contract.CreatorParameters);
        Assert.Equal("name", contract.CreatorParameters[0].PropertyName);

        contract.ParameterizedCreator = null;
        Assert.Null(contract.ParameterizedCreator);
    }

    [Fact]
    public void OverrideCreator()
    {
        var resolver = new DefaultContractResolver();
        var contract = (JsonObjectContract) resolver.ResolveContract(typeof(MultipleParametrizedConstructorsJsonConstructor));

        Assert.Null(contract.DefaultCreator);
        Assert.NotNull(contract.OverrideCreator);
        Assert.Equal(2, contract.CreatorParameters.Count);
        Assert.Equal("Value", contract.CreatorParameters[0].PropertyName);
        Assert.Equal("Age", contract.CreatorParameters[1].PropertyName);

        contract.OverrideCreator = null;
        Assert.Null(contract.OverrideCreator);
    }

    [Fact]
    public void CustomOverrideCreator()
    {
        var resolver = new DefaultContractResolver();
        var contract = (JsonObjectContract) resolver.ResolveContract(typeof(MultipleParametrizedConstructorsJsonConstructor));

        var ensureCustomCreatorCalled = false;

        contract.OverrideCreator = args =>
        {
            ensureCustomCreatorCalled = true;
            return new MultipleParametrizedConstructorsJsonConstructor((string) args[0], (int) args[1]);
        };
        Assert.NotNull(contract.OverrideCreator);

        var o = JsonConvert.DeserializeObject<MultipleParametrizedConstructorsJsonConstructor>("{Value:'value!', Age:1}", new JsonSerializerSettings
        {
            ContractResolver = resolver
        });

        Assert.Equal("value!", o.Value);
        Assert.Equal(1, o.Age);
        Assert.True(ensureCustomCreatorCalled);
    }

    [Fact]
    public void SerializeInterface()
    {
        var employee = new Employee
        {
            BirthDate = new(1977, 12, 30, 1, 1, 1, DateTimeKind.Utc),
            FirstName = "Maurice",
            LastName = "Moss",
            Department = "IT",
            JobTitle = "Support"
        };

        var iPersonJson = JsonConvert.SerializeObject(
            employee,
            Formatting.Indented,
            new JsonSerializerSettings
            {
                ContractResolver = new IPersonContractResolver()
            });

        var o = JObject.Parse(iPersonJson);

        Assert.Equal("Maurice", (string) o["FirstName"]);
        Assert.Equal("Moss", (string) o["LastName"]);
        Assert.Equal("1977-12-30T01:01:01Z", (string)o["BirthDate"]);
    }

    [Fact]
    public void SingleTypeWithMultipleContractResolvers()
    {
        var book = new Book
        {
            BookName = "The Gathering Storm",
            BookPrice = 16.19m,
            AuthorName = "Brandon Sanderson",
            AuthorAge = 34,
            AuthorCountry = "United States of America"
        };

        var startingWithA = JsonConvert.SerializeObject(book, Formatting.Indented,
            new JsonSerializerSettings {ContractResolver = new DynamicContractResolver('A')});

        // {
        //   "AuthorName": "Brandon Sanderson",
        //   "AuthorAge": 34,
        //   "AuthorCountry": "United States of America"
        // }

        var startingWithB = JsonConvert.SerializeObject(book, Formatting.Indented,
            new JsonSerializerSettings {ContractResolver = new DynamicContractResolver('B')});

        // {
        //   "BookName": "The Gathering Storm",
        //   "BookPrice": 16.19
        // }

        XUnitAssert.AreEqualNormalized(
            """
            {
              "AuthorName": "Brandon Sanderson",
              "AuthorAge": 34,
              "AuthorCountry": "United States of America"
            }
            """,
            startingWithA);

        XUnitAssert.AreEqualNormalized(
            """
            {
              "BookName": "The Gathering Storm",
              "BookPrice": 16.19
            }
            """,
            startingWithB);
    }

    //TODO:
//     [Fact]
//     public void SerializeCompilerGeneratedMembers()
//     {
//         var structTest = new StructTest
//         {
//             IntField = 1,
//             IntProperty = 2,
//             StringField = "Field",
//             StringProperty = "Property"
//         };
//
//         var skipCompilerGeneratedResolver = new DefaultContractResolver();
//
//         var skipCompilerGeneratedJson = JsonConvert.SerializeObject(structTest, Formatting.Indented,
//             new JsonSerializerSettings { ContractResolver = skipCompilerGeneratedResolver });
//
//         XUnitAssert.AreEqualNormalized(@"{
//   ""StringField"": ""Field"",
//   ""IntField"": 1,
//   ""StringProperty"": ""Property"",
//   ""IntProperty"": 2
// }", skipCompilerGeneratedJson);
//
//         var includeCompilerGeneratedResolver = new IncludeCompilerGeneratedResolver
//         {
//             SerializeCompilerGeneratedMembers = true
//         };
//
//         var includeCompilerGeneratedJson = JsonConvert.SerializeObject(structTest, Formatting.Indented,
//             new JsonSerializerSettings
//             {
//                 ContractResolver = includeCompilerGeneratedResolver
//             });
//
//         var o = JObject.Parse(includeCompilerGeneratedJson);
//
//         Console.WriteLine(includeCompilerGeneratedJson);
//
//         Assert.Equal("Property", (string)o["<StringProperty>k__BackingField"]);
//         Assert.Equal(2, (int)o["<IntProperty>k__BackingField"]);
//     }
//
//     public class IncludeCompilerGeneratedResolver : DefaultContractResolver
//     {
//         protected override List<MemberInfo> GetSerializableMembers(Type type)
//         {
//             var serializableMembers = ReflectionUtils.GetFieldsAndProperties(type, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).ToList();
//             return serializableMembers;
//         }
//     }

    [Fact]
    public void NonGenericDictionary_KeyValueTypes()
    {
        var resolver = new DefaultContractResolver();

        var c = (JsonDictionaryContract) resolver.ResolveContract(typeof(IDictionary));

        Assert.Null(c.DictionaryKeyType);
        Assert.Null(c.DictionaryValueType);
    }

    [Fact]
    public void JsonRequiredAttribute()
    {
        var resolver = new DefaultContractResolver();

        var contract = (JsonObjectContract) resolver.ResolveContract(typeof(RequiredPropertyTestClass));

        var property1 = contract.Properties["Name"];

        Assert.Equal(Required.Always, property1.Required);
        Assert.True(property1.IsRequiredSpecified);
    }

    [Fact]
    public void JsonPropertyAttribute_Required()
    {
        var resolver = new DefaultContractResolver();

        var contract = (JsonObjectContract) resolver.ResolveContract(typeof(RequiredObject));

        var unset = contract.Properties["UnsetProperty"];

        Assert.Equal(Required.Default, unset.Required);
        Assert.False( unset.IsRequiredSpecified);

        var allowNull = contract.Properties["AllowNullProperty"];

        Assert.Equal(Required.AllowNull, allowNull.Required);
        Assert.True(allowNull.IsRequiredSpecified);
    }

    [Fact]
    public void InternalConverter_Object_NotSet()
    {
        var resolver = new DefaultContractResolver();

        var contract = (JsonObjectContract) resolver.ResolveContract(typeof(object));

        Assert.Null(contract.InternalConverter);
    }

    [Fact]
    public void InternalConverter_Regex_Set()
    {
        var resolver = new DefaultContractResolver();

        var contract = resolver.ResolveContract(typeof(Regex));

        Assert.IsType<RegexConverter>(contract.InternalConverter);
    }

    // false was published before the properties had been checked, so another thread using the
    // contract for the first time skipped the required members
    [Fact]
    public async Task RequiredPropertiesAreSeenByConcurrentFirstUse()
    {
        var properties = Enumerable.Range(0, 2000)
            .Select(_ => new JsonProperty(typeof(int), typeof(object))
            {
                PropertyName = $"Property{_}"
            })
            .ToList();
        properties[^1].Required = Required.Always;

        const int threads = 4;
        for (var round = 0; round < 100; round++)
        {
            var contract = new JsonObjectContract(typeof(object));
            contract.Properties.AddRange(properties);

            using var barrier = new Barrier(threads);
            var results = await Task.WhenAll(
                Enumerable.Range(0, threads)
                    .Select(_ => Task.Factory.StartNew(
                        () =>
                        {
                            barrier.SignalAndWait();
                            return contract.HasRequiredOrDefaultValueProperties;
                        },
                        TaskCreationOptions.LongRunning)));

            Assert.All(results, Assert.True);
        }
    }

    // the default resolver is used in place of null, but not when writing a dictionary
    [Fact]
    public void NullContractResolver()
    {
        var value = new Dictionary<string, object>
        {
            {
                "a", new Dictionary<int, Book>
                {
                    {
                        1, new Book
                        {
                            BookName = "name"
                        }
                    }
                }
            },
            {
                "b", new[]
                {
                    1
                }
            }
        };

        var serializer = new JsonSerializer
        {
            ContractResolver = null
        };

        var stringWriter = new StringWriter();
        serializer.Serialize(stringWriter, value);
        Assert.Equal(JsonConvert.SerializeObject(value), stringWriter.ToString());

        var result = serializer.Deserialize<Dictionary<string, JToken>>(new JsonTextReader(new StringReader(stringWriter.ToString())));
        Assert.Equal("name", (string) result["a"]["1"]!["BookName"]);
    }
}