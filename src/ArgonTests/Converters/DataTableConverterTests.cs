// Copyright (c) 2007 James Newton-King. All rights reserved.
// Use of this source code is governed by The MIT License,
// as found in the license.md file.

using System.Data.SqlTypes;
using TestObjects;
using Formatting = Argon.Formatting;

public class DataTableConverterTests : TestFixtureBase
{
    [Fact]
    public void DeserializeEmptyNestedArray()
    {
        var jsonString2 = """[{"col1": []}]""";

        var settings = new JsonSerializerSettings();

        settings.AddDataSetConverters();
        var dt = JsonConvert.DeserializeObject<DataTable>(jsonString2, settings);

        Assert.Single(dt.Columns);
        Assert.Equal(typeof(string[]), dt.Columns["col1"].DataType);

        Assert.Equal(1, dt.Rows.Count);
        Assert.NotNull(dt.Rows[0]["col1"]);

        var value = (object[]) dt.Rows[0]["col1"];
        Assert.Empty(value);
    }

    [Fact]
    public void SerializeNullValues()
    {
        var dt = new DataTable();
        var types = new List<Type>
        {
            typeof(TimeSpan),
            typeof(char[]),
            typeof(Type),
            typeof(object),
            typeof(byte[]),
            typeof(Uri),
            typeof(Guid),
            typeof(BigInteger)
        };

        foreach (var ss in types)
        {
            dt.Columns.Add(ss.Name, ss);
        }

        dt.Rows.Add(types.Select(object (_) => null).ToArray());

        var stringWriter = new StringWriter();
        var jsonWriter = new JsonTextWriter(stringWriter)
        {
            Formatting = Formatting.Indented
        };

        var converter = new DataTableConverter();
        converter.WriteJson(jsonWriter, dt, new());

        XUnitAssert.AreEqualNormalized(
            """
            [
              {
                "TimeSpan": null,
                "Char[]": null,
                "Type": null,
                "Object": null,
                "Byte[]": null,
                "Uri": null,
                "Guid": null,
                "BigInteger": null
              }
            ]
            """,
            stringWriter.ToString());
    }

    [Fact]
    public void SerializeValues()
    {
        var dt = new DataTable();
        var types = new Dictionary<Type, object>
        {
            [typeof(TimeSpan)] = TimeSpan.Zero,
            [typeof(char[])] = new[] {'a', 'b', 'c'},
            [typeof(Type)] = typeof(string),
            [typeof(object)] = new(),
            [typeof(byte[])] = new byte[] {1, 2, 3, 4, 5, 6, 7, 8},
            [typeof(Uri)] = new Uri("http://localhost"),
            [typeof(Guid)] = new Guid(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11),
            [typeof(BigInteger)] = BigInteger.Parse("10000000000000000000000000000000000")
        };

        foreach (var ss in types)
        {
            dt.Columns.Add(ss.Key.Name, ss.Key);
        }

        dt.Rows.Add(types.Select(t => t.Value).ToArray());

        var stringWriter = new StringWriter();
        var jsonWriter = new JsonTextWriter(stringWriter)
        {
            Formatting = Formatting.Indented
        };

        var converter = new DataTableConverter();
        converter.WriteJson(jsonWriter, dt, new());

        var stringName = typeof(string).AssemblyQualifiedName;

        XUnitAssert.AreEqualNormalized(
            $$"""
            [
              {
                "TimeSpan": "00:00:00",
                "Char[]": [
                  "a",
                  "b",
                  "c"
                ],
                "Type": "{{stringName}}",
                "Object": {},
                "Byte[]": "AQIDBAUGBwg=",
                "Uri": "http://localhost",
                "Guid": "00000001-0002-0003-0405-060708090a0b",
                "BigInteger": 10000000000000000000000000000000000
              }
            ]
            """,
            stringWriter.ToString());
    }

