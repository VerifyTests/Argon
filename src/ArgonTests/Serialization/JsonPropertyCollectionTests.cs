// Copyright (c) 2007 James Newton-King. All rights reserved.
// Use of this source code is governed by The MIT License,
// as found in the license.md file.

using TestObjects;

public class JsonPropertyCollectionTests : TestFixtureBase
{
    [Fact]
    public void AddPropertyIncludesPrivateImplementations()
    {
        var value = new PrivateImplementationBClass
        {
            OverriddenProperty = "OverriddenProperty",
            PropertyA = "PropertyA",
            PropertyB = "PropertyB"
        };

        var resolver = new DefaultContractResolver();
        var contract = (JsonObjectContract) resolver.ResolveContract(value.GetType());

        Assert.Equal(3, contract.Properties.Count);
        Assert.True(contract.Properties.Contains("OverriddenProperty"), "Contract is missing property 'OverriddenProperty'");
        Assert.True(contract.Properties.Contains("PropertyA"), "Contract is missing property 'PropertyA'");
        Assert.True(contract.Properties.Contains("PropertyB"), "Contract is missing property 'PropertyB'");
    }

    static JsonProperty Property(string name) =>
        new(typeof(string), typeof(object))
        {
            PropertyName = name
        };

    static JsonPropertyCollection Collection(params string[] names)
    {
        var collection = new JsonPropertyCollection(typeof(object));
        foreach (var name in names)
        {
            collection.Add(Property(name));
        }

        return collection;
    }

    // enough of them that the names are looked up and not searched for
    static JsonPropertyCollection ManyProperties() =>
        Collection(Enumerable.Range(0, 50).Select(_ => "Name" + _).ToArray());

    [Fact]
    public void ClosestMatchIgnoresCase()
    {
        var collection = ManyProperties();

        for (var i = 0; i < 50; i++)
        {
            Assert.Same(collection[i], collection.GetClosestMatchProperty("Name" + i));
            Assert.Same(collection[i], collection.GetClosestMatchProperty("name" + i));
            Assert.Same(collection[i], collection.GetClosestMatchProperty("NAME" + i));
        }

        Assert.Null(collection.GetClosestMatchProperty("name50"));
        Assert.Null(collection.GetClosestMatchProperty(""));
    }

    [Fact]
    public void ClosestMatchPrefersTheExactNameThenTheFirst()
    {
        var collection = ManyProperties();
        collection.Add(Property("value"));
        collection.Add(Property("Value"));
        collection.Add(Property("VALUE"));

        Assert.Equal("value", collection.GetClosestMatchProperty("value").PropertyName);
        Assert.Equal("Value", collection.GetClosestMatchProperty("Value").PropertyName);
        Assert.Equal("VALUE", collection.GetClosestMatchProperty("VALUE").PropertyName);
        Assert.Equal("value", collection.GetClosestMatchProperty("vaLUE").PropertyName);
    }

    // a contract can be changed after it was used
    [Fact]
    public void ClosestMatchAfterTheCollectionChanged()
    {
        var collection = ManyProperties();
        Assert.Null(collection.GetClosestMatchProperty("added"));

        var added = Property("Added");
        collection.Add(added);
        Assert.Same(added, collection.GetClosestMatchProperty("added"));

        var inserted = Property("ADDED");
        collection.Insert(0, inserted);
        Assert.Same(inserted, collection.GetClosestMatchProperty("added"));

        collection.Remove("ADDED");
        Assert.Same(added, collection.GetClosestMatchProperty("added"));

        var replaced = Property("Replaced");
        collection[collection.IndexOf(added)] = replaced;
        Assert.Null(collection.GetClosestMatchProperty("added"));
        Assert.Same(replaced, collection.GetClosestMatchProperty("replaced"));

        collection.Clear();
        Assert.Null(collection.GetClosestMatchProperty("replaced"));
        Assert.Null(collection.GetClosestMatchProperty("name1"));
    }

    [Fact]
    public void ClosestMatchAfterAPropertyIsRenamed()
    {
        var collection = ManyProperties();
        Assert.Same(collection[10], collection.GetClosestMatchProperty("name10"));

        collection[10].PropertyName = "Renamed";
        Assert.Same(collection[10], collection.GetClosestMatchProperty("renamed"));
        Assert.Null(collection.GetClosestMatchProperty("name10"));

        // it is now the first with this name
        collection[5].PropertyName = "RENAMED";
        Assert.Same(collection[5], collection.GetClosestMatchProperty("renamed"));

        collection[5].PropertyName = null;
        Assert.Same(collection[10], collection.GetClosestMatchProperty("renamed"));
        Assert.Null(collection.GetClosestMatchProperty("name5"));
    }

    [Fact]
    public void ClosestMatchAfterASharedPropertyIsRenamed()
    {
        var first = ManyProperties();
        var second = ManyProperties();
        var shared = Property("Shared");
        first.Add(shared);
        second.Add(shared);
        Assert.Same(shared, first.GetClosestMatchProperty("shared"));
        Assert.Same(shared, second.GetClosestMatchProperty("shared"));

        shared.PropertyName = "Renamed";
        Assert.Same(shared, first.GetClosestMatchProperty("renamed"));
        Assert.Same(shared, second.GetClosestMatchProperty("renamed"));
        Assert.Null(first.GetClosestMatchProperty("shared"));
        Assert.Null(second.GetClosestMatchProperty("shared"));
    }

    // enough of them that the names are looked up and not searched for
    class ManyMembers
    {
        public int First { get; set; }
        public int Second { get; set; }
        public int Third { get; set; }
        public int Fourth { get; set; }
        public int Fifth { get; set; }
        public int Sixth { get; set; }
        public int Seventh { get; set; }
        public int Eighth { get; set; }
        public int Ninth { get; set; }
        public int Tenth { get; set; }
        public int Eleventh { get; set; }
        public int Twelfth { get; set; }
        public int Thirteenth { get; set; }
        public int Fourteenth { get; set; }
        public int Fifteenth { get; set; }
        public int Sixteenth { get; set; }
        public int Seventeenth { get; set; }
        public int Eighteenth { get; set; }
        public int Nineteenth { get; set; }
        public int Twentieth { get; set; }
    }

    [Fact]
    public void RenameAfterTheContractWasUsed()
    {
        var resolver = new DefaultContractResolver();
        var settings = new JsonSerializerSettings
        {
            ContractResolver = resolver
        };
        Assert.Equal(1, JsonConvert.DeserializeObject<ManyMembers>("""{"tenth":1}""", settings).Tenth);

        var contract = (JsonObjectContract) resolver.ResolveContract(typeof(ManyMembers));
        contract.Properties["Tenth"].PropertyName = "Last";

        Assert.Equal(2, JsonConvert.DeserializeObject<ManyMembers>("""{"last":2}""", settings).Tenth);
        Assert.Equal(0, JsonConvert.DeserializeObject<ManyMembers>("""{"tenth":3}""", settings).Tenth);
    }

    // the first use of a contract can be by many threads at once
    [Fact]
    public void ClosestMatchFromManyThreads()
    {
        for (var i = 0; i < 50; i++)
        {
            var collection = ManyProperties();
            Parallel.For(
                0,
                200,
                index =>
                {
                    Assert.Same(collection[index % 50], collection.GetClosestMatchProperty("name" + index % 50));
                    Assert.Null(collection.GetClosestMatchProperty("missing" + index));
                });
        }
    }
}