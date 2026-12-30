// Copyright (c) 2007 James Newton-King. All rights reserved.
// Use of this source code is governed by The MIT License,
// as found in the license.md file.

namespace Argon;

/// <summary>
/// Reflected metadata for a C# union type.
/// </summary>
/// <remarks>
/// The C# compiler applies <c>System.Runtime.CompilerServices.UnionAttribute</c> to a union
/// declaration, but the attribute definition comes from either the target framework or a polyfill
/// compiled into the declaring assembly. Every assembly can therefore hold its own distinct copy of
/// the attribute, so the marker is matched by full name rather than through a compile time type
/// reference. For the same reason the active case is read through the conventional public
/// <c>object Value</c> property instead of through <c>IUnion</c>, which the compiler documents as
/// optional.
/// </remarks>
[RequiresUnreferencedCode(MiscellaneousUtils.TrimWarning)]
[RequiresDynamicCode(MiscellaneousUtils.AotWarning)]
class UnionInfo
{
    const string unionAttributeName = "UnionAttribute";
    const string unionAttributeFullName = "System.Runtime.CompilerServices.UnionAttribute";
    const string valuePropertyName = "Value";

    static readonly ThreadSafeStore<Type, bool> isUnionCache = new(DetectUnion);
    static readonly ThreadSafeStore<Type, UnionInfo> infoCache = new(Create);

    /// <summary>
    /// The JSON shapes a union case can be read from, used to match an incoming payload to a case.
    /// </summary>
    [Flags]
    public enum Shape
    {
        Object = 1,
        Array = 2,
        String = 4,
        Number = 8,
        Boolean = 16,
        Any = Object | Array | String | Number | Boolean
    }

    public record Case(Type CaseType, bool AcceptsNull, ObjectConstructor Constructor)
    {
        // only for a union that is kept on a contract, since another resolver has another contract
        JsonContract? contract;

        public JsonContract GetContract(JsonSerializer serializer) =>
            contract ??= serializer.ResolveContract(CaseType);
    }

    public static bool IsUnion(Type type) =>
        isUnionCache.Get(type);

    public static UnionInfo Get(Type type) =>
        infoCache.Get(type);

    /// <summary>
    /// The union with the contracts of its cases. It is kept on the contract of the union, so that the contracts
    /// are not looked up again for every value that is read.
    /// </summary>
    public static UnionInfo Get(Type type, JsonSerializer serializer)
    {
        var contract = serializer.ResolveContract(type);
        return contract.UnionInfo ??= Get(type).Copy();
    }

    UnionInfo Copy() =>
        new(
            unionType,
            Cases
                .Select(_ => new Case(_.CaseType, _.AcceptsNull, _.Constructor))
                .ToList(),
            valueAccessor);

    static bool DetectUnion(Type type)
    {
        foreach (var data in type.GetCustomAttributesData())
        {
            var attributeType = data.AttributeType;
            // Name is compared before FullName because FullName allocates for constructed and nested types
            if (attributeType is {Name: unionAttributeName, FullName: unionAttributeFullName})
            {
                return true;
            }
        }

        return false;
    }

    static UnionInfo Create(Type unionType)
    {
        var cases = new List<Case>();
        var nullability = new NullabilityInfoContext();

        foreach (var constructor in unionType.GetConstructors(BindingFlags.Public | BindingFlags.Instance))
        {
            var parameters = constructor.GetParameters();
            if (parameters.Length != 1)
            {
                continue;
            }

            var parameter = parameters[0];
            var caseType = parameter.ParameterType;
            if (caseType.IsByRef ||
                caseType.GetCustomAttribute<CompilerGeneratedAttribute>() != null ||
                cases.Any(_ => _.CaseType == caseType))
            {
                continue;
            }

            cases.Add(
                new(
                    caseType,
                    AcceptsNull(parameter, caseType, nullability),
                    DelegateFactory.CreateParameterizedConstructor(constructor)));
        }

        SortMostDerivedFirst(cases);

        return new(unionType, cases, FindValueAccessor(unionType));
    }

