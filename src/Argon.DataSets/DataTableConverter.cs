// Copyright (c) 2007 James Newton-King. All rights reserved.
// Use of this source code is governed by The MIT License,
// as found in the license.md file.

namespace Argon.DataSets;

/// <summary>
/// Converts a <see cref="DataTable" /> to and from JSON.
/// </summary>
public class DataTableConverter :
    JsonConverter
{
    /// <summary>
    /// Writes the JSON representation of the object.
    /// </summary>
    public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
    {
        var table = (DataTable) value;
        var resolver = serializer.ContractResolver as DefaultContractResolver;

        // resolve column names once per table, not once per cell
        var columnCount = table.Columns.Count;
        var columns = new DataColumn[columnCount];
        var resolvedColumnNames = new string[columnCount];
        for (var i = 0; i < columnCount; i++)
        {
            var column = table.Columns[i];
            columns[i] = column;
            resolvedColumnNames[i] = resolver?.GetResolvedPropertyName(column.ColumnName) ?? column.ColumnName;
        }

        writer.WriteStartArray();

        foreach (DataRow row in table.Rows)
        {
            writer.WriteStartObject();
            for (var i = 0; i < columnCount; i++)
            {
                var columnValue = row[columns[i]];

                if (serializer.NullValueHandling == NullValueHandling.Ignore &&
                    columnValue == DBNull.Value)
                {
                    continue;
                }

                writer.WritePropertyName(resolvedColumnNames[i]);
                serializer.Serialize(writer, columnValue);
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    /// <summary>
    /// Reads the JSON representation of the object.
    /// </summary>
    public override object? ReadJson(JsonReader reader, Type type, object? existingValue, JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Null)
        {
            return null;
        }

        if (existingValue is not DataTable table)
        {
            // handle typed datasets
            if (type == typeof(DataTable))
            {
                table = new();
            }
            else
            {
                table = (DataTable) Activator.CreateInstance(type)!;
            }
        }

        // DataTable is inside a DataSet
        // populate the name from the property name
        if (reader.TokenType == JsonToken.PropertyName)
        {
            table.TableName = reader.StringValue;

            reader.ReadAndAssert();

            if (reader.TokenType == JsonToken.Null)
            {
                return table;
            }
        }

        if (reader.TokenType != JsonToken.StartArray)
        {
            throw JsonSerializationException.Create(reader, $"Unexpected JSON token when reading DataTable. Expected StartArray, got {reader.TokenType}.");
        }

        reader.ReadAndAssert();

        while (reader.TokenType != JsonToken.EndArray)
        {
            CreateRow(reader, table, serializer);

            reader.ReadAndAssert();
        }

        return table;
    }

    static void CreateRow(JsonReader reader, DataTable table, JsonSerializer serializer)
    {
        if (reader.TokenType != JsonToken.StartObject)
        {
            throw JsonSerializationException.Create(reader, $"Unexpected JSON token when reading DataTable. Expected StartObject, got {reader.TokenType}.");
        }

        var row = table.NewRow();
        reader.ReadAndAssert();

        while (reader.TokenType == JsonToken.PropertyName)
        {
            var columnName = reader.StringValue;

            reader.ReadAndAssert();

            // checked before the column is resolved, since that moves the reader on to the first
            // element of an array, which can itself be null
            var isNull = reader.TokenType is JsonToken.Null or JsonToken.Undefined;
            var isArray = reader.TokenType == JsonToken.StartArray;

            var column = GetColumn(reader, table, columnName);

            if (isNull)
            {
                row[columnName] = DBNull.Value;
            }
            else if (column.DataType == typeof(DataTable))
            {
                AssertArray(reader, isArray);

                if (reader.TokenType == JsonToken.StartArray)
                {
                    reader.ReadAndAssert();
                }

                var nestedTable = new DataTable();

                while (reader.TokenType != JsonToken.EndArray)
                {
                    CreateRow(reader, nestedTable, serializer);

                    reader.ReadAndAssert();
                }

                row[columnName] = nestedTable;
            }
            else if (column.DataType.IsArray &&
                     column.DataType != typeof(byte[]))
            {
                AssertArray(reader, isArray);

                if (reader.TokenType == JsonToken.StartArray)
                {
                    reader.ReadAndAssert();
                }

                var list = new List<object?>();

                while (reader.TokenType != JsonToken.EndArray)
                {
                    if (reader.TokenType is JsonToken.StartArray or JsonToken.StartObject)
                    {
                        throw JsonSerializationException.Create(reader, $"Unexpected JSON token when reading DataTable: {reader.TokenType}.");
                    }

                    list.Add(reader.Value);
                    reader.ReadAndAssert();
                }

                var destinationArray = Array.CreateInstance(column.DataType.GetElementType()!, list.Count);
                ((IList) list).CopyTo(destinationArray, 0);

                row[columnName] = destinationArray;
            }
            else
            {
                var columnValue = GetColumnValue(reader, serializer, column);

                row[columnName] = columnValue;
            }

            reader.ReadAndAssert();
        }

        row.EndEdit();
        table.Rows.Add(row);
    }

    static void AssertArray(JsonReader reader, bool isArray)
    {
        if (!isArray)
        {
            throw JsonSerializationException.Create(reader, $"Unexpected JSON token when reading DataTable. Expected StartArray, got {reader.TokenType}.");
        }
    }

    static object GetColumnValue(JsonReader reader, JsonSerializer serializer, DataColumn column)
    {
        // the conversion would round the value to fit. A converter for the type decides for itself.
        if (reader.TokenType == JsonToken.Float &&
            HasFraction(reader.Value!) &&
            IsInteger(column.DataType) &&
            serializer.GetMatchingConverter(column.DataType) == null)
        {
            throw JsonSerializationException.Create(reader, $"Error converting value {MiscellaneousUtils.ToString(reader.Value)} to type '{column.DataType}'. The value has a fractional part.");
        }

        return serializer.TryDeserialize(reader, column.DataType) ?? DBNull.Value;
    }

    // NaN and the infinities have no fraction, and already fail to convert
    static bool HasFraction(object value) =>
        value switch
        {
            decimal number => number % 1 != 0,
            double number => Math.Abs(number % 1) > 0,
            float number => Math.Abs(number % 1) > 0,
#if NET6_0_OR_GREATER
            Half number => Math.Abs((float) number % 1) > 0,
#endif
            _ => false
        };

    static bool IsInteger(Type type)
    {
        var typeCode = ConvertUtils.GetTypeCode(type);
        return ConvertUtils.IsInteger(typeCode) ||
               typeCode is PrimitiveTypeCode.BigInteger or PrimitiveTypeCode.Int128 or PrimitiveTypeCode.UInt128;
    }

    static DataColumn GetColumn(JsonReader reader, DataTable table, string name)
    {
        var column = table.Columns[name];
        if (column != null)
        {
            return column;
        }

        var columnType = GetColumnDataType(reader);
        column = new(name, columnType);
        table.Columns.Add(column);

        return column;
    }

    static Type GetColumnDataType(JsonReader reader)
    {
        var tokenType = reader.TokenType;

        switch (tokenType)
        {
            case JsonToken.Integer:
            case JsonToken.Boolean:
            case JsonToken.Float:
            case JsonToken.String:
            case JsonToken.Date:
            case JsonToken.Bytes:
                return reader.ValueType!;
            case JsonToken.Null:
            case JsonToken.Undefined:
            case JsonToken.EndArray:
                return typeof(string);
            case JsonToken.StartArray:
                reader.ReadAndAssert();
                if (reader.TokenType == JsonToken.StartObject)
                {
                    // nested datatable
                    return typeof(DataTable);
                }

                if (reader.TokenType == JsonToken.StartArray)
                {
                    throw JsonSerializationException.Create(reader, "Unexpected JSON token when reading DataTable: StartArray.");
                }

                var arrayType = GetColumnDataType(reader);
                return arrayType.MakeArrayType();
            default:
                throw JsonSerializationException.Create(reader, $"Unexpected JSON token when reading DataTable: {tokenType}");
        }
    }

    /// <summary>
    /// Determines whether this instance can convert the specified value type.
    /// </summary>
    /// <param name="valueType">Type of the value.</param>
    /// <returns>
    /// <c>true</c> if this instance can convert the specified value type; otherwise, <c>false</c>.
    /// </returns>
    public override bool CanConvert(Type valueType) =>
        typeof(DataTable).IsAssignableFrom(valueType);
}