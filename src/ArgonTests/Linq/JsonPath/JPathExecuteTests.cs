// Copyright (c) 2007 James Newton-King. All rights reserved.
// Use of this source code is governed by The MIT License,
// as found in the license.md file.

using Formatting = Argon.Formatting;
using TestCaseSource = Xunit.MemberDataAttribute;
// ReSharper disable PossibleMultipleEnumeration
// ReSharper disable UnusedVariable
// ReSharper disable RedundantAssignment

public class JPathExecuteTests : TestFixtureBase
{
    // FieldMultipleFilter threw for ErrorWhenNoMatch unconditionally (missing else), so
    // $['a','b'] errored even when the properties existed.
    [Fact]
    public void SelectTokensMultipleExistingFieldsDoesNotError()
    {
        var o = JObject.Parse("""{"a":1,"b":2}""");

        var values = o.SelectTokens("$['a','b']", errorWhenNoMatch: true)
            .Select(_ => (int) _)
            .ToList();

        Assert.Equal(new[] {1, 2}, values);
    }

    [Fact]
    public void SelectTokensMultipleWithMissingFieldStillErrors()
    {
        var o = JObject.Parse("""{"a":1}""");

        Assert.Throws<JsonException>(() =>
            o.SelectTokens("$['a','missing']", errorWhenNoMatch: true).ToList());
    }

    // filter numeric literals were only terminated by space or ')', so && / || directly
    // after a number failed to parse.
    [Fact]
    public void FilterWithNoSpacesAroundLogicalAnd()
    {
        var a = JArray.Parse("""[{"a":1,"b":2},{"a":1,"b":9}]""");

        var matches = a.SelectTokens("$[?(@.a==1&&@.b==2)]").ToList();

        Assert.Single(matches);
        Assert.Equal(2, (int) matches[0]["b"]);
    }

    [Fact]
    public void FilterWithNoSpacesAroundLogicalOr()
    {
        var a = JArray.Parse("""[{"a":1},{"a":5},{"a":9}]""");

        var matches = a.SelectTokens("$[?(@.a==1||@.a==5)]").ToList();

        Assert.Equal(2, matches.Count);
    }

    // GetTokenIndex had no negative-index guard, so $[-1] crashed with
    // ArgumentOutOfRangeException instead of returning null / throwing JsonException.
    [Fact]
    public void NegativeArrayIndexReturnsNull()
    {
        var a = new JArray(1, 2, 3);

        Assert.Null(a.SelectToken("$[-1]"));
    }

    [Fact]
    public void NegativeArrayIndexWithErrorThrowsJsonException()
    {
        var a = new JArray(1, 2, 3);

        Assert.Throws<JsonException>(() => a.SelectToken("$[-1]", errorWhenNoMatch: true));
    }

    [Fact]
    public void AndBindsTighterThanOr()
    {
        var array = JArray.Parse("""[{"b":1,"c":1},{"a":1,"b":1},{"c":1}]""");

        // '&&' binds tighter than '||': "(a && b) || c" matches all three items
        var result = array.SelectTokens("$[?(@.a && @.b || @.c)]").ToList();
        Assert.Equal(3, result.Count);

        // the logically identical "c || (a && b)" must select the same set regardless of order
        var reordered = array.SelectTokens("$[?(@.c || @.a && @.b)]").ToList();
        Assert.Equal(3, reordered.Count);
    }

    [Fact]
    public void GreaterThanIssue1518()
    {
        var statusJson = """{"usingmem": "214376"}"""; //214,376
        var jObj = JObject.Parse(statusJson);

        var aa = jObj.SelectToken("$..[?(@.usingmem>10)]"); //found,10
        Assert.Equal(jObj, aa);

        var bb = jObj.SelectToken("$..[?(@.usingmem>27000)]"); //null, 27,000
        Assert.Equal(jObj, bb);

        var cc = jObj.SelectToken("$..[?(@.usingmem>21437)]"); //found, 21,437
        Assert.Equal(jObj, cc);

        var dd = jObj.SelectToken("$..[?(@.usingmem>21438)]"); //null,21,438
        Assert.Equal(jObj, dd);
    }

    [Fact]
    public void BacktrackingRegex_SingleMatch_TimeoutRespected()
    {
        const string RegexBacktrackingPattern = "(?<a>(.*?))[|].*(?<b>(.*?))[|].*(?<c>(.*?))[|].*(?<d>[1-3])[|].*(?<e>(.*?))[|].*[|].*[|].*(?<f>(.*?))[|].*[|].*(?<g>(.*?))[|].*(?<h>(.*))";

        var regexBacktrackingData = new JArray
        {
            new JObject(
                new JProperty("b", @"15/04/2020 8:18:03 PM|1|System.String[]|3|Libero eligendi magnam ut inventore.. Quaerat et sit voluptatibus repellendus blanditiis aliquam ut.. Quidem qui ut sint in ex et tempore.|||.\iste.cpp||46018|-1"))
        };

        var settings = new JsonSelectSettings
        {
            RegexMatchTimeout = TimeSpan.FromSeconds(0.01)
        };
        Assert.Throws<RegexMatchTimeoutException>(() => regexBacktrackingData
            .SelectTokens(
                $"[?(@.b =~ /{RegexBacktrackingPattern}/)]",
                settings)
            .ToArray());
    }

    [Fact]
    public void GreaterThanWithIntegerParameterAndStringValue()
    {
        var json = """
            {
              "persons": [
                {
                  "name"  : "John",
                  "age": "26"
                },
                {
                  "name"  : "Jane",
                  "age": "2"
                }
              ]
            }
            """;

        var models = JObject.Parse(json);

        var results = models.SelectTokens("$.persons[?(@.age > 3)]").ToList();

        Assert.Single(results);
    }

    [Fact]
    public void GreaterThanWithStringParameterAndIntegerValue()
    {
        var json = """
            {
              "persons": [
                {
                  "name"  : "John",
                  "age": 26
                },
                {
                  "name"  : "Jane",
                  "age": 2
                }
              ]
            }
            """;

        var models = JObject.Parse(json);

        var results = models.SelectTokens("$.persons[?(@.age > '3')]").ToList();

        Assert.Single(results);
    }

    [Fact]
    public void RecursiveWildcard()
    {
        var json = """
            {
                "a": [
                    {
                        "id": 1
                    }
                ],
                "b": [
                    {
                        "id": 2
                    },
                    {
                        "id": 3,
                        "c": {
                            "id": 4
                        }
                    }
                ],
                "d": [
                    {
                        "id": 5
                    }
                ]
            }
            """;

        var models = JObject.Parse(json);

        var results = models.SelectTokens("$.b..*.id").ToList();

        Assert.Equal(3, results.Count);
        Assert.Equal(2, (int) results[0]);
        Assert.Equal(3, (int) results[1]);
        Assert.Equal(4, (int) results[2]);
    }

    [Fact]
    public void ScanFilter()
    {
        var json = """
            {
              "elements": [
                {
                  "id": "A",
                  "children": [
                    {
                      "id": "AA",
                      "children": [
                        {
                          "id": "AAA"
                        },
                        {
                          "id": "AAB"
                        }
                      ]
                    },
                    {
                      "id": "AB"
                    }
                  ]
                },
                {
                  "id": "B",
                  "children": []
                }
              ]
            }
            """;

        var models = JObject.Parse(json);

        var results = models.SelectTokens("$.elements..[?(@.id=='AAA')]").ToList();

        Assert.Single(results);
        Assert.Equal(models["elements"][0]["children"][0]["children"][0], results[0]);
    }