    static bool AcceptsNull(ParameterInfo parameter, Type caseType, NullabilityInfoContext nullability)
    {
        if (Nullable.GetUnderlyingType(caseType) != null)
        {
            return true;
        }

        if (caseType.IsValueType)
        {
            return false;
        }

        return nullability.Create(parameter).WriteState != NullabilityState.NotNull;
    }

    // a case whose type derives from another case's type has to be considered first, so that the
    // nearest declared case wins when a value satisfies more than one of them
    static void SortMostDerivedFirst(List<Case> cases)
    {
        for (var index = 0; index < cases.Count; index++)
        {
            for (var candidate = index + 1; candidate < cases.Count; candidate++)
            {
                var current = cases[index].CaseType;
                var other = cases[candidate].CaseType;
                if (current != other &&
                    current.IsAssignableFrom(other))
                {
                    (cases[index], cases[candidate]) = (cases[candidate], cases[index]);
                }
            }
        }
    }

    static Func<object, object?>? FindValueAccessor(Type unionType)
    {
        var property = unionType.GetProperty(valuePropertyName, BindingFlags.Public | BindingFlags.Instance);
        if (property == null ||
            property.PropertyType != typeof(object) ||
            property.GetMethod is not {IsPublic: true} ||
            property.GetIndexParameters().Length > 0)
        {
            return null;
        }

        return DelegateFactory.CreateGet<object>(property);
    }

    readonly Type unionType;
    readonly Func<object, object?>? valueAccessor;

    UnionInfo(Type unionType, List<Case> cases, Func<object, object?>? valueAccessor)
    {
        this.unionType = unionType;
        this.valueAccessor = valueAccessor;
        Cases = cases;
        NullCase = cases.FirstOrDefault(_ => _.AcceptsNull);
    }

    public List<Case> Cases { get; }

    /// <summary>
    /// The first case that can hold a null payload, or <c>null</c> when no case accepts one.
    /// </summary>
    public Case? NullCase { get; }

    public object? GetValue(object union)
    {
        if (valueAccessor == null)
        {
            throw new JsonSerializationException($"Union type '{unionType}' does not expose a public 'object Value' property so its value cannot be read.");
        }

        return valueAccessor(union);
    }

    /// <summary>
    /// The nearest case that can hold a value of the given runtime type.
    /// </summary>
    public Case? FindCase(Type valueType)
    {
        foreach (var unionCase in Cases)
        {
            var caseType = unionCase.CaseType;
            if (caseType.IsAssignableFrom(valueType) ||
                Nullable.GetUnderlyingType(caseType) == valueType)
            {
                return unionCase;
            }
        }

        return null;
    }

    /// <summary>
    /// The first case holding a union that, itself or through another union, can hold a value of the given runtime type.
    /// </summary>
    public Case? FindNestedCase(Type valueType, JsonSerializer serializer)
    {
        foreach (var unionCase in Cases)
        {
            if (FindNestedCases(unionCase, serializer) is { } nestedCases &&
                nestedCases.Any(_ => _.CaseType.IsAssignableFrom(valueType) || Nullable.GetUnderlyingType(_.CaseType) == valueType))
            {
                return unionCase;
            }
        }

        return null;
    }

    /// <summary>
    /// The case holding the closed type hierarchy that the type discriminator of the payload belongs
    /// to, or <c>null</c> when discriminators are not inferred or no hierarchy has it.
    /// </summary>
    public Case? FindClosedCase(JObject payload, JsonSerializer serializer)
    {
        if (serializer.InferClosedTypePolymorphism != true ||
            GetMetadataProperty(payload, JsonTypeReflector.TypePropertyName, serializer) is not JValue {Type: JTokenType.String, Value: string discriminator})
        {
            return null;
        }

        var candidates = new List<Case>();
        foreach (var unionCase in Cases)
        {
            // when one hierarchy is nested in another, the nearest case is the one that was written
            if (ClosedTypeInfo.Find(unionCase.CaseType) is { } closedInfo &&
                closedInfo.TryGetType(discriminator, out var type) &&
                FindCase(type) == unionCase)
            {
                candidates.Add(unionCase);
            }
        }

        if (candidates.Count == 0)
        {
            foreach (var unionCase in Cases)
            {
                if (FindNestedCases(unionCase, serializer) is { } nestedCases &&
                    nestedCases.Any(nestedCase => ClosedTypeInfo.Find(nestedCase.CaseType)?.TryGetType(discriminator, out _) == true))
                {
                    candidates.Add(unionCase);
                }
            }
        }

        if (candidates.Count > 1)
        {
            return ResolveStructurally(payload, candidates, serializer, discriminator);
        }

        return candidates.FirstOrDefault();
    }