    [Fact]
    public void Deserialize()
    {
        var json = """
            [
              {
                "id": 0,
                "item": "item 0",
                "DataTableCol": [
                  {
                    "NestedStringCol": "0!"
                  }
                ],
                "ArrayCol": [
                  0
                ],
                "DateCol": "2000-12-29T00:00:00Z"
              },
              {
                "id": 1,
                "item": "item 1",
                "DataTableCol": [
                  {
                    "NestedStringCol": "1!"
                  }
                ],
                "ArrayCol": [
                  1
                ],
                "DateCol": "2000-12-29T00:00:00Z"
              }
            ]
            """;

        var settings = new JsonSerializerSettings();
        settings.AddDataSetConverters();
        var deserializedDataTable = JsonConvert.DeserializeObject<DataTable>(json, settings);
        Assert.NotNull(deserializedDataTable);

        Assert.Equal(string.Empty, deserializedDataTable.TableName);
        Assert.Equal(5, deserializedDataTable.Columns.Count);
        Assert.Equal("id", deserializedDataTable.Columns[0].ColumnName);
        Assert.Equal(typeof(long), deserializedDataTable.Columns[0].DataType);
        Assert.Equal("item", deserializedDataTable.Columns[1].ColumnName);
        Assert.Equal(typeof(string), deserializedDataTable.Columns[1].DataType);
        Assert.Equal("DataTableCol", deserializedDataTable.Columns[2].ColumnName);
        Assert.Equal(typeof(DataTable), deserializedDataTable.Columns[2].DataType);
        Assert.Equal("ArrayCol", deserializedDataTable.Columns[3].ColumnName);
        Assert.Equal(typeof(long[]), deserializedDataTable.Columns[3].DataType);
        Assert.Equal("DateCol", deserializedDataTable.Columns[4].ColumnName);
        Assert.Equal(typeof(string), deserializedDataTable.Columns[4].DataType);

        Assert.Equal(2, deserializedDataTable.Rows.Count);

        var dr1 = deserializedDataTable.Rows[0];
        Assert.Equal(0L, dr1["id"]);
        Assert.Equal("item 0", dr1["item"]);
        Assert.Equal("0!", ((DataTable) dr1["DataTableCol"]).Rows[0]["NestedStringCol"]);
        Assert.Equal(0L, ((long[]) dr1["ArrayCol"])[0]);
        Assert.Equal("2000-12-29T00:00:00Z", dr1["DateCol"]);

        var dr2 = deserializedDataTable.Rows[1];
        Assert.Equal(1L, dr2["id"]);
        Assert.Equal("item 1", dr2["item"]);
        Assert.Equal("1!", ((DataTable) dr2["DataTableCol"]).Rows[0]["NestedStringCol"]);
        Assert.Equal(1L, ((long[]) dr2["ArrayCol"])[0]);
        Assert.Equal("2000-12-29T00:00:00Z", dr2["DateCol"]);
    }

    [Fact]
    public void DeserializeParseHandling()
    {
        var json = """
            [
              {
                "DateCol": "2000-12-29T00:00:00Z",
                "FloatCol": 99.9999999999999999999
              },
              {
                "DateCol": "2000-12-29T00:00:00Z",
                "FloatCol": 99.9999999999999999999
              }
            ]
            """;

        var settings = new JsonSerializerSettings
        {
            FloatParseHandling = FloatParseHandling.Decimal
        };

        settings.AddDataSetConverters();
        var deserializedDataTable = JsonConvert.DeserializeObject<DataTable>(json, settings);
        Assert.NotNull(deserializedDataTable);

        Assert.Equal(string.Empty, deserializedDataTable.TableName);
        Assert.Equal(2, deserializedDataTable.Columns.Count);
        Assert.Equal("DateCol", deserializedDataTable.Columns[0].ColumnName);
        Assert.Equal(typeof(string), deserializedDataTable.Columns[0].DataType);
        Assert.Equal("FloatCol", deserializedDataTable.Columns[1].ColumnName);
        Assert.Equal(typeof(decimal), deserializedDataTable.Columns[1].DataType);

        Assert.Equal(2, deserializedDataTable.Rows.Count);

        var dr1 = deserializedDataTable.Rows[0];
        Assert.Equal("2000-12-29T00:00:00Z", dr1["DateCol"]);
        Assert.Equal(99.9999999999999999999m, dr1["FloatCol"]);

        var dr2 = deserializedDataTable.Rows[1];
        Assert.Equal("2000-12-29T00:00:00Z", dr2["DateCol"]);
        Assert.Equal(99.9999999999999999999m, dr2["FloatCol"]);
    }