    [Fact]
    public void FilterTrue()
    {
        var json = """
            {
              "elements": [
                {
                  "id": "A",
                  "children": [
                    {
                      "id": "AA",
                      "children": [
                        {
                          "id": "AAA"
                        },
                        {
                          "id": "AAB"
                        }
                      ]
                    },
                    {
                      "id": "AB"
                    }
                  ]
                },
                {
                  "id": "B",
                  "children": []
                }
              ]
            }
            """;

        var models = JObject.Parse(json);

        var results = models.SelectTokens("$.elements[?(true)]").ToList();

        Assert.Equal(2, results.Count);
        Assert.Equal(results[0], models["elements"][0]);
        Assert.Equal(results[1], models["elements"][1]);
    }

    [Fact]
    public void ScanFilterTrue()
    {
        var json = """
            {
              "elements": [
                {
                  "id": "A",
                  "children": [
                    {
                      "id": "AA",
                      "children": [
                        {
                          "id": "AAA"
                        },
                        {
                          "id": "AAB"
                        }
                      ]
                    },
                    {
                      "id": "AB"
                    }
                  ]
                },
                {
                  "id": "B",
                  "children": []
                }
              ]
            }
            """;

        var models = JObject.Parse(json);

        var results = models.SelectTokens("$.elements..[?(true)]").ToList();

        Assert.Equal(25, results.Count);
    }

    [Fact]
    public void ScanQuoted()
    {
        var json = """
            {
                "Node1": {
                    "Child1": {
                        "Name": "IsMe",
                        "TargetNode": {
                            "Prop1": "Val1",
                            "Prop2": "Val2"
                        }
                    },
                    "My.Child.Node": {
                        "TargetNode": {
                            "Prop1": "Val1",
                            "Prop2": "Val2"
                        }
                    }
                },
                "Node2": {
                    "TargetNode": {
                        "Prop1": "Val1",
                        "Prop2": "Val2"
                    }
                }
            }
            """;

        var models = JObject.Parse(json);

        var result = models.SelectTokens("$..['My.Child.Node']").Count();
        Assert.Equal(1, result);

        result = models.SelectTokens("..['My.Child.Node']").Count();
        Assert.Equal(1, result);
    }

    [Fact]
    public void ScanMultipleQuoted()
    {
        var json = """
            {
                "Node1": {
                    "Child1": {
                        "Name": "IsMe",
                        "TargetNode": {
                            "Prop1": "Val1",
                            "Prop2": "Val2"
                        }
                    },
                    "My.Child.Node": {
                        "TargetNode": {
                            "Prop1": "Val3",
                            "Prop2": "Val4"
                        }
                    }
                },
                "Node2": {
                    "TargetNode": {
                        "Prop1": "Val5",
                        "Prop2": "Val6"
                    }
                }
            }
            """;

        var models = JObject.Parse(json);

        var results = models.SelectTokens("$..['My.Child.Node','Prop1','Prop2']").ToList();
        Assert.Equal("Val1", (string) results[0]);
        Assert.Equal("Val2", (string) results[1]);
        Assert.Equal(JTokenType.Object, results[2].Type);
        Assert.Equal("Val3", (string) results[3]);
        Assert.Equal("Val4", (string) results[4]);
        Assert.Equal("Val5", (string) results[5]);
        Assert.Equal("Val6", (string) results[6]);
    }

    [Fact]
    public void ParseWithEmptyArrayContent()
    {
        var json = """
            {
                'controls': [
                    {
                        'messages': {
                            'addSuggestion': {
                                'en-US': 'Add'
                            }
                        }
                    },
                    {
                        'header': {
                            'controls': []
                        },
                        'controls': [
                            {
                                'controls': [
                                    {
                                        'defaultCaption': {
                                            'en-US': 'Sort by'
                                        },
                                        'sortOptions': [
                                            {
                                                'label': {
                                                    'en-US': 'Name'
                                                }
                                            }
                                        ]
                                    }
                                ]
                            }
                        ]
                    }
                ]
            }
            """;
        var jToken = JObject.Parse(json);
        var tokens = jToken.SelectTokens("$..en-US").ToList();

        Assert.Equal(3, tokens.Count);
        Assert.Equal("Add", (string) tokens[0]);
        Assert.Equal("Sort by", (string) tokens[1]);
        Assert.Equal("Name", (string) tokens[2]);
    }

    [Fact]
    public void SelectTokenAfterEmptyContainer()
    {
        var json = """
            {
                'cont': [],
                'test': 'no one will find me'
            }
            """;

        var o = JObject.Parse(json);

        var results = o.SelectTokens("$..test").ToList();

        Assert.Single(results);
        Assert.Equal("no one will find me", (string) results[0]);
    }

    [Fact]
    public void EvaluatePropertyWithRequired()
    {
        var json = "{\"bookId\":\"1000\"}";
        var o = JObject.Parse(json);

        var bookId = (string) o.SelectToken("bookId", true);

        Assert.Equal("1000", bookId);
    }

    [Fact]
    public void EvaluateEmptyPropertyIndexer()
    {
        var o = new JObject(
            new JProperty("", 1));

        var token = o.SelectToken("['']");
        Assert.Equal(1, (int) token);
    }

    [Fact]
    public void EvaluateEmptyString()
    {
        var o = new JObject(
            new JProperty("Blah", 1));

        var token = o.SelectToken("");
        Assert.Equal(o, token);

        token = o.SelectToken("['']");
        Assert.Null(token);
    }

    [Fact]
    public void EvaluateEmptyStringWithMatchingEmptyProperty()
    {
        var o = new JObject(
            new JProperty(" ", 1));

        var token = o.SelectToken("[' ']");
        Assert.Equal(1, (int) token);
    }

    [Fact]
    public void EvaluateWhitespaceString()
    {
        var o = new JObject(
            new JProperty("Blah", 1));

        var token = o.SelectToken(" ");
        Assert.Equal(o, token);
    }

    [Fact]
    public void EvaluateDollarString()
    {
        var o = new JObject(
            new JProperty("Blah", 1));

        var token = o.SelectToken("$");
        Assert.Equal(o, token);
    }

    [Fact]
    public void EvaluateDollarTypeString()
    {
        var o = new JObject(
            new JProperty("$values", new JArray(1, 2, 3)));

        var token = o.SelectToken("$values[1]");
        Assert.Equal(2, (int) token);
    }

    [Fact]
    public void EvaluateSingleProperty()
    {
        var o = new JObject(
            new JProperty("Blah", 1));

        var token = o.SelectToken("Blah");
        Assert.NotNull(token);
        Assert.Equal(JTokenType.Integer, token.Type);
        Assert.Equal(1, (int) token);
    }

    [Fact]
    public void EvaluateWildcardProperty()
    {
        var o = new JObject(
            new JProperty("Blah", 1),
            new JProperty("Blah2", 2));

        var tokens = o.SelectTokens("$.*").ToList();
        Assert.NotNull(tokens);
        Assert.Equal(2, tokens.Count);
        Assert.Equal(1, (int) tokens[0]);
        Assert.Equal(2, (int) tokens[1]);
    }

    [Fact]
    public void QuoteName()
    {
        var o = new JObject(
            new JProperty("Blah", 1));

        var token = o.SelectToken("['Blah']");
        Assert.NotNull(token);
        Assert.Equal(JTokenType.Integer, token.Type);
        Assert.Equal(1, (int) token);
    }

    [Fact]
    public void EvaluateMissingProperty()
    {
        var o = new JObject(
            new JProperty("Blah", 1));

        var token = o.SelectToken("Missing[1]");
        Assert.Null(token);
    }

    [Fact]
    public void EvaluateIndexerOnObject()
    {
        var o = new JObject(
            new JProperty("Blah", 1));

        var token = o.SelectToken("[1]");
        Assert.Null(token);
    }

    [Fact]
    public void EvaluateIndexerOnObjectWithError()
    {
        var o = new JObject(
            new JProperty("Blah", 1));

        var exception = Assert.Throws<JsonException>(() => o.SelectToken("[1]", true));
        Assert.Equal("Index 1 not valid on JObject.", exception.Message);
    }