    /// <summary>
    /// Reads a metadata property the same way the serializer would: anywhere in the object when
    /// reading ahead, otherwise only from the run of metadata properties at its start.
    /// </summary>
    public static JToken? GetMetadataProperty(JObject payload, string name, JsonSerializer serializer)
    {
        var handling = serializer.MetadataPropertyHandling;
        if (handling == MetadataPropertyHandling.Ignore)
        {
            return null;
        }

        if (handling == MetadataPropertyHandling.ReadAhead)
        {
            return payload[name];
        }

        for (var property = FirstProperty(payload); property != null; property = NextProperty(property))
        {
            if (property.Name == name)
            {
                return property.Value;
            }

            if (!IsMetadataName(property.Name))
            {
                break;
            }
        }

        return null;
    }

    // JObject.Properties allocates an iterator
    static JProperty? FirstProperty(JObject payload) =>
        (JProperty?) payload.First;

    static JProperty? NextProperty(JProperty property) =>
        (JProperty?) property.Next;

    static bool IsMetadataName(string name) =>
        name is
            JsonTypeReflector.TypePropertyName or
            JsonTypeReflector.IdPropertyName or
            JsonTypeReflector.RefPropertyName or
            JsonTypeReflector.ArrayValuesPropertyName;

    /// <summary>
    /// The shape of the value that the reader is at, or <c>null</c> when it is not a plain string, number or boolean.
    /// </summary>
    public static Shape? GetScalarShape(JsonReader reader) =>
        (reader.TokenType, reader.Value) switch
        {
            (JsonToken.String, string) => Shape.String,
            (JsonToken.Integer, long) or (JsonToken.Float, double or decimal) => Shape.Number,
            (JsonToken.Boolean, bool) => Shape.Boolean,
            _ => null
        };

    /// <summary>
    /// Whether the value that the reader is at can be read as the case type. Otherwise it has to be read again,
    /// since a typed read, such as <see cref="JsonReader.ReadAsDateTime" />, converts it in another way.
    /// </summary>
    public static bool CanReadInPlace(object? value, Case unionCase, JsonSerializer serializer)
    {
        var contract = unionCase.GetContract(serializer);
        if (GetReadConverter(contract, serializer) != null)
        {
            return true;
        }

        // the value is copied to a token either way
        if (contract.ContractType == JsonContractType.Linq)
        {
            return false;
        }

        return contract.InternalReadType switch
        {
            ReadType.Read or ReadType.ReadAsInt64 => true,
            ReadType.ReadAsString => value is string,
            ReadType.ReadAsBoolean => value is bool,
            ReadType.ReadAsInt32 => value is >= (long) int.MinValue and <= (long) int.MaxValue,
            ReadType.ReadAsDouble => value is double or long,
            // a larger double does not fit in a decimal
            ReadType.ReadAsDecimal => value is decimal or long or >= -1e28 and <= 1e28,
            _ => false
        };
    }

    public Case ResolveCase(JToken token, JsonSerializer serializer)
    {
        if (token is not JObject payload)
        {
            return ResolveCase(GetShape(token.Type), (token as JValue)?.Value, serializer);
        }

        // an array written with reference or type metadata is wrapped in an object holding $values
        if (GetMetadataProperty(payload, JsonTypeReflector.ArrayValuesPropertyName, serializer) is JArray)
        {
            return ResolveCase(Shape.Array, null, serializer);
        }

        var unionCase = FindByShape(Shape.Object, false, serializer, out var candidates);
        if (candidates != null)
        {
            return ResolveStructurally(payload, candidates, serializer);
        }

        return unionCase;
    }

