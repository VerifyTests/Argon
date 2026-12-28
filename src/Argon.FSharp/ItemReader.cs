namespace Argon;

/// <summary>
/// Reads the values of a JSON array the way the items of a <see cref="List{T}" /> are read.
/// </summary>
static class ItemReader
{
    /// <summary>
    /// The contract that <see cref="ReadItemAndAssert" /> reads a value of the type with, or
    /// <c>null</c> when the value is read as whatever is in the JSON.
    /// </summary>
    public static JsonContract? GetReadContract(this JsonSerializer serializer, Type? type)
    {
        if (type == null)
        {
            return null;
        }

        var contract = serializer.ResolveContract(type);
        var converter = contract.Converter ?? JsonSerializer.GetMatchingConverter(serializer.Converters, type);
        if (converter is {CanRead: true})
        {
            return null;
        }

        return contract;
    }

    /// <summary>
    /// Moves to the next value, or to the end of the array.
    /// </summary>
    /// <remarks>
    /// The type has to be known by then. A decimal, for one, is otherwise parsed as a double, which
    /// loses digits.
    /// </remarks>
    public static void ReadItemAndAssert(this JsonReader reader, JsonContract? contract) =>
        reader.ReadForTypeAndAssert(contract, false);

    /// <summary>
    /// Deserializes the value the reader is on, and leaves the reader at the end of that value.
    /// </summary>
    public static object? DeserializeItem(this JsonReader reader, Type type, JsonSerializer serializer)
    {
        var depth = reader.Depth;
        var value = serializer.TryDeserialize(reader, type);
        if (value != null)
        {
            return value;
        }

        // an error that was handled leaves the reader wherever it happened
        reader.Skip();
        while (reader.Depth > depth &&
               reader.Read())
        {
        }

        return null;
    }
}