    [Fact]
    public void EvaluateWildcardIndexOnObjectWithError()
    {
        var o = new JObject(
            new JProperty("Blah", 1));

        var exception = Assert.Throws<JsonException>(() => o.SelectToken("[*]", true));
        Assert.Equal("Index * not valid on JObject.", exception.Message);
    }

    [Fact]
    public void EvaluateSliceOnObjectWithError()
    {
        var o = new JObject(
            new JProperty("Blah", 1));

        var exception = Assert.Throws<JsonException>(() => o.SelectToken("[:]", true));
        Assert.Equal("Array slice is not valid on JObject.", exception.Message);
    }

    [Fact]
    public void EvaluatePropertyOnArray()
    {
        var a = new JArray(1, 2, 3, 4, 5);

        var token = a.SelectToken("BlahBlah");
        Assert.Null(token);
    }

    [Fact]
    public void EvaluateMultipleResultsError()
    {
        var a = new JArray(1, 2, 3, 4, 5);

        var exception = Assert.Throws<JsonException>(() => a.SelectToken("[0, 1]"));
        Assert.Equal("Path returned multiple tokens.", exception.Message);
    }

    [Fact]
    public void EvaluatePropertyOnArrayWithError()
    {
        var a = new JArray(1, 2, 3, 4, 5);

        var exception = Assert.Throws<JsonException>(() => a.SelectToken("BlahBlah", true));
        Assert.Equal("Property 'BlahBlah' not valid on JArray.", exception.Message);
    }

    [Fact]
    public void EvaluateNoResultsWithMultipleArrayIndexes()
    {
        var a = new JArray(1, 2, 3, 4, 5);

        var exception = Assert.Throws<JsonException>(() => a.SelectToken("[9,10]", true));
        Assert.Equal("Index 9 outside the bounds of JArray.", exception.Message);
    }

    [Fact]
    public void EvaluateMissingPropertyWithError()
    {
        var o = new JObject(
            new JProperty("Blah", 1));

        var exception = Assert.Throws<JsonException>(() => o.SelectToken("Missing", true));
        Assert.Equal("Property 'Missing' does not exist on JObject.", exception.Message);
    }

    [Fact]
    public void EvaluatePropertyWithoutError()
    {
        var o = new JObject(
            new JProperty("Blah", 1));

        var v = (JValue) o.SelectToken("Blah", true);
        Assert.Equal(1, v.Value);
    }

    [Fact]
    public void EvaluateMissingPropertyIndexWithError()
    {
        var o = new JObject(
            new JProperty("Blah", 1));

        var exception = Assert.Throws<JsonException>(() => o.SelectToken("['Missing','Missing2']", true));
        Assert.Equal("Property 'Missing' does not exist on JObject.", exception.Message);
    }

    [Fact]
    public void EvaluateMultiPropertyIndexOnArrayWithError()
    {
        var a = new JArray(1, 2, 3, 4, 5);

        var exception = Assert.Throws<JsonException>(() => a.SelectToken("['Missing','Missing2']", true));
        Assert.Equal("Properties 'Missing', 'Missing2' not valid on JArray.", exception.Message);
    }

    [Fact]
    public void EvaluateArraySliceWithError()
    {
        var a = new JArray(1, 2, 3, 4, 5);

        var exception = Assert.Throws<JsonException>(() => a.SelectToken("[99:]", true));
        Assert.Equal("Array slice of 99 to * returned no results.", exception.Message);

        var exception1 = Assert.Throws<JsonException>(() => a.SelectToken("[1:-19]", true));
        Assert.Equal("Array slice of 1 to -19 returned no results.", exception1.Message);

        var exception2 = Assert.Throws<JsonException>(() => a.SelectToken("[:-19]", true));
        Assert.Equal("Array slice of * to -19 returned no results.", exception2.Message);

        a = [];

        var exception3 = Assert.Throws<JsonException>(() => a.SelectToken("[:]", true));
        Assert.Equal("Array slice of * to * returned no results.", exception3.Message);
    }

    [Fact]
    public void EvaluateOutOfBoundsIndex()
    {
        var a = new JArray(1, 2, 3, 4, 5);

        var token = a.SelectToken("[1000].Ha");
        Assert.Null(token);
    }

    [Fact]
    public void EvaluateArrayOutOfBoundsIndexWithError()
    {
        var a = new JArray(1, 2, 3, 4, 5);

        var exception = Assert.Throws<JsonException>(() => a.SelectToken("[1000].Ha", true));
        Assert.Equal("Index 1000 outside the bounds of JArray.", exception.Message);
    }

    [Fact]
    public void EvaluateArray()
    {
        var a = new JArray(1, 2, 3, 4);

        var token = a.SelectToken("[1]");
        Assert.NotNull(token);
        Assert.Equal(JTokenType.Integer, token.Type);
        Assert.Equal(2, (int) token);
    }

    [Fact]
    public void EvaluateArraySlice()
    {
        var a = new JArray(1, 2, 3, 4, 5, 6, 7, 8, 9);

        var tokens = a.SelectTokens("[-3:]").ToList();
        Assert.Equal(3, tokens.Count);
        Assert.Equal(7, (int) tokens[0]);
        Assert.Equal(8, (int) tokens[1]);
        Assert.Equal(9, (int) tokens[2]);

        tokens = a.SelectTokens("[-1:-2:-1]").ToList();
        Assert.Single(tokens);
        Assert.Equal(9, (int) tokens[0]);

        tokens = a.SelectTokens("[-2:-1]").ToList();
        Assert.Single(tokens);
        Assert.Equal(8, (int) tokens[0]);

        tokens = a.SelectTokens("[1:1]").ToList();
        Assert.Empty(tokens);

        tokens = a.SelectTokens("[1:2]").ToList();
        Assert.Single(tokens);
        Assert.Equal(2, (int) tokens[0]);

        tokens = a.SelectTokens("[::-1]").ToList();
        Assert.Equal(9, tokens.Count);
        Assert.Equal(9, (int) tokens[0]);
        Assert.Equal(8, (int) tokens[1]);
        Assert.Equal(7, (int) tokens[2]);
        Assert.Equal(6, (int) tokens[3]);
        Assert.Equal(5, (int) tokens[4]);
        Assert.Equal(4, (int) tokens[5]);
        Assert.Equal(3, (int) tokens[6]);
        Assert.Equal(2, (int) tokens[7]);
        Assert.Equal(1, (int) tokens[8]);

        tokens = a.SelectTokens("[::-2]").ToList();
        Assert.Equal(5, tokens.Count);
        Assert.Equal(9, (int) tokens[0]);
        Assert.Equal(7, (int) tokens[1]);
        Assert.Equal(5, (int) tokens[2]);
        Assert.Equal(3, (int) tokens[3]);
        Assert.Equal(1, (int) tokens[4]);
    }

    [Fact]
    public void EvaluateWildcardArray()
    {
        var a = new JArray(1, 2, 3, 4);

        var tokens = a.SelectTokens("[*]").ToList();
        Assert.NotNull(tokens);
        Assert.Equal(4, tokens.Count);
        Assert.Equal(1, (int) tokens[0]);
        Assert.Equal(2, (int) tokens[1]);
        Assert.Equal(3, (int) tokens[2]);
        Assert.Equal(4, (int) tokens[3]);
    }

    [Fact]
    public void EvaluateArrayMultipleIndexes()
    {
        var a = new JArray(1, 2, 3, 4);

        var tokens = a.SelectTokens("[1,2,0]").ToList();
        Assert.Equal(3, tokens.Count);
        Assert.Equal(2, (int) tokens.ElementAt(0));
        Assert.Equal(3, (int) tokens.ElementAt(1));
        Assert.Equal(1, (int) tokens.ElementAt(2));
    }