    public Case ResolveCase(Shape shape, object? value, JsonSerializer serializer)
    {
        var isNonFinite = value is string text &&
                          (text == JsonConvert.NaN ||
                           text == JsonConvert.PositiveInfinity ||
                           text == JsonConvert.NegativeInfinity);

        var unionCase = FindByShape(shape, isNonFinite, serializer, out var candidates);
        if (candidates != null)
        {
            throw new JsonSerializationException($"Multiple cases of union type '{unionType}' are serialized as a JSON {ShapeName(shape)} so the payload is ambiguous. Candidates: {CaseNames(candidates)}.");
        }

        return unionCase;
    }

    // the first case that is read from the shape. candidates is only set when there are others
    Case FindByShape(Shape shape, bool isNonFinite, JsonSerializer serializer, out List<Case>? candidates)
    {
        candidates = null;
        Case? first = null;
        foreach (var unionCase in Cases)
        {
            if ((GetCaseShape(unionCase, serializer, isNonFinite) & shape) == 0)
            {
                continue;
            }

            if (first == null)
            {
                first = unionCase;
                continue;
            }

            candidates ??= [first];
            candidates.Add(unionCase);
        }

        if (first == null)
        {
            throw new JsonSerializationException($"No case of union type '{unionType}' is serialized as a JSON {ShapeName(shape)}. Cases: {CaseNames(Cases)}.");
        }

        return first;
    }

    static string ShapeName(Shape shape) =>
        shape.ToString().ToLowerInvariant();

    // several cases share the object shape, so they are told apart by comparing the payload's
    // property names against each candidate's resolved properties. with a discriminator those are the
    // properties of the derived type it selects
    Case ResolveStructurally(JObject payload, List<Case> candidates, JsonSerializer serializer, string? discriminator = null)
    {
        Case? best = null;
        var bestFit = Fit.None;
        var bestMatched = 0;
        var tied = false;

        foreach (var unionCase in candidates)
        {
            var (fit, matched) = GetFit(payload, unionCase, serializer, discriminator);
            if (fit == Fit.None ||
                fit < bestFit)
            {
                continue;
            }

            if (fit > bestFit ||
                matched > bestMatched)
            {
                best = unionCase;
                bestFit = fit;
                bestMatched = matched;
                tied = false;
            }
            else if (matched == bestMatched)
            {
                tied = true;
            }
        }

        if (best == null)
        {
            throw new JsonSerializationException($"No case of union type '{unionType}' has properties matching the JSON object. Candidates: {CaseNames(candidates)}.");
        }

        if (tied)
        {
            throw new JsonSerializationException($"The JSON object matches multiple cases of union type '{unionType}' equally well. Candidates: {CaseNames(candidates)}.");
        }

        return best;
    }

    /// <summary>
    /// How specific the match between a JSON object and a case is, from least to most.
    /// </summary>
    enum Fit
    {
        /// <summary>The object has a property that the case does not have.</summary>
        None,

        /// <summary>The case takes any property, as a dictionary does.</summary>
        AnyProperty,

        /// <summary>A case of a nested union has every property.</summary>
        NestedProperties,

        /// <summary>The case has every property.</summary>
        Properties
    }

    (Fit Fit, int Matched) GetFit(JObject payload, Case unionCase, JsonSerializer serializer, string? discriminator)
    {
        if (FindNestedCases(unionCase, serializer) is not { } nestedCases)
        {
            return GetTypeFit(payload, unionCase, serializer, discriminator);
        }

        var bestFit = Fit.None;
        var bestMatched = 0;
        foreach (var nestedCase in nestedCases)
        {
            if ((GetTypeShape(nestedCase, serializer, false) & Shape.Object) == 0)
            {
                continue;
            }

            var (fit, matched) = GetTypeFit(payload, nestedCase, serializer, discriminator);
            if (fit > bestFit ||
                fit == bestFit && matched > bestMatched)
            {
                bestFit = fit;
                bestMatched = matched;
            }
        }

        if (bestFit == Fit.Properties)
        {
            return (Fit.NestedProperties, bestMatched);
        }

        return (bestFit, bestMatched);
    }

