namespace Argon;

/// <summary>
/// Remembers which converter, if any, matched each type.
/// </summary>
/// <remarks>
/// A document has a handful of distinct types, and for those a short linear probe is quicker than hashing the
/// type, and an array is smaller than a dictionary. With more types than that, they are all in a dictionary.
/// </remarks>
struct ConverterMatches
{
    const int capacity = 8;

    struct Match
    {
        public Type Type;
        public JsonConverter? Converter;
    }

    Match[]? matches;
    int count;

    // only set once there are more types than fit in the array, and then it has those of the array as well
    Dictionary<Type, JsonConverter?>? all;

    public readonly bool TryGet(Type type, out JsonConverter? converter)
    {
        if (all != null)
        {
            return all.TryGetValue(type, out converter);
        }

        for (var index = 0; index < count; index++)
        {
            if (matches![index].Type == type)
            {
                converter = matches[index].Converter;
                return true;
            }
        }

        converter = null;
        return false;
    }

    public void Add(Type type, JsonConverter? converter)
    {
        if (all != null)
        {
            all[type] = converter;
            return;
        }

        matches ??= new Match[capacity];
        if (count < capacity)
        {
            matches[count].Type = type;
            matches[count].Converter = converter;
            count++;
            return;
        }

        all = new(capacity * 2);
        foreach (var match in matches)
        {
            all[match.Type] = match.Converter;
        }

        all[type] = converter;
    }

    public void Clear()
    {
        count = 0;
        all = null;
    }
}