    [Fact]
    public void EvaluateScan()
    {
        var o1 = new JObject {{"Name", 1}};
        var o2 = new JObject {{"Name", 2}};
        var a = new JArray(o1, o2);

        var tokens = a.SelectTokens("$..Name").ToList();
        Assert.NotNull(tokens);
        Assert.Equal(2, tokens.Count);
        Assert.Equal(1, (int) tokens[0]);
        Assert.Equal(2, (int) tokens[1]);
    }

    [Fact]
    public void EvaluateWildcardScan()
    {
        var o1 = new JObject {{"Name", 1}};
        var o2 = new JObject {{"Name", 2}};
        var a = new JArray(o1, o2);

        var tokens = a.SelectTokens("$..*").ToList();
        Assert.NotNull(tokens);
        Assert.Equal(5, tokens.Count);
        Assert.True(JToken.DeepEquals(a, tokens[0]));
        Assert.True(JToken.DeepEquals(o1, tokens[1]));
        Assert.Equal(1, (int) tokens[2]);
        Assert.True(JToken.DeepEquals(o2, tokens[3]));
        Assert.Equal(2, (int) tokens[4]);
    }

    [Fact]
    public void EvaluateScanNestResults()
    {
        var o1 = new JObject {{"Name", 1}};
        var o2 = new JObject {{"Name", 2}};
        var o3 = new JObject {{"Name", new JObject {{"Name", new JArray(3)}}}};
        var a = new JArray(o1, o2, o3);

        var tokens = a.SelectTokens("$..Name").ToList();
        Assert.NotNull(tokens);
        Assert.Equal(4, tokens.Count);
        Assert.Equal(1, (int) tokens[0]);
        Assert.Equal(2, (int) tokens[1]);
        Assert.True(JToken.DeepEquals(new JObject {{"Name", new JArray(3)}}, tokens[2]));
        Assert.True(JToken.DeepEquals(new JArray(3), tokens[3]));
    }

    [Fact]
    public void EvaluateWildcardScanNestResults()
    {
        var o1 = new JObject {{"Name", 1}};
        var o2 = new JObject {{"Name", 2}};
        var o3 = new JObject {{"Name", new JObject {{"Name", new JArray(3)}}}};
        var a = new JArray(o1, o2, o3);

        var tokens = a.SelectTokens("$..*").ToList();
        Assert.NotNull(tokens);
        Assert.Equal(9, tokens.Count);

        Assert.True(JToken.DeepEquals(a, tokens[0]));
        Assert.True(JToken.DeepEquals(o1, tokens[1]));
        Assert.Equal(1, (int) tokens[2]);
        Assert.True(JToken.DeepEquals(o2, tokens[3]));
        Assert.Equal(2, (int) tokens[4]);
        Assert.True(JToken.DeepEquals(o3, tokens[5]));
        Assert.True(JToken.DeepEquals(new JObject {{"Name", new JArray(3)}}, tokens[6]));
        Assert.True(JToken.DeepEquals(new JArray(3), tokens[7]));
        Assert.Equal(3, (int) tokens[8]);
    }

    [Fact]
    public void EvaluateSinglePropertyReturningArray()
    {
        var o = new JObject(
            new JProperty("Blah", new[] {1, 2, 3}));

        var token = o.SelectToken("Blah");
        Assert.NotNull(token);
        Assert.Equal(JTokenType.Array, token.Type);

        token = o.SelectToken("Blah[2]");
        Assert.Equal(JTokenType.Integer, token.Type);
        Assert.Equal(3, (int) token);
    }

    [Fact]
    public void EvaluateLastSingleCharacterProperty()
    {
        var o2 = JObject.Parse("{'People':[{'N':'Jeff'}]}");
        var a2 = (string) o2.SelectToken("People[0].N");

        Assert.Equal("Jeff", a2);
    }

    [Fact]
    public void ExistsQuery()
    {
        var a = new JArray(new JObject(new JProperty("hi", "ho")), new JObject(new JProperty("hi2", "ha")));

        var tokens = a.SelectTokens("[ ?( @.hi ) ]").ToList();
        Assert.NotNull(tokens);
        Assert.Single(tokens);
        Assert.True(JToken.DeepEquals(new JObject(new JProperty("hi", "ho")), tokens[0]));
    }

    [Fact]
    public void EqualsQuery()
    {
        var a = new JArray(
            new JObject(new JProperty("hi", "ho")),
            new JObject(new JProperty("hi", "ha")));

        var tokens = a.SelectTokens("[ ?( @.['hi'] == 'ha' ) ]").ToList();
        Assert.NotNull(tokens);
        Assert.Single(tokens);
        Assert.True(JToken.DeepEquals(new JObject(new JProperty("hi", "ha")), tokens[0]));
    }

    [Fact]
    public void NotEqualsQuery()
    {
        var a = new JArray(
            new JArray(new JObject(new JProperty("hi", "ho"))),
            new JArray(new JObject(new JProperty("hi", "ha"))));

        var tokens = a.SelectTokens("[ ?( @..hi <> 'ha' ) ]").ToList();
        Assert.NotNull(tokens);
        Assert.Single(tokens);
        Assert.True(JToken.DeepEquals(new JArray(new JObject(new JProperty("hi", "ho"))), tokens[0]));
    }

    [Fact]
    public void NoPathQuery()
    {
        var a = new JArray(1, 2, 3);

        var tokens = a.SelectTokens("[ ?( @ > 1 ) ]").ToList();
        Assert.NotNull(tokens);
        Assert.Equal(2, tokens.Count);
        Assert.Equal(2, (int) tokens[0]);
        Assert.Equal(3, (int) tokens[1]);
    }

    [Fact]
    public void MultipleQueries()
    {
        var a = new JArray(1, 2, 3, 4, 5, 6, 7, 8, 9);

        // json path does item based evaluation - http://www.sitepen.com/blog/2008/03/17/jsonpath-support/
        // first query resolves array to ints
        // int has no children to query
        var tokens = a.SelectTokens("[?(@ <> 1)][?(@ <> 4)][?(@ < 7)]").ToList();
        Assert.NotNull(tokens);
        Assert.Empty(tokens);
    }

    [Fact]
    public void GreaterQuery()
    {
        var a = new JArray(
            new JObject(new JProperty("hi", 1)),
            new JObject(new JProperty("hi", 2)),
            new JObject(new JProperty("hi", 3)));

        var tokens = a.SelectTokens("[ ?( @.hi > 1 ) ]").ToList();
        Assert.NotNull(tokens);
        Assert.Equal(2, tokens.Count);
        Assert.True(JToken.DeepEquals(new JObject(new JProperty("hi", 2)), tokens[0]));
        Assert.True(JToken.DeepEquals(new JObject(new JProperty("hi", 3)), tokens[1]));
    }

    [Fact]
    public void LesserQuery_ValueFirst()
    {
        var a = new JArray(
            new JObject(new JProperty("hi", 1)),
            new JObject(new JProperty("hi", 2)),
            new JObject(new JProperty("hi", 3)));

        var tokens = a.SelectTokens("[ ?( 1 < @.hi ) ]").ToList();
        Assert.NotNull(tokens);
        Assert.Equal(2, tokens.Count);
        Assert.True(JToken.DeepEquals(new JObject(new JProperty("hi", 2)), tokens[0]));
        Assert.True(JToken.DeepEquals(new JObject(new JProperty("hi", 3)), tokens[1]));
    }

    [Fact]
    public void GreaterQueryBigInteger()
    {
        var a = new JArray(
            new JObject(new JProperty("hi", new BigInteger(1))),
            new JObject(new JProperty("hi", new BigInteger(2))),
            new JObject(new JProperty("hi", new BigInteger(3))));

        var tokens = a.SelectTokens("[ ?( @.hi > 1 ) ]").ToList();
        Assert.NotNull(tokens);
        Assert.Equal(2, tokens.Count);
        Assert.True(JToken.DeepEquals(new JObject(new JProperty("hi", 2)), tokens[0]));
        Assert.True(JToken.DeepEquals(new JObject(new JProperty("hi", 3)), tokens[1]));
    }

