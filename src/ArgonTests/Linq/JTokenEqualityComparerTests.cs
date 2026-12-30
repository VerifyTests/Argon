// Copyright (c) 2007 James Newton-King. All rights reserved.
// Use of this source code is governed by The MIT License,
// as found in the license.md file.

public class JTokenEqualityComparerTests : TestFixtureBase
{
    [Fact]
    public void MatchesAcrossNumericRepresentations()
    {
        var comparer = JToken.EqualityComparer;
        var intBacked = JToken.FromObject(-1);
        var longBacked = new JValue(-1L);

        Assert.True(comparer.Equals(intBacked, longBacked));
        Assert.Equal(comparer.GetHashCode(intBacked), comparer.GetHashCode(longBacked));
    }

    [Fact]
    public void CharAndStringHashConsistently()
    {
        var charValue = new JValue('a');
        var stringValue = new JValue("a");

        Assert.True(charValue.Equals(stringValue));

        var comparer = JToken.EqualityComparer;
        Assert.Equal(comparer.GetHashCode(charValue), comparer.GetHashCode(stringValue));

        var set = new HashSet<JToken>(comparer) {charValue};
        Assert.Contains(stringValue, set);
    }

    // equal bytes had the hash of the array instance
    [Fact]
    public void BytesHashConsistently()
    {
        var comparer = JToken.EqualityComparer;

        JToken Create(params byte[] bytes) =>
            new JObject
            {
                ["a"] = new JArray(new JValue(bytes))
            };

        Assert.True(comparer.Equals(Create(1, 2, 3), Create(1, 2, 3)));
        Assert.Equal(comparer.GetHashCode(Create(1, 2, 3)), comparer.GetHashCode(Create(1, 2, 3)));
        Assert.Equal(comparer.GetHashCode(Create()), comparer.GetHashCode(Create()));

        Assert.NotEqual(comparer.GetHashCode(Create(1, 2, 3)), comparer.GetHashCode(Create(3, 2, 1)));
        Assert.NotEqual(comparer.GetHashCode(Create(1, 2, 3)), comparer.GetHashCode(Create(1, 2, 3, 0)));

        var set = new HashSet<JToken>(comparer)
        {
            Create(1, 2, 3)
        };
        Assert.Contains(Create(1, 2, 3), set);
        Assert.DoesNotContain(Create(1, 2, 4), set);
    }

    // the hashes of the children were combined with xor, so their order did not matter and equal ones cancelled out
    [Theory]
    [InlineData("[1,2]", "[2,1]")]
    [InlineData("[1,1]", "[2,2]")]
    [InlineData("[1,1]", "[]")]
    [InlineData("[[1],[2]]", "[[1,2]]")]
    [InlineData("[1]", "[[1]]")]
    [InlineData("[]", "{}")]
    [InlineData("1", "-2")]
    [InlineData("""{"a":1,"b":2}""", """{"a":2,"b":1}""")]
    [InlineData("""{"a":1,"b":1}""", """{"a":2,"b":2}""")]
    [InlineData("""{"a":{"b":1}}""", """{"b":{"a":1}}""")]
    public void SimilarTokensHashDifferently(string json1, string json2)
    {
        var comparer = JToken.EqualityComparer;
        var token1 = JToken.Parse(json1);
        var token2 = JToken.Parse(json2);

        Assert.False(comparer.Equals(token1, token2));
        Assert.NotEqual(comparer.GetHashCode(token1), comparer.GetHashCode(token2));
    }

    [Fact]
    public void PropertyOrderDoesNotChangeHash()
    {
        var comparer = JToken.EqualityComparer;
        var token1 = JToken.Parse("""{"a":1,"b":[1,{"c":null,"d":"x"}]}""");
        var token2 = JToken.Parse("""{"b":[1,{"d":"x","c":null}],"a":1}""");

        Assert.True(comparer.Equals(token1, token2));
        Assert.Equal(comparer.GetHashCode(token1), comparer.GetHashCode(token2));
    }

