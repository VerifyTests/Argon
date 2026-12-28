namespace Argon;

// ReSharper disable UnusedMember.Global
/// <summary>
/// Converts a <see cref="FSharpList{T}"/>.
/// </summary>
public class FSharpListConverter :
    JsonConverter
{
    static MethodInfo readList = typeof(FSharpListConverter).GetMethod("ReadList")!;

    // cached closed delegates: MakeGenericMethod + Invoke per call allocates and wraps
    // exceptions in TargetInvocationException
    static ThreadSafeStore<Type, Func<JsonReader, JsonSerializer, object>> readListCache = new(CreateReadListDelegate);

    static Func<JsonReader, JsonSerializer, object> CreateReadListDelegate(Type genericArgument) =>
        (Func<JsonReader, JsonSerializer, object>) Delegate.CreateDelegate(
            typeof(Func<JsonReader, JsonSerializer, object>),
            readList.MakeGenericMethod(genericArgument));

    public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
    {
        // the declared type is what a derived item differs from, and so is written with a type name
        var itemType = value.GetType().GetGenericArguments()[0];

        writer.WriteStartArray();
        foreach (var item in (IEnumerable)value)
        {
            serializer.Serialize(writer, item, itemType);
        }
        writer.WriteEndArray();
    }

    public override object? ReadJson(JsonReader reader, Type type, object? existingValue, JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Null)
        {
            return null;
        }

        var genericArgument = type.GetGenericArguments()[0];
        return readListCache.Get(genericArgument)(reader, serializer);
    }

    public static FSharpList<T> ReadList<T>(JsonReader reader, JsonSerializer serializer)
    {
        var list = new List<T>();
        var contract = serializer.GetReadContract(typeof(T));

        reader.ReadItemAndAssert(contract);
        while (reader.TokenType != JsonToken.EndArray)
        {
            var item = reader.DeserializeItem(typeof(T), serializer);

            // None is null, so a null item is only an error for a type that has no null
            if (item == null &&
                default(T) != null)
            {
                throw JsonSerializationException.Create(reader, $"Error converting value {{null}} to type '{typeof(T)}'.");
            }

            list.Add((T) item!);

            reader.ReadItemAndAssert(contract);
        }

        return ListModule.OfSeq(list);
    }

    public override bool CanConvert(Type type) =>
        type.IsGenericType &&
        type.GetGenericTypeDefinition() == typeof(FSharpList<>);
}