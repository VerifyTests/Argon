namespace Argon;

// ReSharper disable UnusedMember.Global
/// <summary>
/// Converts a <see cref="FSharpMap{TKey,TValue}"/>.
/// </summary>
public class FSharpMapConverter :
    JsonConverter
{
    // cached closed delegates: MakeGenericMethod + Invoke per call allocates and wraps
    // exceptions in TargetInvocationException
    static ThreadSafeStore<Type, Action<JsonWriter, object, JsonSerializer>> writeMapCache = new(CreateWriteMapDelegate);

    static Action<JsonWriter, object, JsonSerializer> CreateWriteMapDelegate(Type mapType)
    {
        var arguments = mapType.GetGenericArguments();
        var method = typeof(FSharpMapConverter)
            .GetMethod(nameof(WriteMapBoxed), BindingFlags.NonPublic | BindingFlags.Static)!
            .MakeGenericMethod(arguments[0], arguments[1]);
        return (Action<JsonWriter, object, JsonSerializer>) Delegate.CreateDelegate(
            typeof(Action<JsonWriter, object, JsonSerializer>),
            method);
    }

    static void WriteMapBoxed<T, K>(JsonWriter writer, object value, JsonSerializer serializer)
        where T : notnull =>
        WriteMap(writer, (FSharpMap<T, K>) value, serializer);

    public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer) =>
        writeMapCache.Get(value.GetType())(writer, value, serializer);

    public static void WriteMap<T, K>(JsonWriter writer, FSharpMap<T, K> value, JsonSerializer serializer)
        where T : notnull
    {
        // the type name of the dictionary is written, so it has to be one that can be read and
        // populated
        if ((serializer.TypeNameHandling.GetValueOrDefault() & TypeNameHandling.Objects) != 0)
        {
            serializer.Serialize(writer, value.ToDictionary(_ => _.Key, _ => _.Value));
            return;
        }

        // wrap rather than copy: ReadOnlyDictionary is an O(1) view over the map. Its runtime type is not
        // FSharpMap<,> so it routes through the dictionary contract instead of re-entering this converter,
        // whereas ToDictionary allocated a whole Dictionary and rehashed every entry up front.
        serializer.Serialize(writer, new System.Collections.ObjectModel.ReadOnlyDictionary<T, K>(value));
    }

    public override object? ReadJson(JsonReader reader, Type type, object? existingValue, JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Null)
        {
            return null;
        }

        return readMapCache.Get(type)(reader, serializer);
    }

    static MethodInfo readMap = typeof(FSharpMapConverter).GetMethod("ReadMap")!;

    static ThreadSafeStore<Type, Func<JsonReader, JsonSerializer, object>> readMapCache = new(CreateReadMapDelegate);

    static Func<JsonReader, JsonSerializer, object> CreateReadMapDelegate(Type mapType)
    {
        var arguments = mapType.GetGenericArguments();
        return (Func<JsonReader, JsonSerializer, object>) Delegate.CreateDelegate(
            typeof(Func<JsonReader, JsonSerializer, object>),
            readMap.MakeGenericMethod(arguments[0], arguments[1]));
    }

    public static FSharpMap<T, K> ReadMap<T, K>(JsonReader reader, JsonSerializer serializer)
        where T : notnull
    {
        // IDictionary creates a Dictionary, and also accepts the ReadOnlyDictionary type name that
        // earlier versions wrote
        var dictionary = serializer.Deserialize<IDictionary<T, K>>(reader);

        return MapModule.OfSeq(dictionary.Select(_ => new Tuple<T, K>(_.Key, _.Value)));
    }

    public override bool CanConvert(Type type) =>
        type.IsGenericType &&
        type.GetGenericTypeDefinition() == typeof(FSharpMap<,>);
}