    [Fact]
    public void Serialize()
    {
        // create a new DataTable.
        var myTable = new DataTable("blah");

        // create DataColumn objects of data types.
        var colString = new DataColumn("StringCol")
        {
            DataType = typeof(string)
        };
        myTable.Columns.Add(colString);

        var colInt32 = new DataColumn("Int32Col")
        {
            DataType = typeof(int)
        };
        myTable.Columns.Add(colInt32);

        var colBoolean = new DataColumn("BooleanCol")
        {
            DataType = typeof(bool)
        };
        myTable.Columns.Add(colBoolean);

        var colTimeSpan = new DataColumn("TimeSpanCol")
        {
            DataType = typeof(TimeSpan)
        };
        myTable.Columns.Add(colTimeSpan);

        var colDateTime = new DataColumn("DateTimeCol")
        {
            DataType = typeof(DateTime),
            DateTimeMode = DataSetDateTime.Utc
        };
        myTable.Columns.Add(colDateTime);

        var colDecimal = new DataColumn("DecimalCol")
        {
            DataType = typeof(decimal)
        };
        myTable.Columns.Add(colDecimal);

        var colDataTable = new DataColumn("DataTableCol")
        {
            DataType = typeof(DataTable)
        };
        myTable.Columns.Add(colDataTable);

        var colArray = new DataColumn("ArrayCol")
        {
            DataType = typeof(int[])
        };
        myTable.Columns.Add(colArray);

        var colBytes = new DataColumn("BytesCol")
        {
            DataType = typeof(byte[])
        };
        myTable.Columns.Add(colBytes);

        // populate one row with values.
        var myNewRow = myTable.NewRow();

        myNewRow["StringCol"] = "Item Name";
        myNewRow["Int32Col"] = 2147483647;
        myNewRow["BooleanCol"] = true;
        myNewRow["TimeSpanCol"] = new TimeSpan(10, 22, 10, 15, 100);
        myNewRow["DateTimeCol"] = new DateTime(2000, 12, 29, 0, 0, 0, DateTimeKind.Utc);
        // a decimal literal, not a double: the column is typed decimal, and converting a double
        // to decimal is correctly rounded from .NET 11 on rather than truncated to 15 digits
        myNewRow["DecimalCol"] = 64.0021m;
        myNewRow["ArrayCol"] = new[] {1};
        myNewRow["BytesCol"] = "Hello world"u8.ToArray();

        var nestedTable = new DataTable("Nested");
        var nestedColString = new DataColumn("NestedStringCol")
        {
            DataType = typeof(string)
        };
        nestedTable.Columns.Add(nestedColString);
        var myNewNestedRow = nestedTable.NewRow();
        myNewNestedRow["NestedStringCol"] = "Nested!";
        nestedTable.Rows.Add(myNewNestedRow);

        myNewRow["DataTableCol"] = nestedTable;
        myTable.Rows.Add(myNewRow);

        var settings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented
        };

