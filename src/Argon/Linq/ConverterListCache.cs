// Copyright (c) 2007 James Newton-King. All rights reserved.
// Use of this source code is governed by The MIT License,
// as found in the license.md file.

namespace Argon;

/// <summary>
/// A converter list that remembers which converter matched each type.
/// </summary>
/// <remarks>
/// JToken.WriteTo hands its converter list to every token beneath it, and each JValue then asks
/// every converter in turn whether it converts the value's type. A document has thousands of
/// values but only a handful of distinct value types, so the answer is remembered per type for as
/// long as this list is in use. It is a list in its own right so that it can travel through the
/// public WriteTo signature unchanged.
/// </remarks>
[RequiresUnreferencedCode(MiscellaneousUtils.TrimWarning)]
[RequiresDynamicCode(MiscellaneousUtils.AotWarning)]
sealed class ConverterListCache(IList<JsonConverter> inner) :
    IList<JsonConverter>
{
    ConverterMatches matches;

    internal static IList<JsonConverter> Wrap(IList<JsonConverter> converters)
    {
        if (converters.Count == 0 ||
            converters is ConverterListCache)
        {
            return converters;
        }

        return new ConverterListCache(converters);
    }

    internal JsonConverter? GetMatching(Type type)
    {
        if (matches.TryGet(type, out var converter))
        {
            return converter;
        }

        converter = JsonSerializer.GetMatchingConverter(inner, type);
        matches.Add(type, converter);
        return converter;
    }

    public int Count => inner.Count;

    public bool IsReadOnly => inner.IsReadOnly;

    public JsonConverter this[int index]
    {
        get => inner[index];
        set
        {
            inner[index] = value;
            matches.Clear();
        }
    }

    public void Add(JsonConverter item)
    {
        inner.Add(item);
        matches.Clear();
    }

    public void Clear()
    {
        inner.Clear();
        matches.Clear();
    }

    public void Insert(int index, JsonConverter item)
    {
        inner.Insert(index, item);
        matches.Clear();
    }

    public bool Remove(JsonConverter item)
    {
        matches.Clear();
        return inner.Remove(item);
    }

    public void RemoveAt(int index)
    {
        inner.RemoveAt(index);
        matches.Clear();
    }

    public bool Contains(JsonConverter item) =>
        inner.Contains(item);

    public void CopyTo(JsonConverter[] array, int arrayIndex) =>
        inner.CopyTo(array, arrayIndex);

    public int IndexOf(JsonConverter item) =>
        inner.IndexOf(item);

    public IEnumerator<JsonConverter> GetEnumerator() =>
        inner.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() =>
        inner.GetEnumerator();
}