    static (Fit Fit, int Matched) GetTypeFit(JObject payload, Case unionCase, JsonSerializer serializer, string? discriminator)
    {
        JsonContract typeContract;
        if (discriminator != null &&
            ClosedTypeInfo.Find(unionCase.CaseType) is { } closedInfo &&
            closedInfo.TryGetType(discriminator, out var derivedType))
        {
            typeContract = serializer.ResolveContract(derivedType);
        }
        else
        {
            typeContract = unionCase.GetContract(serializer);
        }

        // a case read by a converter has no property names to compare against
        if (typeContract is not JsonObjectContract contract ||
            GetReadConverter(contract, serializer) != null)
        {
            return (Fit.AnyProperty, 0);
        }

        var matched = 0;
        var readMetadata = serializer.MetadataPropertyHandling != MetadataPropertyHandling.Ignore;
        for (var property = FirstProperty(payload); property != null; property = NextProperty(property))
        {
            // $id, $type and the like describe the payload rather than belong to a case
            if (readMetadata &&
                IsMetadataName(property.Name))
            {
                continue;
            }

            var match = contract.Properties.GetClosestMatchProperty(property.Name);
            if (match == null)
            {
                if (unionCase.CaseType == typeof(object))
                {
                    return (Fit.AnyProperty, 0);
                }

                return (Fit.None, 0);
            }

            // an ignored property is not written, so it says nothing about the case
            if (!match.Ignored)
            {
                matched++;
            }
        }

        return (Fit.Properties, matched);
    }

    static UnionInfo? FindNestedUnion(Case unionCase, JsonSerializer serializer)
    {
        var contract = unionCase.GetContract(serializer);
        return FindNestedUnion(contract, GetReadConverter(contract, serializer), serializer);
    }

    static UnionInfo? FindNestedUnion(JsonContract contract, JsonConverter? converter, JsonSerializer serializer)
    {
        if (converter is UnionConverter &&
            IsUnion(contract.NonNullableUnderlyingType))
        {
            return Get(contract.NonNullableUnderlyingType, serializer);
        }

        return null;
    }

    /// <summary>
    /// The cases of the union that a case holds, including those of the unions nested in that one, or <c>null</c>
    /// when the case is not a union. A union that is nested in itself adds no cases.
    /// </summary>
    List<Case>? FindNestedCases(Case unionCase, JsonSerializer serializer)
    {
        if (FindNestedUnion(unionCase, serializer) is not { } nested)
        {
            return null;
        }

        return GetNestedCases(nested, serializer);
    }

    List<Case> GetNestedCases(UnionInfo nested, JsonSerializer serializer)
    {
        var cases = new List<Case>();
        var unions = new List<UnionInfo>
        {
            this
        };
        AddUnion(unions, nested);

        for (var index = 1; index < unions.Count; index++)
        {
            foreach (var unionCase in unions[index].Cases)
            {
                if (FindNestedUnion(unionCase, serializer) is { } union)
                {
                    AddUnion(unions, union);
                    continue;
                }

                cases.Add(unionCase);
            }
        }

        return cases;
    }

    // compared by type, since a resolver that does not keep its contracts has a new union every time
    static void AddUnion(List<UnionInfo> unions, UnionInfo union)
    {
        foreach (var item in unions)
        {
            if (item.unionType == union.unionType)
            {
                return;
            }
        }

        unions.Add(union);
    }

    static string CaseNames(List<Case> cases) =>
        string.Join(", ", cases.Select(_ => $"'{_.CaseType}'"));

    static Shape GetShape(JTokenType tokenType) =>
        tokenType switch
        {
            JTokenType.Array => Shape.Array,
            JTokenType.Integer or JTokenType.Float => Shape.Number,
            JTokenType.Boolean => Shape.Boolean,
            JTokenType.String or JTokenType.Date or JTokenType.Guid or JTokenType.Uri or JTokenType.TimeSpan or JTokenType.Bytes => Shape.String,
            _ => Shape.Object
        };