    [Fact]
    public void GreaterOrEqualQuery()
    {
        var a = new JArray(
            new JObject(new JProperty("hi", 1)),
            new JObject(new JProperty("hi", 2)),
            new JObject(new JProperty("hi", 2.0)),
            new JObject(new JProperty("hi", 3)));

        var tokens = a.SelectTokens("[ ?( @.hi >= 1 ) ]").ToList();
        Assert.NotNull(tokens);
        Assert.Equal(4, tokens.Count);
        Assert.True(JToken.DeepEquals(new JObject(new JProperty("hi", 1)), tokens[0]));
        Assert.True(JToken.DeepEquals(new JObject(new JProperty("hi", 2)), tokens[1]));
        Assert.True(JToken.DeepEquals(new JObject(new JProperty("hi", 2.0)), tokens[2]));
        Assert.True(JToken.DeepEquals(new JObject(new JProperty("hi", 3)), tokens[3]));
    }

    [Fact]
    public void NestedQuery()
    {
        var a = new JArray(
            new JObject(
                new JProperty("name", "Bad Boys"),
                new JProperty("cast", new JArray(
                    new JObject(new JProperty("name", "Will Smith"))))),
            new JObject(
                new JProperty("name", "Independence Day"),
                new JProperty("cast", new JArray(
                    new JObject(new JProperty("name", "Will Smith"))))),
            new JObject(
                new JProperty("name", "The Rock"),
                new JProperty("cast", new JArray(
                    new JObject(new JProperty("name", "Nick Cage")))))
        );

        var tokens = a.SelectTokens("[?(@.cast[?(@.name=='Will Smith')])].name").ToList();
        Assert.NotNull(tokens);
        Assert.Equal(2, tokens.Count);
        Assert.Equal("Bad Boys", (string) tokens[0]);
        Assert.Equal("Independence Day", (string) tokens[1]);
    }

    [Fact]
    public void MultiplePaths()
    {
        var a = JArray.Parse(
            """
            [
              {
                "price": 199,
                "max_price": 200
              },
              {
                "price": 200,
                "max_price": 200
              },
              {
                "price": 201,
                "max_price": 200
              }
            ]
            """);

        var results = a.SelectTokens("[?(@.price > @.max_price)]").ToList();
        Assert.Single(results);
        Assert.Equal(a[2], results[0]);
    }

    [Fact]
    public void Exists_True()
    {
        var a = JArray.Parse(
            """
            [
              {
                "price": 199,
                "max_price": 200
              },
              {
                "price": 200,
                "max_price": 200
              },
              {
                "price": 201,
                "max_price": 200
              }
            ]
            """);

        var results = a.SelectTokens("[?(true)]").ToList();
        Assert.Equal(3, results.Count);
        Assert.Equal(a[0], results[0]);
        Assert.Equal(a[1], results[1]);
        Assert.Equal(a[2], results[2]);
    }

    [Fact]
    public void Exists_Null()
    {
        var a = JArray.Parse(
            """
            [
              {
                "price": 199,
                "max_price": 200
              },
              {
                "price": 200,
                "max_price": 200
              },
              {
                "price": 201,
                "max_price": 200
              }
            ]
            """);

        var results = a.SelectTokens("[?(true)]").ToList();
        Assert.Equal(3, results.Count);
        Assert.Equal(a[0], results[0]);
        Assert.Equal(a[1], results[1]);
        Assert.Equal(a[2], results[2]);
    }

    [Fact]
    public void WildcardWithProperty()
    {
        var o = JObject.Parse(
            """
            {
                "station": 92000041000001,
                "containers": [
                    {
                        "id": 1,
                        "text": "Sort system",
                        "containers": [
                            {
                                "id": "2",
                                "text": "Yard 11"
                            },
                            {
                                "id": "92000020100006",
                                "text": "Sort yard 12"
                            },
                            {
                                "id": "92000020100005",
                                "text": "Yard 13"
                            }
                        ]
                    },
                    {
                        "id": "92000020100011",
                        "text": "TSP-1"
                    },
                    {
                        "id":"92000020100007",
                        "text": "Passenger 15"
                    }
                ]
            }
            """);

        var tokens = o.SelectTokens("$..*[?(@.text)]").ToList();
        var i = 0;
        Assert.Equal("Sort system", (string) tokens[i++]["text"]);
        Assert.Equal("TSP-1", (string) tokens[i++]["text"]);
        Assert.Equal("Passenger 15", (string) tokens[i++]["text"]);
        Assert.Equal("Yard 11", (string) tokens[i++]["text"]);
        Assert.Equal("Sort yard 12", (string) tokens[i++]["text"]);
        Assert.Equal("Yard 13", (string) tokens[i++]["text"]);
        Assert.Equal(6, tokens.Count);
    }

    [Fact]
    public void QueryAgainstNonStringValues()
    {
        var values = new List<object>
        {
            "ff2dc672-6e15-4aa2-afb0-18f4f69596ad",
            new Guid("ff2dc672-6e15-4aa2-afb0-18f4f69596ad"),
            "http://localhost",
            new Uri("http://localhost"),
            "2000-12-05T05:07:59Z",
            new DateTime(2000, 12, 5, 5, 7, 59, DateTimeKind.Utc),
            "2000-12-05T05:07:59-10:00",
            new DateTimeOffset(2000, 12, 5, 5, 7, 59, -TimeSpan.FromHours(10)),
            "SGVsbG8gd29ybGQ=",
            "Hello world"u8.ToArray(),
            "365.23:59:59",
            new TimeSpan(365, 23, 59, 59)
        };

        var o = new JObject(
            new JProperty("prop",
                new JArray(
                    values.Select(v => new JObject(new JProperty("childProp", v)))
                )
            )
        );

        var tokens = o.SelectTokens("$.prop[?(@.childProp =='ff2dc672-6e15-4aa2-afb0-18f4f69596ad')]").ToList();
        Assert.Equal(2, tokens.Count);

        tokens = o.SelectTokens("$.prop[?(@.childProp =='http://localhost')]").ToList();
        Assert.Equal(2, tokens.Count);

        tokens = o.SelectTokens("$.prop[?(@.childProp =='2000-12-05T05:07:59Z')]").ToList();
        Assert.Equal(2, tokens.Count);

        tokens = o.SelectTokens("$.prop[?(@.childProp =='2000-12-05T05:07:59-10:00')]").ToList();
        Assert.Equal(2, tokens.Count);

        tokens = o.SelectTokens("$.prop[?(@.childProp =='SGVsbG8gd29ybGQ=')]").ToList();
        Assert.Equal(2, tokens.Count);

        tokens = o.SelectTokens("$.prop[?(@.childProp =='365.23:59:59')]").ToList();
        Assert.Equal(2, tokens.Count);
    }

