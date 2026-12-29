// Copyright (c) 2007 James Newton-King. All rights reserved.
// Use of this source code is governed by The MIT License,
// as found in the license.md file.

namespace Argon;

/// <summary>
/// A collection of <see cref="JsonProperty" /> objects.
/// </summary>
public class JsonPropertyCollection : KeyedCollection<string, JsonProperty>
{
    readonly Type type;
    readonly List<JsonProperty> list;

    // below this count, searching the list is usually as fast as a lookup or faster
    const int minCountForLookup = 20;

    // created by the first name that has no exact match, which can be on many threads at once
    volatile IgnoreCaseLookup? ignoreCaseLookup;

    /// <summary>
    /// Initializes a new instance of the <see cref="JsonPropertyCollection" /> class.
    /// </summary>
    /// <param name="type">The type.</param>
    public JsonPropertyCollection(Type type)
        : base(StringComparer.Ordinal)
    {
        this.type = type;

        // foreach over List<T> to avoid boxing the Enumerator
        list = (List<JsonProperty>) Items;
    }

    // Same backing list, exposed so hot serializer loops can foreach without
    // boxing the enumerator through Collection<T>'s interface dispatch.
    internal List<JsonProperty> List => list;

    internal void AddRange(IList<JsonProperty> collection)
    {
        foreach (var value in collection)
        {
            Add(value);
        }
    }

    /// <summary>
    /// When implemented in a derived class, extracts the key from the specified element.
    /// </summary>
    /// <param name="item">The element from which to extract the key.</param>
    /// <returns>The key for the specified element.</returns>
    protected override string GetKeyForItem(JsonProperty item) =>
        item.PropertyName!;

    /// <inheritdoc />
    protected override void InsertItem(int index, JsonProperty item)
    {
        base.InsertItem(index, item);
        item.inCollection = true;
        ignoreCaseLookup = null;
    }

    /// <inheritdoc />
    protected override void SetItem(int index, JsonProperty item)
    {
        base.SetItem(index, item);
        item.inCollection = true;
        ignoreCaseLookup = null;
    }

    /// <inheritdoc />
    protected override void RemoveItem(int index)
    {
        base.RemoveItem(index);
        ignoreCaseLookup = null;
    }

    /// <inheritdoc />
    protected override void ClearItems()
    {
        base.ClearItems();
        ignoreCaseLookup = null;
    }

    /// <summary>
    /// Adds a <see cref="JsonProperty" /> object.
    /// </summary>
    /// <param name="property">The property to add to the collection.</param>
    public void AddProperty(JsonProperty property)
    {
        MiscellaneousUtils.Assert(property.PropertyName != null);

        if (Contains(property.PropertyName))
        {
            // don't overwrite existing property with ignored property
            if (property.Ignored)
            {
                return;
            }

            var existingProperty = this[property.PropertyName];
            var duplicateProperty = true;

            if (existingProperty.Ignored)
            {
                // remove ignored property so it can be replaced in collection
                Remove(existingProperty);
                duplicateProperty = false;
            }
            else
            {
                if (property.DeclaringType.IsSubclassOf(existingProperty.DeclaringType) ||
                    (existingProperty.DeclaringType.IsInterface &&
                     property.DeclaringType.ImplementInterface(existingProperty.DeclaringType)))
                {
                    // current property is on a derived class and hides the existing
                    Remove(existingProperty);
                    duplicateProperty = false;
                }

                if (existingProperty.DeclaringType.IsSubclassOf(property.DeclaringType)
                    || (property.DeclaringType.IsInterface && existingProperty.DeclaringType.ImplementInterface(property.DeclaringType)))
                {
                    // current property is hidden by the existing so don't add it
                    return;
                }

                if (type.ImplementInterface(existingProperty.DeclaringType) && type.ImplementInterface(property.DeclaringType))
                {
                    // current property was already defined on another interface
                    return;
                }
            }

            if (duplicateProperty)
            {
                throw new JsonSerializationException($"A member with the name '{property.PropertyName}' already exists on '{type}'. Use the JsonPropertyAttribute to specify another name.");
            }
        }

        Add(property);
    }

