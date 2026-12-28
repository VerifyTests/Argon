// Copyright (c) 2007 James Newton-King. All rights reserved.
// Use of this source code is governed by The MIT License,
// as found in the license.md file.

namespace Argon;

/// <summary>
/// Contract details for a <see cref="System.Type" /> used by the <see cref="JsonSerializer" />.
/// </summary>
public class JsonObjectContract : JsonContainerContract
{
    /// <summary>
    /// Gets or sets the object member serialization.
    /// </summary>
    public MemberSerialization MemberSerialization { get; set; }

    /// <summary>
    /// Gets or sets the missing member handling used when deserializing this object.
    /// </summary>
    public MissingMemberHandling? MissingMemberHandling { get; set; }

    /// <summary>
    /// Gets or sets a value that indicates whether the object's properties are required.
    /// </summary>
    public Required? ItemRequired { get; set; }

    /// <summary>
    /// Gets or sets how the object's properties with null values are handled during serialization and deserialization.
    /// </summary>
    public NullValueHandling? ItemNullValueHandling { get; set; }

    /// <summary>
    /// Gets the object's properties.
    /// </summary>
    public JsonPropertyCollection Properties { get; }

    /// <summary>
    /// Gets a collection of <see cref="JsonProperty" /> instances that define the parameters used with <see cref="JsonObjectContract.OverrideCreator" />.
    /// </summary>
    [field: AllowNull, MaybeNull]
    public JsonPropertyCollection CreatorParameters => field ??= [with(UnderlyingType)];

    /// <summary>
    /// Gets or sets the function used to create the object. When set this function will override <see cref="JsonContract.DefaultCreator" />.
    /// This function is called with a collection of arguments which are defined by the <see cref="JsonObjectContract.CreatorParameters" /> collection.
    /// </summary>
    public ObjectConstructor? OverrideCreator { get; set; }

    internal ObjectConstructor? ParameterizedCreator { get; set; }

    Dictionary<JsonProperty, int>? creatorParameterIndexes;

    /// <summary>
    /// Gets the index of a creator parameter within <see cref="CreatorParameters" />, or -1 when it is not one.
    /// </summary>
    /// <remarks>
    /// Backed by a lookup rather than a scan of <see cref="CreatorParameters" />: the index is needed
    /// once per matched parameter while deserializing, so scanning makes every object built through a
    /// parameterized constructor - records and immutable types - quadratic in its parameter count.
    /// Built on first use because the contract resolver populates <see cref="CreatorParameters" />
    /// after the contract is constructed, and rebuilt if that collection is later changed.
    /// </remarks>
    internal int IndexOfCreatorParameter(JsonProperty property)
    {
        var indexes = creatorParameterIndexes;
        if (indexes == null ||
            indexes.Count != CreatorParameters.Count)
        {
            indexes = new(CreatorParameters.Count);
            for (var index = 0; index < CreatorParameters.Count; index++)
            {
                indexes[CreatorParameters[index]] = index;
            }

            creatorParameterIndexes = indexes;
        }

        return indexes.GetValueOrDefault(property, -1);
    }

    /// <summary>
    /// Gets the constructor parameter that <paramref name="member" /> supplies the value of, for a
    /// member that is serialized with a different name to the parameter.
    /// </summary>
    internal JsonProperty? GetParameterForMember(JsonProperty member)
    {
        foreach (var parameter in CreatorParameters.List)
        {
            if (parameter.ParameterMember == member)
            {
                return parameter;
            }
        }

        return null;
    }

    // null until computed. boxed so that it is published in one write: a contract is shared between
    // threads, and one of them could read the two fields of a bool? while another is setting them
    object? hasRequiredOrDefaultValueProperties;

    internal bool HasRequiredOrDefaultValueProperties =>
        (bool) (hasRequiredOrDefaultValueProperties ??= BoxedPrimitives.Get(FindRequiredOrDefaultValueProperty()));

    bool FindRequiredOrDefaultValueProperty()
    {
        if (ItemRequired.GetValueOrDefault(Required.Default) != Required.Default)
        {
            return true;
        }

        foreach (var property in Properties.List)
        {
            if (property.Required != Required.Default ||
                (property.DefaultValueHandling & DefaultValueHandling.Populate) == DefaultValueHandling.Populate)
            {
                return true;
            }
        }

        return false;
    }

    List<JsonProperty>? presenceRelevantProperties;
    List<JsonProperty>? nonIgnoredProperties;

    // Presence tracking only matters for properties EndProcessProperty can act on: required
    // (directly, or for every property via the ItemRequired / serializer-global Populate
    // fallbacks) or default-value populated. Ignored properties are excluded - the end
    // sweep is a no-op for them.
    internal List<JsonProperty> GetPresenceRelevantProperties(bool globalPopulate)
    {
        if (globalPopulate ||
            ItemRequired.GetValueOrDefault(Required.Default) != Required.Default)
        {
            return nonIgnoredProperties ??= BuildPropertyList(requireRelevance: false);
        }

        return presenceRelevantProperties ??= BuildPropertyList(requireRelevance: true);
    }

    List<JsonProperty> BuildPropertyList(bool requireRelevance)
    {
        var list = new List<JsonProperty>();
        foreach (var property in Properties.List)
        {
            if (property.Ignored)
            {
                continue;
            }

            if (requireRelevance &&
                property.Required == Required.Default &&
                (property.DefaultValueHandling & DefaultValueHandling.Populate) != DefaultValueHandling.Populate)
            {
                continue;
            }

            list.Add(property);
        }

        return list;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="JsonObjectContract" /> class.
    /// </summary>
    [RequiresUnreferencedCode(MiscellaneousUtils.TrimWarning)]
    [RequiresDynamicCode(MiscellaneousUtils.AotWarning)]
    public JsonObjectContract(Type underlyingType)
        : base(underlyingType)
    {
        ContractType = JsonContractType.Object;

        Properties = [with(UnderlyingType)];
    }

#pragma warning disable SYSLIB0050
    internal object GetUninitializedObject() =>
        FormatterServices.GetUninitializedObject(NonNullableUnderlyingType);
#pragma warning restore SYSLIB0050
}