    [Fact]
    public void Example()
    {
        var o = JObject.Parse(
            """
            {
                "Stores": [
                  "Lambton Quay",
                  "Willis Street"
                ],
                "Manufacturers": [
                  {
                    "Name": "Acme Co",
                    "Products": [
                      {
                        "Name": "Anvil",
                        "Price": 50
                      }
                    ]
                  },
                  {
                    "Name": "Contoso",
                    "Products": [
                      {
                        "Name": "Elbow Grease",
                        "Price": 99.95
                      },
                      {
                        "Name": "Headlight Fluid",
                        "Price": 4
                      }
                    ]
                  }
                ]
              }
            """);

        var name = (string) o.SelectToken("Manufacturers[0].Name");
        // Acme Co

        var productPrice = (decimal) o.SelectToken("Manufacturers[0].Products[0].Price");
        // 50

        var productName = (string) o.SelectToken("Manufacturers[1].Products[0].Name");
        // Elbow Grease

        Assert.Equal("Acme Co", name);
        Assert.Equal(50m, productPrice);
        Assert.Equal("Elbow Grease", productName);

        var storeNames = o.SelectToken("Stores").Select(s => (string) s).ToList();
        // Lambton Quay
        // Willis Street

        var firstProductNames = o["Manufacturers"].Select(m => (string) m.SelectToken("Products[1].Name")).ToList();
        // null
        // Headlight Fluid

        var totalPrice = o["Manufacturers"].Sum(m => (decimal) m.SelectToken("Products[0].Price"));
        // 149.95

        Assert.Equal(2, storeNames.Count);
        Assert.Equal("Lambton Quay", storeNames[0]);
        Assert.Equal("Willis Street", storeNames[1]);
        Assert.Equal(2, firstProductNames.Count);
        Assert.Null(firstProductNames[0]);
        Assert.Equal("Headlight Fluid", firstProductNames[1]);
        // the prices are read from JSON as doubles, and converting a double to decimal is
        // correctly rounded from .NET 11 on, so the sum carries the binary expansion of 99.95
        Assert.Equal(149.95m, Math.Round(totalPrice, 2));
    }

    [Fact]
    public void NotEqualsAndNonPrimitiveValues()
    {
        var json = """
            [
              {
                "name": "string",
                "value": "aString"
              },
              {
                "name": "number",
                "value": 123
              },
              {
                "name": "array",
                "value": [
                  1,
                  2,
                  3,
                  4
                ]
              },
              {
                "name": "object",
                "value": {
                  "1": 1
                }
              }
            ]
            """;

        var a = JArray.Parse(json);

        var result = a.SelectTokens("$.[?(@.value!=1)]").ToList();
        Assert.Equal(4, result.Count);

        result = a.SelectTokens("$.[?(@.value!='2000-12-05T05:07:59-10:00')]").ToList();
        Assert.Equal(4, result.Count);

        result = a.SelectTokens("$.[?(@.value!=null)]").ToList();
        Assert.Equal(4, result.Count);

        result = a.SelectTokens("$.[?(@.value!=123)]").ToList();
        Assert.Equal(3, result.Count);

        result = a.SelectTokens("$.[?(@.value)]").ToList();
        Assert.Equal(4, result.Count);
    }

    [Fact]
    public void RootInFilter()
    {
        var json = """
                   [
                      {
                         "store" : {
                            "book" : [
                               {
                                  "category" : "reference",
                                  "author" : "Nigel Rees",
                                  "title" : "Sayings of the Century",
                                  "price" : 8.95
                               },
                               {
                                  "category" : "fiction",
                                  "author" : "Evelyn Waugh",
                                  "title" : "Sword of Honour",
                                  "price" : 12.99
                               },
                               {
                                  "category" : "fiction",
                                  "author" : "Herman Melville",
                                  "title" : "Moby Dick",
                                  "isbn" : "0-553-21311-3",
                                  "price" : 8.99
                               },
                               {
                                  "category" : "fiction",
                                  "author" : "J. R. R. Tolkien",
                                  "title" : "The Lord of the Rings",
                                  "isbn" : "0-395-19395-8",
                                  "price" : 22.99
                               }
                            ],
                            "bicycle" : {
                               "color" : "red",
                               "price" : 19.95
                            }
                         },
                         "expensive" : 10
                      }
                   ]
                   """;

        var a = JArray.Parse(json);

        var result = a.SelectTokens("$.[?($.[0].store.bicycle.price < 20)]").ToList();
        Assert.Single(result);

        result = a.SelectTokens("$.[?($.[0].store.bicycle.price < 10)]").ToList();
        Assert.Empty(result);
    }

    [Fact]
    public void RootInFilterWithRootObject()
    {
        var json = """
            {
                "store" : {
                    "book" : [
                        {
                            "category" : "reference",
                            "author" : "Nigel Rees",
                            "title" : "Sayings of the Century",
                            "price" : 8.95
                        },
                        {
                            "category" : "fiction",
                            "author" : "Evelyn Waugh",
                            "title" : "Sword of Honour",
                            "price" : 12.99
                        },
                        {
                            "category" : "fiction",
                            "author" : "Herman Melville",
                            "title" : "Moby Dick",
                            "isbn" : "0-553-21311-3",
                            "price" : 8.99
                        },
                        {
                            "category" : "fiction",
                            "author" : "J. R. R. Tolkien",
                            "title" : "The Lord of the Rings",
                            "isbn" : "0-395-19395-8",
                            "price" : 22.99
                        }
                    ],
                    "bicycle" : [
                        {
                            "color" : "red",
                            "price" : 19.95
                        }
                    ]
                },
                "expensive" : 10
            }
            """;

        var a = JObject.Parse(json);

        var result = a.SelectTokens("$..book[?(@.price <= $['expensive'])]").ToList();
        Assert.Equal(2, result.Count);

        result = a.SelectTokens("$.store..[?(@.price > $.expensive)]").ToList();
        Assert.Equal(3, result.Count);
    }