    /// <summary>
    /// Gets the closest matching <see cref="JsonProperty" /> object.
    /// First attempts to get an exact case match of <paramref name="name" /> and then
    /// a case insensitive match.
    /// </summary>
    /// <param name="name">Name of the property.</param>
    /// <returns>A matching property if found.</returns>
    public JsonProperty? GetClosestMatchProperty(string name)
    {
        if (TryGetProperty(name, out var propertyByName))
        {
            return propertyByName;
        }

        if (list.Count >= minCountForLookup)
        {
            GetIgnoreCaseLookup().Properties.TryGetValue(name, out var match);
            return match;
        }

        foreach (var property in list)
        {
            if (string.Equals(name, property.PropertyName, StringComparison.OrdinalIgnoreCase))
            {
                return property;
            }
        }

        return null;
    }

    IgnoreCaseLookup GetIgnoreCaseLookup()
    {
        // read before the names, so that a rename while they are read makes the result out of date
        var renameCount = JsonProperty.RenameCount;

        var lookup = ignoreCaseLookup;
        if (lookup != null &&
            lookup.RenameCount == renameCount)
        {
            return lookup;
        }

        var properties = new Dictionary<string, JsonProperty>(list.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var property in list)
        {
            var name = property.PropertyName;

            // the first of the names that only differ by case is the one to find
            if (name != null &&
                !properties.ContainsKey(name))
            {
                properties.Add(name, property);
            }
        }

        lookup = new(properties, renameCount);
        ignoreCaseLookup = lookup;
        return lookup;
    }

    // not changed once it is created, since other threads can be reading it
    sealed class IgnoreCaseLookup(Dictionary<string, JsonProperty> properties, int renameCount)
    {
        public Dictionary<string, JsonProperty> Properties { get; } = properties;
        public int RenameCount { get; } = renameCount;
    }

    /// <summary>
    /// Gets the closest matching <see cref="JsonProperty" /> object.
    /// First attempts to get an exact case match of <paramref name="name" /> and then
    /// a case insensitive match.
    /// </summary>
    /// <param name="name">Name of the property.</param>
    /// <param name="type">Type of the property.</param>
    /// <returns>A matching property if found.</returns>
    public JsonProperty? GetClosestMatchProperty(string name, Type type)
    {
        if (TryGetProperty(name, out var propertyByName))
        {
            if (type == propertyByName.PropertyType)
            {
                return propertyByName;
            }
        }

        foreach (var property in list)
        {
            if (type == property.PropertyType &&
                string.Equals(name, property.PropertyName, StringComparison.OrdinalIgnoreCase))
            {
                return property;
            }
        }

        return null;
    }

    /// <summary>
    /// Gets the closest matching <see cref="JsonProperty" /> object, first trying the property at
    /// <paramref name="expectedIndex" />.
    /// </summary>
    /// <remarks>
    /// JSON written by a serializer lists an object's properties in declaration order, and the
    /// reader's name table returns the same string instance the property was created with. So the
    /// property after the previous match is the likely next one, and a reference comparison
    /// confirms it without hashing the name. A few properties ahead are also checked, which
    /// covers the ones a writer omitted for being null or default.
    /// </remarks>
    internal JsonProperty? GetClosestMatchProperty(string name, ref int expectedIndex)
    {
        var end = Math.Min(expectedIndex + 4, list.Count);
        for (var index = expectedIndex; index < end; index++)
        {
            var property = list[index];
            if (ReferenceEquals(property.PropertyName, name))
            {
                expectedIndex = index + 1;
                return property;
            }
        }

        return GetClosestMatchProperty(name);
    }

    bool TryGetProperty(string key, [NotNullWhen(true)] out JsonProperty? item)
    {
        if (Dictionary == null)
        {
            item = default;
            return false;
        }

        return Dictionary.TryGetValue(key, out item);
    }
}