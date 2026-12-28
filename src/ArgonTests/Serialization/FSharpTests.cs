// Copyright (c) 2007 James Newton-King. All rights reserved.
// Use of this source code is governed by The MIT License,
// as found in the license.md file.

using System.Collections.ObjectModel;
using Microsoft.FSharp.Collections;
using Microsoft.FSharp.Core;
using Formatting = Argon.Formatting;

// ReSharper disable UnusedVariable

public class FSharpTests : TestFixtureBase
{
    static JsonConverter[] converters =
    [
        new FSharpListConverter(),
        new FSharpMapConverter()
    ];

    [Fact]
    public void List()
    {
        var l = ListModule.OfSeq(
        [
            1,
            2,
            3
        ]);

        var json = JsonConvert.SerializeObject(l, Formatting.Indented, converters);

        XUnitAssert.AreEqualNormalized(
            """
            [
              1,
              2,
              3
            ]
            """,
            json);

        var l2 = JsonConvert.DeserializeObject<FSharpList<int>>(json, converters);

        Assert.Equal(l.Length, l2.Length);
        Assert.Equal(l, l2);
    }

    [Fact]
    public void Set()
    {
        var l = SetModule.OfSeq(
        [
            1,
            2,
            3
        ]);

        var json = JsonConvert.SerializeObject(l, Formatting.Indented, converters);

        XUnitAssert.AreEqualNormalized(
            """
            [
              1,
              2,
              3
            ]
            """,
            json);

        var l2 = JsonConvert.DeserializeObject<FSharpSet<int>>(json, converters);

        Assert.Equal(l.Count, l2.Count);
        Assert.Equal(l, l2);
    }

    [Fact]
    public void Map()
    {
        var m1 = MapModule.OfSeq(
            [
                Tuple.Create("one", 1),
                Tuple.Create("II", 2),
                Tuple.Create("3", 3)
            ]);

        var json = JsonConvert.SerializeObject(m1, Formatting.Indented, converters);

        var m2 = JsonConvert.DeserializeObject<FSharpMap<string, int>>(json, converters);

        Assert.Equal(m1.Count, m2.Count);
        Assert.Equal(1, m2["one"]);
        Assert.Equal(2, m2["II"]);
        Assert.Equal(3, m2["3"]);
    }

    [Fact]
    public void ListWithNone()
    {
        var list = ListModule.OfSeq([FSharpOption<int>.Some(1), FSharpOption<int>.None]);

        var json = JsonConvert.SerializeObject(list, FSharpConverters.Instances);

        Assert.Equal("""[{"Case":"Some","Fields":[1]},null]""", json);
        Assert.Equal(list, JsonConvert.DeserializeObject<FSharpList<FSharpOption<int>>>(json, FSharpConverters.Instances));
    }

    [Fact]
    public void Decimals()
    {
        var list = ListModule.OfSeq([FSharpOption<decimal>.Some(1234567890123.4567m), FSharpOption<decimal>.Some(decimal.MaxValue)]);

        var json = JsonConvert.SerializeObject(list, FSharpConverters.Instances);

        Assert.Equal(list, JsonConvert.DeserializeObject<FSharpList<FSharpOption<decimal>>>(json, FSharpConverters.Instances));
        Assert.Equal(
            ListModule.OfSeq([1234567890123.4567m, decimal.MaxValue]),
            JsonConvert.DeserializeObject<FSharpList<decimal>>("[1234567890123.4567,79228162514264337593543950335]", FSharpConverters.Instances));
    }

    // a converter gets the token as it is in the JSON, not one already read as a decimal
    [Fact]
    public void DecimalsWithConverter()
    {
        JsonConverter[] all = [new CentsConverter(), .. FSharpConverters.Instances];
        var list = ListModule.OfSeq([FSharpOption<decimal>.Some(1.25m)]);

        var json = JsonConvert.SerializeObject(list, all);

        Assert.Equal("""[{"Case":"Some","Fields":["125c"]}]""", json);
        Assert.Equal(list, JsonConvert.DeserializeObject<FSharpList<FSharpOption<decimal>>>(json, all));
        Assert.Equal(ListModule.OfSeq([1.25m]), JsonConvert.DeserializeObject<FSharpList<decimal>>("""["125c"]""", all));
    }

    class CentsConverter : JsonConverter<decimal>
    {
        public override void WriteJson(JsonWriter writer, decimal value, JsonSerializer serializer) =>
            writer.WriteValue($"{decimal.ToInt32(value * 100)}c");

        public override decimal ReadJson(JsonReader reader, Type type, decimal existingValue, bool hasExisting, JsonSerializer serializer) =>
            decimal.Parse(((string) reader.Value).TrimEnd('c'), InvariantCulture) / 100;
    }

    [Theory]
    [InlineData(TypeNameHandling.Objects, PreserveReferencesHandling.None)]
    [InlineData(TypeNameHandling.All, PreserveReferencesHandling.None)]
    [InlineData(TypeNameHandling.Auto, PreserveReferencesHandling.None)]
    [InlineData(TypeNameHandling.All, PreserveReferencesHandling.All)]
    [InlineData(TypeNameHandling.None, PreserveReferencesHandling.All)]
    public void MapWithMetadata(TypeNameHandling typeNameHandling, PreserveReferencesHandling preserveReferencesHandling)
    {
        var settings = new JsonSerializerSettings
        {
            TypeNameHandling = typeNameHandling,
            PreserveReferencesHandling = preserveReferencesHandling
        };
        settings.AddFSharpConverters();
        var map = MapModule.OfSeq([Tuple.Create("b", 1), Tuple.Create("a", 2)]);

        var json = JsonConvert.SerializeObject(map, settings);

        Assert.Equal(map, JsonConvert.DeserializeObject<FSharpMap<string, int>>(json, settings));
    }

    // earlier versions wrote the type name of a ReadOnlyDictionary, and then could not read it
    [Fact]
    public void MapWithReadOnlyDictionaryTypeName()
    {
        var settings = new JsonSerializerSettings
        {
            TypeNameHandling = TypeNameHandling.All
        };
        settings.AddFSharpConverters();
        var dictionary = new ReadOnlyDictionary<string, int>(
            new Dictionary<string, int>
            {
                {
                    "a", 1
                }
            });

        var json = JsonConvert.SerializeObject(dictionary, settings);

        Assert.Contains("ReadOnlyDictionary", json);
        Assert.Equal(
            MapModule.OfSeq([Tuple.Create("a", 1)]),
            JsonConvert.DeserializeObject<FSharpMap<string, int>>(json, settings));
    }

    // ReSharper disable once UnusedMember.Global
    void Converters(object target)
    {
        #region FSharpConvertersInstances

        var json = JsonConvert.SerializeObject(
            target,
            Formatting.Indented,
            FSharpConverters.Instances);

        var result = JsonConvert.DeserializeObject<Target>(
                         json,
                         FSharpConverters.Instances) ??
                     throw new ArgumentNullException("JsonConvert.DeserializeObject<Target>(json, FSharpConverters.Instances)");

        #endregion
    }

    class Target;

    [Fact]
    public void AddFSharpConverters()
    {
        #region AddFSharpConverters

        var settings = new JsonSerializerSettings();
        settings.AddFSharpConverters();

        #endregion
    }
}