    [Fact]
    public void RootInFilterWithInitializers()
    {
        var rootObject = new JObject
        {
            {"referenceDate", new JValue(DateTime.MinValue)},
            {
                "dateObjectsArray",
                new JArray
                {
                    new JObject {{"date", new JValue(DateTime.MinValue)}},
                    new JObject {{"date", new JValue(DateTime.MaxValue)}},
                    new JObject {{"date", new JValue(DateTime.Now)}},
                    new JObject {{"date", new JValue(DateTime.MinValue)}}
                }
            }
        };

        var result = rootObject.SelectTokens("$.dateObjectsArray[?(@.date == $.referenceDate)]").ToList();
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void IdentityOperator()
    {
        var o = JObject.Parse(
            """
            {
                'Values': [
                    {
                        'Coercible': 1,
                        'Name': 'Number'
                    },
                    {
                        'Coercible': '1',
                        'Name': 'String'
                    }]
            }
            """);

        // just to verify expected behavior hasn't changed
        var sanity1 = o.SelectTokens("Values[?(@.Coercible == '1')].Name").Select(_ => (string) _);
        var sanity2 = o.SelectTokens("Values[?(@.Coercible != '1')].Name").Select(_ => (string) _);
        // new behavior
        var mustBeNumber1 = o.SelectTokens("Values[?(@.Coercible === 1)].Name").Select(_ => (string) _);
        var mustBeString1 = o.SelectTokens("Values[?(@.Coercible !== 1)].Name").Select(_ => (string) _);
        var mustBeString2 = o.SelectTokens("Values[?(@.Coercible === '1')].Name").Select(_ => (string) _);
        var mustBeNumber2 = o.SelectTokens("Values[?(@.Coercible !== '1')].Name").Select(_ => (string) _);

        // FAILS-- JPath returns { "String" }
        //Xunit.Assert.Equal(new[] { "Number", "String" }, sanity1);
        // FAILS-- JPath returns { "Number" }
        //Assert.IsTrue(!sanity2.Any());
        Assert.Equal("Number", mustBeNumber1.Single());
        Assert.Equal("String", mustBeString1.Single());
        Assert.Equal("Number", mustBeNumber2.Single());
        Assert.Equal("String", mustBeString2.Single());
    }

    [Fact]
    public void QueryWithEscapedPath()
    {
        var token = JToken.Parse(
            """
            {
            "Property": [
                  {
                    "@Name": "x",
                    "@Value": "y",
                    "@Type": "FindMe"
                  }
               ]
            }
            """);

        var tokens = token.SelectTokens("$..[?(@.['@Type'] == 'FindMe')]").ToList();
        Assert.Single(tokens);
    }

    [Fact]
    public void Equals_FloatWithInt()
    {
        var token = JToken.Parse(
            """
            {
              "Values": [
                {
                  "Property": 1
                }
              ]
            }
            """);

        Assert.NotNull(token.SelectToken("Values[?(@.Property == 1.0)]"));
    }

    [Theory]
    [TestCaseSource(nameof(StrictMatchWithInverseTestData))]
    public static void EqualsStrict(string value1, string value2, bool matchStrict)
    {
        var completeJson = $$"""
                             {
                               "Values": [
                                 {
                                   "Property": {{value1}}
                                 }
                               ]
                             }
                             """;
        var completeEqualsStrictPath = $"$.Values[?(@.Property === {value2})]";
        var completeNotEqualsStrictPath = $"$.Values[?(@.Property !== {value2})]";

        var token = JToken.Parse(completeJson);

        var hasEqualsStrict = token.SelectTokens(completeEqualsStrictPath).Any();
        Assert.Equal(matchStrict, hasEqualsStrict);

        var hasNotEqualsStrict = token.SelectTokens(completeNotEqualsStrictPath).Any();
        Assert.NotEqual(matchStrict, hasNotEqualsStrict);
    }

    public static IEnumerable<object[]> StrictMatchWithInverseTestData()
    {
        foreach (var item in StrictMatchTestData())
        {
            yield return [item[0], item[1], item[2]];

            if (!item[0].Equals(item[1]))
            {
                // Test the inverse
                yield return [item[1], item[0], item[2]];
            }
        }
    }

    static IEnumerable<object[]> StrictMatchTestData()
    {
        yield return ["1", "1", true];
        yield return ["1", "1.0", true];
        yield return ["1", "true", false];
        yield return ["1", "'1'", false];
        yield return ["'1'", "'1'", true];
        yield return ["false", "false", true];
        yield return ["true", "false", false];
        yield return ["1", "1.1", false];
        yield return ["1", "null", false];
        yield return ["null", "null", true];
        yield return ["null", "'null'", false];
    }

    // removing or replacing a match while enumerating skipped the ones after it
    [Theory]
    [InlineData("$[*]", "[]")]
    [InlineData("$[?(@.a==1)]", "[]")]
    [InlineData("$..[?(@.a==1)]", "[]")]
    [InlineData("$[0:3]", """[{"a":1,"i":3}]""")]
    [InlineData("$[::2]", """[{"a":1,"i":1},{"a":1,"i":3}]""")]
    [InlineData("$[3:0:-1]", """[{"a":1,"i":0}]""")]
    [InlineData("$[0,1]", """[{"a":1,"i":2},{"a":1,"i":3}]""")]
    [InlineData("$[2,0]", """[{"a":1,"i":1},{"a":1,"i":3}]""")]
    public void RemoveMatchesWhileEnumerating(string path, string expected)
    {
        var array = JArray.Parse("""[{"a":1,"i":0},{"a":1,"i":1},{"a":1,"i":2},{"a":1,"i":3}]""");

        foreach (var token in array.SelectTokens(path))
        {
            token.Remove();
        }

        Assert.Equal(expected, array.ToString(Formatting.None));
    }

    [Theory]
    [InlineData("$[*]", """["r","r","r"]""")]
    [InlineData("$[?(@.a==1)]", """["r","r","r"]""")]
    [InlineData("$..[?(@.a==1)]", """["r","r","r"]""")]
    [InlineData("$..a", """[{"a":"r"},{"a":"r"},{"a":"r"}]""")]
    [InlineData("$..['a','b']", """[{"a":"r"},{"a":"r"},{"a":"r"}]""")]
    [InlineData("$[0:2]", """["r","r",{"a":1}]""")]
    [InlineData("$[2,0]", """["r",{"a":1},"r"]""")]
    public void ReplaceMatchesWhileEnumerating(string path, string expected)
    {
        var array = JArray.Parse("""[{"a":1},{"a":1},{"a":1}]""");

        foreach (var token in array.SelectTokens(path))
        {
            token.Replace("r");
        }

        Assert.Equal(expected, array.ToString(Formatting.None));
    }

    [Theory]
    [InlineData("$..a", """{"x":{"k":0},"y":{},"z":[{}]}""")]
    [InlineData("$..['a','k']", """{"x":{},"y":{},"z":[{}]}""")]
    public void RemovePropertiesWhileEnumerating(string path, string expected)
    {
        var o = JObject.Parse("""{"x":{"a":1,"k":0},"y":{"a":{"a":2}},"z":[{"a":3}]}""");

        foreach (var token in o.SelectTokens(path))
        {
            token.Parent!.Remove();
        }

        Assert.Equal(expected, o.ToString(Formatting.None));
    }

    [Fact]
    public void MultipleIndexesStillReturnMatchesBeforeAMissingOneErrors()
    {
        var array = JArray.Parse("[1,2]");

        using var tokens = array.SelectTokens("$[1,5]", errorWhenNoMatch: true).GetEnumerator();

        Assert.True(tokens.MoveNext());
        Assert.Equal(2, (int) tokens.Current);
        var exception = Assert.Throws<JsonException>(() => tokens.MoveNext());
        Assert.Equal("Index 5 outside the bounds of JArray.", exception.Message);
    }

    // the '..' was ignored in front of an array indexer
    [Theory]
    [InlineData("$..[0]", "[[1,[2,3]],1,2,4,5]")]
    [InlineData("..[0]", "[[1,[2,3]],1,2,4,5]")]
    [InlineData("$..[1]", "[[2,3],3,6]")]
    [InlineData("$..[1,0]", "[[1,[2,3]],[2,3],1,3,2,4,6,5]")]
    [InlineData("$..[-1:]", "[[1,[2,3]],[2,3],3,4,6]")]
    [InlineData("$..[*]", "[[1,[2,3]],1,[2,3],2,3,4,5,6]")]
    [InlineData("$..b[0]", "[4]")]
    [InlineData("$.a..[0]", "[[1,[2,3]],1,2]")]
    [InlineData("$..[1][0]", "[2]")]
    [InlineData("$..[9]", "[]")]
    public void ScanArrayIndexer(string path, string expected)
    {
        var o = JObject.Parse("""{"a":[[1,[2,3]]],"b":[4],"c":{"d":[5,6]},"e":7}""");

        Assert.Equal(expected, Select(o, path));

        // like the other scans, finding nothing is not an error
        Assert.Equal(expected, Select(o, path, path != "$..[1][0]"));
    }

    // whether or not there is an array to scan
    [Theory]
    [InlineData("[1]")]
    [InlineData("{}")]
    [InlineData("1")]
    public void ScanArraySliceWithStepZero(string json)
    {
        var exception = Assert.Throws<JsonException>(() => Select(JToken.Parse(json), "$..[::0]"));
        Assert.Equal("Step cannot be zero.", exception.Message);
    }

    [Fact]
    public void ScanArrayIndexerInQuery()
    {
        var array = JArray.Parse("""[{"i":0,"a":{"b":[1]}},{"i":1,"a":{"b":[2]}},{"i":2}]""");

        Assert.Equal("[1]", new JArray(array.SelectTokens("$[?(@..[0] == 2)].i")).ToString(Formatting.None));
    }

    [Fact]
    public void ReplaceScannedArrayItemsWhileEnumerating()
    {
        var array = JArray.Parse("[[1,2],[3]]");

        // the array put in place of a match is not searched
        foreach (var token in array.SelectTokens("$..[0]"))
        {
            token.Replace(new JArray("r"));
        }

        Assert.Equal("""[["r"],[["r"]]]""", array.ToString(Formatting.None));
    }

    [Fact]
    public void RemoveScannedArrayItemsWhileEnumerating()
    {
        var o = JObject.Parse("""{"a":[1,2,3],"b":[4],"c":[[5],6]}""");

        foreach (var token in o.SelectTokens("$..[*]"))
        {
            token.Remove();
        }

        Assert.Equal("""{"a":[],"b":[],"c":[]}""", o.ToString(Formatting.None));
    }

    // the part before the comma was dropped, or taken for a part of the slice
    [Theory]
    [InlineData("$[0:2,4]", "[1,2,5]")]
    [InlineData("$[0,2:4]", "[1,3,4]")]
    [InlineData("$[ 4 , 0 : 2 ]", "[5,1,2]")]
    [InlineData("$[0:1,3:4]", "[1,4]")]
    [InlineData("$[::2,1]", "[1,3,5,2]")]
    [InlineData("$[4,1:3,0]", "[5,2,3,1]")]
    [InlineData("$[-1:,0]", "[5,1]")]
    [InlineData("$[0,*]", "[1,1,2,3,4,5]")]
    [InlineData("$[*,0]", "[1,2,3,4,5,1]")]
    [InlineData("$..[0:1,4]", "[1,5]")]
    public void SliceInList(string path, string expected) =>
        Assert.Equal(expected, Select(JArray.Parse("[1,2,3,4,5]"), path));

    [Fact]
    public void SliceInListWithError()
    {
        var array = JArray.Parse("[1,2,3]");

        Assert.Equal("[1,2,3]", Select(array, "$[0:2,2]", true));

        var exception = Assert.Throws<JsonException>(() => Select(array, "$[0:2,9]", true));
        Assert.Equal("Index 9 outside the bounds of JArray.", exception.Message);

        exception = Assert.Throws<JsonException>(() => Select(new JObject(), "$[0:2,9]", true));
        Assert.Equal("Array slice is not valid on JObject.", exception.Message);
    }

    [Fact]
    public void RemoveSliceInListWhileEnumerating()
    {
        var array = JArray.Parse("[1,2,3,4,5]");

        foreach (var token in array.SelectTokens("$[0:2,3]"))
        {
            token.Remove();
        }

        Assert.Equal("[3,5]", array.ToString(Formatting.None));
    }

    [Theory]
    [InlineData("$[1::2147483647]", "[2]")]
    [InlineData("$[::2147483647]", "[1]")]
    [InlineData("$[::-2147483648]", "[3]")]
    [InlineData("$[-2147483648:2147483647]", "[1,2,3]")]
    public void SliceWithLargeNumbers(string path, string expected) =>
        Assert.Equal(expected, Select(JArray.Parse("[1,2,3]"), path));

    // text that isn't a number failed the whole query
    [Theory]
    [InlineData("$[?(@.a < 10)].i", "[1,3,7]")]
    [InlineData("$[?(@.a <= 10)].i", "[1,3,7,8]")]
    [InlineData("$[?(@.a > 10)].i", "[2,4,5,6]")]
    [InlineData("$[?(@.a >= 10)].i", "[2,4,5,6,8]")]
    [InlineData("$[?(@.a < 10.0)].i", "[1,3,7]")]
    [InlineData("$[?(@.a > 10.0)].i", "[2,4,5,6]")]
    [InlineData("$[?(10 > @.a)].i", "[1,3,7]")]
    [InlineData("$[?(10 < @.a)].i", "[2,4,5,6]")]
    public void OrderNumbersAndText(string path, string expected)
    {
        var array = JArray.Parse(
            """
            [
              {"i":0,"a":"N/A"},
              {"i":1,"a":3},
              {"i":2,"a":30},
              {"i":3,"a":"9.5"},
              {"i":4,"a":"10.5"},
              {"i":5,"a":"99999999999999999999"},
              {"i":6,"a":"1e300"},
              {"i":7,"a":"-1"},
              {"i":8,"a":"10"},
              {"i":9,"a":""},
              {"i":10,"a":" "},
              {"i":11,"a":"NaN"},
              {"i":12,"a":"10 items"},
              {"i":13,"a":{}},
              {"i":14,"a":[1]},
              {"i":15}
            ]
            """);

        Assert.Equal(expected, Select(array, path));
    }

    [Fact]
    public void OrderValuesOfEveryType()
    {
        var values = EveryTypeOfValue();

        foreach (var left in values)
        {
            foreach (var right in values)
            {
                foreach (var @operator in new[]
                         {
                             "<",
                             "<=",
                             ">",
                             ">=",
                             "==",
                             "!=",
                             "===",
                             "!=="
                         })
                {
                    var array = new JArray(
                        new JObject
                        {
                            ["l"] = left.DeepClone(),
                            ["r"] = right.DeepClone()
                        });

                    // whether it matches depends on the values. It has to be answered without an exception.
                    var matches = array.SelectTokens($"$[?(@.l {@operator} @.r)]").Count();
                    Assert.InRange(matches, 0, 1);
                }
            }
        }
    }

    static List<JValue> EveryTypeOfValue() =>
    [
        JValue.CreateNull(),
        JValue.CreateUndefined(),
        JValue.CreateString(null),
        new(""),
        new("text"),
        new("5"),
        new("2000-01-01"),
        new('b'),
        new(5),
        new(5L),
        new(ulong.MaxValue),
        new(BigInteger.Parse("99999999999999999999999999999999999")),
        new(1.5d),
        new(1.5f),
        new(1.5m),
        new(1e300),
        new(double.NaN),
        new(double.PositiveInfinity),
        new(double.NegativeInfinity),
        new(true),
        new(new DateTime(2000, 1, 1)),
        new(new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero)),
        new(TimeSpan.FromHours(1)),
        new(new Uri("http://localhost")),
        new(new Guid("5640b2a2-3c4c-4f8c-8c4f-3a5a1b0f5b8d")),
        new((object) "ab"u8.ToArray()),
        new JRaw("[1]")
    ];