    static JsonConverter? GetReadConverter(JsonContract contract, JsonSerializer serializer)
    {
        var converter = contract.Converter ??
                        serializer.GetMatchingConverter(contract.UnderlyingType) ??
                        contract.InternalConverter;
        if (converter is {CanRead: true})
        {
            return converter;
        }

        return null;
    }

    Shape GetCaseShape(Case unionCase, JsonSerializer serializer, bool isNonFinite)
    {
        var contract = unionCase.GetContract(serializer);
        var converter = GetReadConverter(contract, serializer);
        if (FindNestedUnion(contract, converter, serializer) is not { } nested)
        {
            return GetTypeShape(contract, converter, isNonFinite);
        }

        Shape shape = 0;
        foreach (var nestedCase in GetNestedCases(nested, serializer))
        {
            shape |= GetTypeShape(nestedCase, serializer, isNonFinite);
        }

        return shape;
    }

    static Shape GetTypeShape(Case unionCase, JsonSerializer serializer, bool isNonFinite)
    {
        var contract = unionCase.GetContract(serializer);
        return GetTypeShape(contract, GetReadConverter(contract, serializer), isNonFinite);
    }

    static Shape GetTypeShape(JsonContract contract, JsonConverter? converter, bool isNonFinite)
    {
        var type = contract.NonNullableUnderlyingType;

        if (converter is StringEnumConverter &&
            type.IsEnum)
        {
            return Shape.String | Shape.Number;
        }

        // a converter decides its own JSON, so nothing can be assumed about the shape it reads
        if (converter != null ||
            type == typeof(object))
        {
            return Shape.Any;
        }

        switch (contract.ContractType)
        {
            case JsonContractType.Array:
                return Shape.Array;
            case JsonContractType.Object:
            case JsonContractType.Dictionary:
            case JsonContractType.Dynamic:
                return Shape.Object;
            case JsonContractType.String:
                return Shape.String;
            case JsonContractType.Linq:
                return GetLinqShape(type);
        }

        // NaN and the infinities are written as strings, so those strings select a floating
        // point case. no other string does
        if (isNonFinite &&
            IsFloatingPoint(type))
        {
            return Shape.String;
        }

        return GetPrimitiveShape((JsonPrimitiveContract) contract);
    }

    static bool IsFloatingPoint(Type type)
    {
#if NET6_0_OR_GREATER
        if (type == typeof(Half))
        {
            return true;
        }
#endif

        return type == typeof(double) ||
               type == typeof(float);
    }

    static Shape GetLinqShape(Type type)
    {
        if (type == typeof(JObject))
        {
            return Shape.Object;
        }

        if (type == typeof(JArray))
        {
            return Shape.Array;
        }

        return Shape.Any;
    }

    static Shape GetPrimitiveShape(JsonPrimitiveContract contract)
    {
        if (contract.NonNullableUnderlyingType.IsEnum)
        {
            return Shape.Number;
        }

        // the contract's code rather than the type's, since it has byte memory as bytes
        return contract.TypeCode switch
        {
            PrimitiveTypeCode.Boolean or PrimitiveTypeCode.BooleanNullable => Shape.Boolean,
            PrimitiveTypeCode.Char or PrimitiveTypeCode.CharNullable or
                PrimitiveTypeCode.DateTime or PrimitiveTypeCode.DateTimeNullable or
                PrimitiveTypeCode.DateTimeOffset or PrimitiveTypeCode.DateTimeOffsetNullable or
                PrimitiveTypeCode.Guid or PrimitiveTypeCode.GuidNullable or
                PrimitiveTypeCode.TimeSpan or PrimitiveTypeCode.TimeSpanNullable or
                PrimitiveTypeCode.Uri or PrimitiveTypeCode.String or
                PrimitiveTypeCode.Bytes => Shape.String,
            _ => Shape.Number
        };
    }
}