        settings.AddDataSetConverters();
        var json = JsonConvert.SerializeObject(myTable, settings);
        XUnitAssert.AreEqualNormalized(
            """
            [
              {
                "StringCol": "Item Name",
                "Int32Col": 2147483647,
                "BooleanCol": true,
                "TimeSpanCol": "10.22:10:15.1000000",
                "DateTimeCol": "2000-12-29T00:00:00Z",
                "DecimalCol": 64.0021,
                "DataTableCol": [
                  {
                    "NestedStringCol": "Nested!"
                  }
                ],
                "ArrayCol": [
                  1
                ],
                "BytesCol": "SGVsbG8gd29ybGQ="
              }
            ]
            """,
            json);
    }

    public class TestDataTableConverter : JsonConverter
    {
        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            var d = (DataTable) value;
            writer.WriteValue(d.TableName);
        }

        public override object ReadJson(JsonReader reader, Type type, object existingValue, JsonSerializer serializer)
        {
            //reader.Read();
            var d = new DataTable((string) reader.Value);

            return d;
        }

        public override bool CanConvert(Type type) =>
            type == typeof(DataTable);
    }

    [Fact]
    public void PassedInJsonConverterOverridesInternalConverter()
    {
        var t1 = new DataTable("Custom");

        var json = JsonConvert.SerializeObject(t1, Formatting.Indented, new TestDataTableConverter());
        Assert.Equal(
            """
            "Custom"
            """,
            json);

        var t2 = JsonConvert.DeserializeObject<DataTable>(json, new TestDataTableConverter());
        Assert.Equal(t1.TableName, t2.TableName);
    }

    [Fact]
    public void SerializeDataTableWithNull()
    {
        var table = new DataTable();
        table.Columns.Add("item");
        table.Columns.Add("price", typeof(double));
        table.Rows.Add("shirt", 49.99);
        table.Rows.Add("pants", 54.99);
        table.Rows.Add("shoes"); // no price

        var settings = new JsonSerializerSettings();

        settings.AddDataSetConverters();
        var json = JsonConvert.SerializeObject(table, settings);
        Assert.Equal("["
                     + """{"item":"shirt","price":49.99},"""
                     + """{"item":"pants","price":54.99},"""
                     + """{"item":"shoes","price":null}]""", json);
    }

    [Fact]
    public void SerializeDataTableWithNullAndIgnoreNullHandling()
    {
        var table = new DataTable();
        table.Columns.Add("item");
        table.Columns.Add("price", typeof(double));
        table.Rows.Add("shirt", 49.99);
        table.Rows.Add("pants", 54.99);
        table.Rows.Add("shoes"); // no price

        var settings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore
        };

        settings.AddDataSetConverters();
        var json = JsonConvert.SerializeObject(table, Formatting.None, settings);
        Assert.Equal("["
                     + """{"item":"shirt","price":49.99},"""
                     + """{"item":"pants","price":54.99},"""
                     + """{"item":"shoes"}]""",
            json);
    }

    [Fact]
    public void DeserializeDataTableWithImplicitNull()
    {
        var settings = new JsonSerializerSettings();

        settings.AddDataSetConverters();
        const string json = "["
                            + """{"item":"shirt","price":49.99},"""
                            + """{"item":"pants","price":54.99},"""
                            + """{"item":"shoes"}]""";
        var table = JsonConvert.DeserializeObject<DataTable>(json, settings);
        Assert.Equal("shirt", table.Rows[0]["item"]);
        Assert.Equal("pants", table.Rows[1]["item"]);
        Assert.Equal("shoes", table.Rows[2]["item"]);
        Assert.Equal(49.99, (double) table.Rows[0]["price"], 0.01);
        Assert.Equal(54.99, (double) table.Rows[1]["price"], 0.01);
        Assert.IsType<DBNull>(table.Rows[2]["price"]);
    }

    [Fact]
    public void DeserializeDataTableWithExplicitNull()
    {
        const string json = "["
                            + """{"item":"shirt","price":49.99},"""
                            + """{"item":"pants","price":54.99},"""
                            + """{"item":"shoes","price":null}]""";
        var settings = new JsonSerializerSettings();

        settings.AddDataSetConverters();
        var table = JsonConvert.DeserializeObject<DataTable>(json, settings);
        Assert.Equal("shirt", table.Rows[0]["item"]);
        Assert.Equal("pants", table.Rows[1]["item"]);
        Assert.Equal("shoes", table.Rows[2]["item"]);
        Assert.Equal(49.99, (double) table.Rows[0]["price"], 0.01);
        Assert.Equal(54.99, (double) table.Rows[1]["price"], 0.01);
        Assert.IsType<DBNull>(table.Rows[2]["price"]);
    }

    [Fact]
    public void SerializeKeyValuePairWithDataTableKey()
    {
        var table = new DataTable();
        var idColumn = new DataColumn("id", typeof(int))
        {
            AutoIncrement = true
        };

        var itemColumn = new DataColumn("item");
        table.Columns.Add(idColumn);
        table.Columns.Add(itemColumn);

        var r = table.NewRow();
        r["item"] = "item!";
        r.EndEdit();
        table.Rows.Add(r);

        var pair = new KeyValuePair<DataTable, int>(table, 1);
        var settings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            ReferenceLoopHandling = ReferenceLoopHandling.Ignore
        };

        settings.AddDataSetConverters();

        var serialized = JsonConvert.SerializeObject(pair, settings);

        XUnitAssert.AreEqualNormalized(
            """
            {
              "Key": [
                {
                  "id": 0,
                  "item": "item!"
                }
              ],
              "Value": 1
            }
            """,
            serialized);

        var pair2 = (KeyValuePair<DataTable, int>) JsonConvert.DeserializeObject(serialized, typeof(KeyValuePair<DataTable, int>), settings);

        Assert.Equal(1, pair2.Value);
        Assert.Equal(1, pair2.Key.Rows.Count);
        Assert.Equal("item!", pair2.Key.Rows[0]["item"]);
    }

    [Fact]
    public void SerializedTypedDataTable()
    {
        var settings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented
        };

        settings.AddDataSetConverters();
        var dt = new CustomerDataSet.CustomersDataTable();
        dt.AddCustomersRow("432");

        var json = JsonConvert.SerializeObject(dt, settings);

        XUnitAssert.AreEqualNormalized(
            """
            [
              {
                "CustomerID": "432"
              }
            ]
            """,
            json);
    }

    [Fact]
    public void DeserializedTypedDataTable()
    {
        var json = """
            [
              {
                "CustomerID": "432"
              }
            ]
            """;

        var settings = new JsonSerializerSettings();

        settings.AddDataSetConverters();
        var dt = JsonConvert.DeserializeObject<CustomerDataSet.CustomersDataTable>(json, settings);

        Assert.Equal("432", dt[0].CustomerID);
    }

    public class DataTableTestClass
    {
        public DataTable Table { get; set; }
    }

    [Fact]
    public void SerializeNull()
    {
        var c1 = new DataTableTestClass
        {
            Table = null
        };

        var json = JsonConvert.SerializeObject(c1, Formatting.Indented);

        XUnitAssert.AreEqualNormalized(
            """
            {
              "Table": null
            }
            """,
            json);

        var c2 = JsonConvert.DeserializeObject<DataTableTestClass>(json);

        Assert.Null(c2.Table);
    }

    [Fact]
    public void SerializeNullRoot()
    {
        var json = JsonConvert.SerializeObject(
            null,
            typeof(DataTable),
            new()
            {
                Formatting = Formatting.Indented
            });

        XUnitAssert.AreEqualNormalized("null", json);
    }

    [Fact]
    public void DeserializedTypedDataTableWithConverter()
    {
        var json = """
            {
              "TestTable": [
                {
                  "DateTimeValue": "2015-11-28T00:00:00"
                },
                {
                  "DateTimeValue": null
                }
              ]
            }
            """;

        var settings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented
        };

        settings.AddDataSetConverters();
        settings.Converters.Add(new SqlDateTimeConverter());
        var ds = JsonConvert.DeserializeObject<SqlTypesDataSet>(json, settings);

        Assert.Equal(new(2015, 11, 28), ds.TestTable[0].DateTimeValue);
        Assert.Equal(SqlDateTime.Null, ds.TestTable[1].DateTimeValue);

        var json2 = JsonConvert.SerializeObject(ds, settings);

        XUnitAssert.AreEqualNormalized(json, json2);
    }

    internal class SqlDateTimeConverter : JsonConverter
    {
        public override bool CanConvert(Type type) =>
            typeof(SqlDateTime).IsAssignableFrom(type);

        public override object ReadJson(JsonReader reader, Type type, object existingValue, JsonSerializer serializer)
        {
            if (reader.Value == null ||
                reader.Value == DBNull.Value)
            {
                return SqlDateTime.Null;
            }

            var stringValue = (string) serializer.Deserialize(reader);
            return new SqlDateTime(DateTime.Parse(stringValue));
        }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            if (((SqlDateTime) value).IsNull)
            {
                writer.WriteNull();
            }
            else
            {
                writer.WriteValue(((SqlDateTime) value).Value);
            }
        }
    }

    [Fact]
    public void HandleColumnOnError()
    {
        var json = "[{\"timeCol\":\"\"}]";
        DataTable table = JsonConvert.DeserializeObject<CustomDataTable>(json);

        Assert.Equal(DBNull.Value, table.Rows[0]["timeCol"]);
    }

    [JsonConverter(typeof(DataTableConverterTest))]
    public class CustomDataTable : DataTable;

    public class DataTableConverterTest :
        DataTableConverter,
        IJsonOnDeserializeError
    {
        protected DataTable CreateTable()
        {
            var table = new CustomDataTable();
            table.Columns.Add("timeCol", typeof(DateTime));
            return table;
        }

        public override object ReadJson(JsonReader reader, Type type, object existingValue, JsonSerializer serializer)
        {
            existingValue ??= CreateTable();

            var previousError = serializer.DeserializeError;
            serializer.DeserializeError = (_, _, _, _, _, markAsHandled) => markAsHandled();
            try
            {
                return base.ReadJson(reader, type, existingValue, serializer);
            }
            finally
            {
                serializer.DeserializeError = previousError;
            }
        }

        public void OnDeserializeError(object originalObject, string path, object member, Exception exception, Action markAsHandled) =>
            markAsHandled();
    }

    // a null in an array column read on through the following rows until it found an array end
    [Fact]
    public void DeserializeNullInArrayColumn()
    {
        var settings = new JsonSerializerSettings();
        settings.AddDataSetConverters();

        var table = JsonConvert.DeserializeObject<DataTable>(
            """[{"a":["x"],"b":1},{"a":null,"b":2},{"a":["y"],"b":3}]""",
            settings);

        Assert.Equal(3, table.Rows.Count);
        Assert.Equal(new[]
        {
            "x"
        }, table.Rows[0]["a"]);
        Assert.Equal(DBNull.Value, table.Rows[1]["a"]);
        Assert.Equal(new[]
        {
            "y"
        }, table.Rows[2]["a"]);
        Assert.Equal(new object[]
        {
            1L,
            2L,
            3L
        }, table.Rows.Cast<DataRow>().Select(_ => _["b"]));
    }

    [Fact]
    public void DeserializeNullInNestedTableColumn()
    {
        var settings = new JsonSerializerSettings();
        settings.AddDataSetConverters();

        var table = JsonConvert.DeserializeObject<DataTable>(
            """[{"a":[{"c":1}],"b":1},{"a":null,"b":2},{"a":[{"c":3}],"b":3}]""",
            settings);

        Assert.Equal(3, table.Rows.Count);
        Assert.Equal(1L, ((DataTable) table.Rows[0]["a"]).Rows[0]["c"]);
        Assert.Equal(DBNull.Value, table.Rows[1]["a"]);
        Assert.Equal(3L, ((DataTable) table.Rows[2]["a"]).Rows[0]["c"]);
        Assert.Equal(2L, table.Rows[1]["b"]);
    }

    // a null first element is part of the array, not a null value for the column
    [Fact]
    public void DeserializeArrayStartingWithNull()
    {
        var settings = new JsonSerializerSettings();
        settings.AddDataSetConverters();

        var table = JsonConvert.DeserializeObject<DataTable>("""[{"a":[null,"x"]},{"a":["y"]}]""", settings);

        Assert.Equal(2, table.Rows.Count);
        Assert.Equal(new[]
        {
            null,
            "x"
        }, table.Rows[0]["a"]);
        Assert.Equal(new[]
        {
            "y"
        }, table.Rows[1]["a"]);
    }

    [Theory]
    [InlineData("""[{"a":10},{"a":10.7}]""", "10.7", "System.Int64", 19)]
    [InlineData("""[{"a":10},{"a":-0.5}]""", "-0.5", "System.Int64", 19)]
    [InlineData("""[{"a":99999999999999999999},{"a":1.5}]""", "1.5", "System.Numerics.BigInteger", 36)]
    public void FractionInIntegerColumn(string json, string value, string type, int position)
    {
        foreach (var floatParseHandling in new[]
                 {
                     FloatParseHandling.Double,
                     FloatParseHandling.Decimal
                 })
        {
            var settings = new JsonSerializerSettings
            {
                FloatParseHandling = floatParseHandling
            };
            settings.AddDataSetConverters();

            var exception = Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<DataTable>(json, settings));
            Assert.Equal($"Error converting value {value} to type '{type}'. The value has a fractional part. Path '[1].a', line 1, position {position}.", exception.Message);
        }
    }

    [Theory]
    [InlineData(typeof(sbyte))]
    [InlineData(typeof(byte))]
    [InlineData(typeof(short))]
    [InlineData(typeof(ushort))]
    [InlineData(typeof(int))]
    [InlineData(typeof(uint))]
    [InlineData(typeof(long))]
    [InlineData(typeof(ulong))]
    [InlineData(typeof(BigInteger))]
    public void FractionInTypedIntegerColumn(Type type)
    {
        var settings = new JsonSerializerSettings();
        settings.AddDataSetConverters();

        var exception = Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<TypedColumnTable>("""[{"a":1.5}]""", WithColumn(type)));
        Assert.Contains("The value has a fractional part.", exception.Message);

        // no digits are lost, so this is still accepted
        var table = JsonConvert.DeserializeObject<TypedColumnTable>("""[{"a":2.0},{"a":3}]""", WithColumn(type));
        Assert.Equal("2", table.Rows[0]["a"].ToString());
        Assert.Equal("3", table.Rows[1]["a"].ToString());
        Assert.IsType(type, table.Rows[0]["a"]);
    }

    [Theory]
    [InlineData(typeof(float))]
    [InlineData(typeof(double))]
    [InlineData(typeof(decimal))]
    public void FractionInTypedFloatColumn(Type type)
    {
        var table = JsonConvert.DeserializeObject<TypedColumnTable>("""[{"a":1.5}]""", WithColumn(type));

        Assert.Equal(1.5d, Convert.ToDouble(table.Rows[0]["a"]));
    }

    // a converter for the column type decides for itself what it accepts
    [Fact]
    public void FractionInIntegerColumnWithConverter()
    {
        var settings = WithColumn(typeof(long));
        settings.Converters.Add(new RoundDownConverter());

        var table = JsonConvert.DeserializeObject<TypedColumnTable>("""[{"a":1.9}]""", settings);

        Assert.Equal(1L, table.Rows[0]["a"]);
    }

    // the array or object was read as null, and then its content as the rest of the row
    [Theory]
    [InlineData("""{"Table":[{"a":null},{"a":[1]}],"After":5}""", "Table[1].a")]
    [InlineData("""{"Table":[{"a":null},{"a":[]}],"After":5}""", "Table[1].a")]
    [InlineData("""{"Table":[{"a":null},{"a":{"b":1}}],"After":5}""", "Table[1].a.b")]
    [InlineData("""{"Table":[{"a":1},{"a":[1,2]}],"After":5}""", "Table[1].a")]
    [InlineData("""{"Table":[{"a":[1]},{"a":[{"b":1}]}],"After":5}""", "Table[1].a[0]")]
    [InlineData("""{"Table":[{"a":[1]},{"a":[[1]]}],"After":5}""", "Table[1].a[0]")]
    [InlineData("""{"Table":[{"a":[1]},{"a":{"b":1}}],"After":5}""", "Table[1].a")]
    [InlineData("""{"Table":[{"a":[1]},{"a":2}],"After":5}""", "Table[1].a")]
    [InlineData("""{"Table":[{"a":[{"b":1}]},{"a":[1]}],"After":5}""", "Table[1].a[0]")]
    [InlineData("""{"Table":[{"a":[{"b":1}]},{"a":{"b":1}}],"After":5}""", "Table[1].a")]
    [InlineData("""{"Table":[{"a":[[],1]}],"After":5}""", "Table[0].a[0]")]
    [InlineData("""{"Table":[{"a":[[1]]}],"After":5}""", "Table[0].a[0]")]
    [InlineData("""{"Table":[1,2],"After":5}""", "Table[0]")]
    [InlineData("""{"Table":[1],"After":5}""", "Table[0]")]
    [InlineData("""{"Table":[[{"a":1}]],"After":5}""", "Table[0]")]
    [InlineData("""{"Table":[{"a":1},null],"After":5}""", "Table[1]")]
    public void ValueThatDoesNotFitTheColumn(string json, string path)
    {
        var settings = new JsonSerializerSettings();
        settings.AddDataSetConverters();
        var serializer = JsonSerializer.Create(settings);

        var exception = Assert.Throws<JsonSerializationException>(() => serializer.Deserialize<HasTable>(new JsonTextReader(new StringReader(json))));

        Assert.Equal(path, exception.Path);
    }

    // and only that value is missing when the error is handled
    [Fact]
    public void ValueThatDoesNotFitTheColumnHandled()
    {
        var settings = new JsonSerializerSettings
        {
            DeserializeError = (_, _, _, _, _, markAsHandled) => markAsHandled()
        };
        settings.AddDataSetConverters();

        var result = JsonConvert.DeserializeObject<HasTable>("""{"Table":[{"a":null},{"a":[1],"b":2},{"a":"x"}],"After":5}""", settings);

        var rows = result.Table.Rows;
        Assert.Equal(3, rows.Count);
        Assert.Equal(DBNull.Value, rows[1]["a"]);
        Assert.Equal(2L, rows[1]["b"]);
        Assert.Equal("x", rows[2]["a"]);
        Assert.Equal(5, result.After);
    }

    public class HasTable
    {
        public DataTable Table { get; set; }
        public int After { get; set; }
    }

    [Fact]
    public void ObjectColumn()
    {
        var table = JsonConvert.DeserializeObject<TypedColumnTable>("""[{"a":null},{"a":{"b":[1]}},{"a":[1,2]},{"a":"x"}]""", WithColumn(typeof(object)));

        Assert.Equal(4, table.Rows.Count);
        Assert.Equal(DBNull.Value, table.Rows[0]["a"]);
        Assert.Equal("""{"b":[1]}""", ((JObject) table.Rows[1]["a"]).ToString(Formatting.None));
        Assert.Equal("[1,2]", ((JArray) table.Rows[2]["a"]).ToString(Formatting.None));
        Assert.Equal("x", table.Rows[3]["a"]);
    }

    static JsonSerializerSettings WithColumn(Type type)
    {
        TypedColumnTable.ColumnType = type;
        var settings = new JsonSerializerSettings();
        settings.AddDataSetConverters();
        return settings;
    }

    public class TypedColumnTable :
        DataTable
    {
        [ThreadStatic]
        internal static Type ColumnType;

        public TypedColumnTable() =>
            Columns.Add("a", ColumnType);
    }

    class RoundDownConverter :
        JsonConverter<long>
    {
        public override void WriteJson(JsonWriter writer, long value, JsonSerializer serializer) =>
            writer.WriteValue(value);

        public override long ReadJson(JsonReader reader, Type type, long existingValue, bool hasExisting, JsonSerializer serializer) =>
            (long) Math.Floor(Convert.ToDouble(reader.Value));
    }
}