    [Fact]
    public void OrderDateAndText()
    {
        var array = new JArray(
            new JObject
            {
                ["i"] = 0,
                ["date"] = new DateTime(2000, 1, 1),
                ["text"] = "2001-01-01"
            },
            new JObject
            {
                ["i"] = 1,
                ["date"] = new DateTime(2000, 1, 1),
                ["text"] = "soon"
            });

        Assert.Equal("[0]", Select(array, "$[?(@.date < @.text)].i"));
        Assert.Equal("[0]", Select(array, "$[?(@.text > @.date)].i"));
        Assert.Equal("[]", Select(array, "$[?(@.text < @.date)].i"));
    }

    // a double can be outside the range of a decimal
    [Fact]
    public void CompareDecimalAndLargeDouble()
    {
        var array = new JArray(
            new JObject
            {
                ["i"] = 0,
                ["a"] = 1.5m
            },
            new JObject
            {
                ["i"] = 1,
                ["a"] = ulong.MaxValue
            });

        Assert.Equal("[0,1]", Select(array, "$[?(@.a < 1e300)].i"));
        Assert.Equal("[]", Select(array, "$[?(@.a < -1e300)].i"));
        Assert.Equal("[]", Select(array, "$[?(@.a == 1e300)].i"));
    }

    // assigning a null string makes a value of type string that has no text
    [Fact]
    public void NullStringInFilter()
    {
        var array = new JArray(
            new JObject
            {
                ["i"] = 0,
                ["n"] = (string) null,
                ["v"] = 1
            },
            new JObject
            {
                ["i"] = 1,
                ["n"] = "abc",
                ["v"] = "abc"
            },
            new JObject
            {
                ["i"] = 2,
                ["n"] = new JValue('b'),
                ["v"] = new Uri("http://localhost")
            });

        Assert.Equal("[1]", Select(array, "$[?(@.v == @.n)].i"));
        Assert.Equal("[1]", Select(array, "$[?(@.n == @.v)].i"));
        Assert.Equal("[0,2]", Select(array, "$[?(@.v != @.n)].i"));
        Assert.Equal("[1,2]", Select(array, "$[?(@.n =~ /b/)].i"));
        Assert.Equal("[2]", Select(array, "$[?(@.n == 'b')].i"));
    }

    static string Select(JToken token, string path, bool errorWhenNoMatch = false) =>
        new JArray(token.SelectTokens(path, errorWhenNoMatch)).ToString(Formatting.None);
}