    [Fact]
    public void ManyTokensRarelyShareHash()
    {
        var arrays = new HashSet<int>();
        var objects = new HashSet<int>();
        for (var x = 0; x < 100; x++)
        {
            for (var y = 0; y < 100; y++)
            {
                arrays.Add(new JArray(x, y).GetDeepHashCode());
                objects.Add(
                    new JObject
                    {
                        ["x"] = x,
                        ["y"] = y
                    }.GetDeepHashCode());
            }
        }

        // two of 10,000 random hashes are the same about once in 90 runs
        Assert.InRange(arrays.Count, 9_990, 10_000);
        Assert.InRange(objects.Count, 9_990, 10_000);
    }

    // large integers next to each other are the same double, which is what was hashed
    [Fact]
    public void LargeIntegersHashDifferently()
    {
        const long first = 1L << 62;
        var hashes = new HashSet<int>();
        for (var i = 0; i < 1000; i++)
        {
            hashes.Add(new JValue(first + i).GetHashCode());
        }

        Assert.Equal(1000, hashes.Count);
    }

    enum UnsignedEnum : ulong
    {
        Max = ulong.MaxValue
    }

    // the double was rounded in another way for BigInteger than for ulong, so equal values had different hashes
    [Fact]
    public void LargeIntegersHashConsistently()
    {
        static void AssertSame(params JValue[] values)
        {
            foreach (var value in values)
            {
                Assert.True(values[0].Equals(value));
                Assert.Equal(values[0].GetHashCode(), value.GetHashCode());
                Assert.Equal(values[0].GetDeepHashCode(), value.GetDeepHashCode());
            }
        }

        AssertSame(new(long.MaxValue), new((ulong) long.MaxValue), new((object) new BigInteger(long.MaxValue)));
        AssertSame(new(long.MinValue), new((object) new BigInteger(long.MinValue)));
        AssertSame(new(ulong.MaxValue), new((object) new BigInteger(ulong.MaxValue)), new((object) UnsignedEnum.Max));
        AssertSame(new(ulong.MaxValue - 1), new((object) new BigInteger(ulong.MaxValue - 1)));
        AssertSame(new(-1L), new((object) (sbyte) -1), new((object) BigInteger.MinusOne));
        AssertSame(new(1L), new((object) (byte) 1), new(1UL), new((object) DayOfWeek.Monday));
    }

    [Fact]
    public void CompareEmptyProperties()
    {
        var o1 = JObject.Parse("{}");
        o1.Add(new JProperty("hi"));

        var o2 = JObject.Parse("{}");
        o2.Add(new JProperty("hi"));

        var c = new JTokenEqualityComparer();
        Assert.True(c.Equals(o1, o2));

        o1["hi"] = 10;
        Assert.False(c.Equals(o1, o2));
    }

    [Fact]
    public void JValueDictionary()
    {
        var dic = new Dictionary<JToken, int>(JToken.EqualityComparer);
        var v11 = new JValue(1);
        var v12 = new JValue(1);

        dic[v11] = 1;
        dic[v12] += 1;
        Assert.Equal(2, dic[v11]);
    }

    [Fact]
    public void JArrayDictionary()
    {
        var dic = new Dictionary<JToken, int>(JToken.EqualityComparer);
        var v11 = new JArray();
        var v12 = new JArray();

        dic[v11] = 1;
        dic[v12] += 1;
        Assert.Equal(2, dic[v11]);
    }

    [Fact]
    public void JObjectDictionary()
    {
        var dic = new Dictionary<JToken, int>(JToken.EqualityComparer);
        var v11 = new JObject {{"Test", new JValue(1)}, {"Test1", new JValue(1)}};
        var v12 = new JObject {{"Test", new JValue(1)}, {"Test1", new JValue(1)}};

        dic[v11] = 1;
        dic[v12] += 1;
        Assert.Equal(2, dic[v11]);
    }
}