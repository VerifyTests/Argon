// Copyright (c) 2007 James Newton-King. All rights reserved.
// Use of this source code is governed by The MIT License,
// as found in the license.md file.

namespace Argon;

/// <summary>
/// Represents a token that can contain other tokens.
/// </summary>
public abstract class JContainer :
    JToken,
    IList<JToken>
{
    /// <summary>
    /// Gets the container's children tokens.
    /// </summary>
    protected abstract IList<JToken> ChildrenTokens { get; }

    internal JContainer()
    {
    }

    internal JContainer(JContainer other) :
        this()
    {
        // indexed loop: enumerating the container goes through IList<JToken> and
        // boxes an enumerator per cloned container
        var children = other.ChildrenTokens;
        for (var i = 0; i < children.Count; i++)
        {
            TryAddInternal(i, children[i], false);
        }

        SetLineInfo(other, null);
    }

    /// <summary>
    /// Gets a value indicating whether this token has child tokens.
    /// </summary>
    public override bool HasValues => ChildrenTokens.Count > 0;

    internal bool ContentsEqual(JContainer container)
    {
        if (container == this)
        {
            return true;
        }

        var t1 = ChildrenTokens;
        var t2 = container.ChildrenTokens;

        if (t1.Count != t2.Count)
        {
            return false;
        }

        for (var i = 0; i < t1.Count; i++)
        {
            if (!t1[i].DeepEquals(t2[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Get the first child token of this token.
    /// </summary>
    public override JToken? First
    {
        get
        {
            var children = ChildrenTokens;
            return children.Count > 0 ? children[0] : null;
        }
    }

    /// <summary>
    /// Get the last child token of this token.
    /// </summary>
    public override JToken? Last
    {
        get
        {
            var children = ChildrenTokens;
            var count = children.Count;
            return count > 0 ? children[count - 1] : null;
        }
    }

    /// <summary>
    /// Returns a collection of the child tokens of this token, in document order.
    /// </summary>
    /// <returns>
    /// An <see cref="IEnumerable{T}" /> of <see cref="JToken" /> containing the child tokens of this <see cref="JToken" />, in document order.
    /// </returns>
    public override JEnumerable<JToken> Children() =>
        new(ChildrenTokens);

    /// <summary>
    /// Returns a collection of the child values of this token, in document order.
    /// </summary>
    /// <typeparam name="T">The type to convert the values to.</typeparam>
    /// <returns>
    /// A <see cref="IEnumerable{T}" /> containing the child values of this <see cref="JToken" />, in document order.
    /// </returns>
    public override IEnumerable<T?> Values<T>()
        where T : default =>
        ChildrenTokens.Convert<JToken, T>();

    /// <summary>
    /// Returns a collection of the descendant tokens for this token in document order.
    /// </summary>
    /// <returns>An <see cref="IEnumerable{T}" /> of <see cref="JToken" /> containing the descendant tokens of the <see cref="JToken" />.</returns>
    public IEnumerable<JToken> Descendants() =>
        GetDescendants(false);

    /// <summary>
    /// Returns a collection of the tokens that contain this token, and all descendant tokens of this token, in document order.
    /// </summary>
    /// <returns>An <see cref="IEnumerable{T}" /> of <see cref="JToken" /> containing this token, and all the descendant tokens of the <see cref="JToken" />.</returns>
    public IEnumerable<JToken> DescendantsAndSelf() =>
        GetDescendants(true);

    IEnumerable<JToken> GetDescendants(bool self)
    {
        if (self)
        {
            yield return this;
        }

        // a single iterator for the whole traversal instead of nested iterators per container depth
        var walker = new DescendantWalker(this);
        while (walker.MoveNext())
        {
            yield return walker.Current!;
        }
    }

    internal static bool IsMultiContent([NotNullWhen(true)] object? content) =>
        content is
            IEnumerable and
            not string and
            not JToken and
            not byte[];

    JToken EnsureParentToken(JToken? item, bool skipParentCheck)
    {
        if (item == null)
        {
            return JValue.CreateNull();
        }

        if (skipParentCheck)
        {
            return item;
        }

        // to avoid a token having multiple parents or creating a recursive loop, create a copy if...
        // the item already has a parent
        // the item is being added to itself
        // the item is being added to the root parent of itself
        if (item.Parent != null || item == this || (item.HasValues && Root == item))
        {
            item = item.CloneToken();
        }

        return item;
    }

    internal abstract int IndexOfItem(JToken? item);

    internal virtual bool InsertItem(int index, JToken? item, bool skipParentCheck)
    {
        var children = ChildrenTokens;

        if (index > children.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index), "Index must be within the bounds of the List.");
        }

        item = EnsureParentToken(item, skipParentCheck);

        var previous = index == 0 ? null : children[index - 1];
        // haven't inserted new token yet so next token is still at the inserting index
        var next = index == children.Count ? null : children[index];

        // skipParentCheck is only set by the writer, which has already checked there is no
        // property with the same name, so JObject can skip hashing the name a second time
        ValidateToken(item, null, skipParentCheck);

        item.Parent = this;

        item.Previous = previous;
        previous?.Next = item;

        item.Next = next;
        next?.Previous = item;

        children.Insert(index, item);

        return true;
    }

    internal virtual void RemoveItemAt(int index)
    {
        var children = ChildrenTokens;

        if (index < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(index), "Index is less than 0.");
        }

        if (index >= children.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index), "Index is equal to or greater than Count.");
        }

        var item = children[index];
        var previous = index == 0 ? null : children[index - 1];
        var next = index == children.Count - 1 ? null : children[index + 1];

        previous?.Next = next;

        next?.Previous = previous;

        item.Parent = null;
        item.Previous = null;
        item.Next = null;

        children.RemoveAt(index);
    }

    internal virtual bool RemoveItem(JToken? item)
    {
        if (item != null)
        {
            var index = IndexOfItem(item);
            if (index >= 0)
            {
                RemoveItemAt(index);
                return true;
            }
        }

        return false;
    }

    internal virtual JToken GetItem(int index) =>
        ChildrenTokens[index];

    internal virtual void SetItem(int index, JToken? item)
    {
        var children = ChildrenTokens;

        if (index < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(index), "Index is less than 0.");
        }

        if (index >= children.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index), "Index is equal to or greater than Count.");
        }

        var existing = children[index];

        if (IsTokenUnchanged(existing, item))
        {
            return;
        }

        item = EnsureParentToken(item, false);

        ValidateToken(item, existing, false);

        var previous = index == 0 ? null : children[index - 1];
        var next = index == children.Count - 1 ? null : children[index + 1];

        item.Parent = this;

        item.Previous = previous;
        previous?.Next = item;

        item.Next = next;
        next?.Previous = item;

        children[index] = item;

        existing.Parent = null;
        existing.Previous = null;
        existing.Next = null;
    }

    internal virtual void ClearItems()
    {
        // indexed loop: children is interface typed, so foreach boxes an enumerator
        var children = ChildrenTokens;

        for (var i = 0; i < children.Count; i++)
        {
            var item = children[i];
            item.Parent = null;
            item.Previous = null;
            item.Next = null;
        }

        children.Clear();
    }

    internal virtual void ReplaceItem(JToken existing, JToken replacement)
    {
        if (existing.Parent != this)
        {
            return;
        }

        var index = IndexOfItem(existing);
        SetItem(index, replacement);
    }

    internal virtual bool ContainsItem(JToken? item) =>
        IndexOfItem(item) != -1;

    internal virtual void CopyItemsTo(Array array, int arrayIndex)
    {
        if (arrayIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(arrayIndex), "arrayIndex is less than 0.");
        }

        if (arrayIndex >= array.Length && arrayIndex != 0)
        {
            throw new ArgumentException("arrayIndex is equal to or greater than the length of array.");
        }

        if (Count > array.Length - arrayIndex)
        {
            throw new ArgumentException("The number of elements in the source JObject is greater than the available space from arrayIndex to the end of the destination array.");
        }

        var children = ChildrenTokens;
        for (var i = 0; i < children.Count; i++)
        {
            array.SetValue(children[i], arrayIndex + i);
        }
    }

    internal static bool IsTokenUnchanged(JToken currentValue, JToken? newValue)
    {
        if (currentValue is not JValue value)
        {
            return false;
        }

        if (newValue == null)
        {
            // null will get turned into a JValue of type null
            return value.Type == JTokenType.Null;
        }

        // not compared with Equals, since values that are written differently can be equal, such as
        // two dates with a different DateTimeKind
        return ReferenceEquals(value, newValue);
    }

    /// <param name="skipDuplicateNameCheck">
    /// Set when the caller guarantees the token can not collide with an existing one. Only
    /// <see cref="JObject" /> acts on it, to skip its duplicate property name check.
    /// </param>
    internal virtual void ValidateToken(JToken o, JToken? existing, bool skipDuplicateNameCheck)
    {
        if (o.Type == JTokenType.Property)
        {
            throw new ArgumentException($"Can not add {o.GetType()} to {GetType()}.");
        }
    }

    /// <summary>
    /// Adds the specified content as children of this <see cref="JToken" />.
    /// </summary>
    /// <param name="content">The content to be added.</param>
    public virtual void Add(object? content) =>
        TryAddInternal(ChildrenTokens.Count, content, false);

    internal bool TryAdd(object? content) =>
        TryAddInternal(ChildrenTokens.Count, content, false);

    internal void AddAndSkipParentCheck(JToken token) =>
        TryAddInternal(ChildrenTokens.Count, token, true);

    // content read from a reader is always a new token with no parent, so it can go straight to
    // InsertItem. Add first has to work out whether its argument is a token, a value to wrap or a
    // collection to expand, which is several type checks for every token loaded
    void AddLoaded(JToken token) =>
        InsertItem(ChildrenTokens.Count, token, false);

    /// <summary>
    /// Adds the specified content as the first children of this <see cref="JToken" />.
    /// </summary>
    /// <param name="content">The content to be added.</param>
    public void AddFirst(object? content) =>
        TryAddInternal(0, content, false);

    internal bool TryAddInternal(int index, object? content, bool skipParentCheck)
    {
        if (IsMultiContent(content))
        {
            var enumerable = (IEnumerable) content;

            var multiIndex = index;
            foreach (var c in enumerable)
            {
                // an item can itself be an enumerable, which adds any number of tokens
                var count = ChildrenTokens.Count;
                TryAddInternal(multiIndex, c, skipParentCheck);
                multiIndex += ChildrenTokens.Count - count;
            }

            return true;
        }

        var item = CreateFromContent(content);

        return InsertItem(index, item, skipParentCheck);
    }

    internal static JToken CreateFromContent(object? content)
    {
        if (content is JToken token)
        {
            return token;
        }

        return new JValue(content);
    }

    /// <summary>
    /// Creates a <see cref="JsonWriter" /> that can be used to add tokens to the <see cref="JToken" />.
    /// </summary>
    /// <returns>A <see cref="JsonWriter" /> that is ready to have content written to it.</returns>
    public JsonWriter CreateWriter() =>
        new JTokenWriter(this);

    /// <summary>
    /// Replaces the child nodes of this token with the specified content.
    /// </summary>
    public void ReplaceAll(object content)
    {
        // read before the items are removed, since the content can come from this container
        var newContent = ReadContent(content);
        ClearItems();
        Add(newContent);
    }

    object? ReadContent(object? content)
    {
        if (IsMultiContent(content))
        {
            var items = new List<object?>();
            foreach (var item in (IEnumerable) content)
            {
                items.Add(ReadContent(item));
            }

            return items;
        }

        if (content is JContainer container &&
            IsSelfOrAncestor(container))
        {
            return container.CloneToken();
        }

        return content;
    }

    bool IsSelfOrAncestor(JContainer container)
    {
        for (var current = this; current != null; current = current.Parent)
        {
            if (current == container)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Removes the child nodes from this token.
    /// </summary>
    public void RemoveAll() =>
        ClearItems();

    internal void ReadTokenFrom(JsonReader reader, JsonLoadSettings? options)
    {
        var startDepth = reader.Depth;

        if (!reader.Read())
        {
            throw JsonReaderException.Create(reader, $"Error reading {GetType().Name} from JsonReader.");
        }

        ReadContentFrom(reader, options);

        var endDepth = reader.Depth;

        if (endDepth > startDepth)
        {
            throw JsonReaderException.Create(reader, $"Unexpected end of content while loading {GetType().Name}.");
        }
    }

    void ReadContentFrom(JsonReader r, JsonLoadSettings? settings)
    {
        var lineInfo = r as IJsonLineInfo;

        var parent = this;

        do
        {
            if (parent is JProperty {Value: not null} parentProperty)
            {
                if (parentProperty == this)
                {
                    return;
                }

                parent = parentProperty.Parent;
            }

            MiscellaneousUtils.Assert(parent != null);

            switch (r.TokenType)
            {
                case JsonToken.None:
                    // new reader. move to actual content
                    break;
                case JsonToken.StartArray:
                    var a = new JArray();
                    a.SetLineInfo(lineInfo, settings);
                    parent.AddLoaded(a);
                    parent = a;
                    break;

                case JsonToken.EndArray:
                    if (parent == this)
                    {
                        return;
                    }

                    parent = parent.Parent;
                    break;
                case JsonToken.StartObject:
                    var o = new JObject();
                    o.SetLineInfo(lineInfo, settings);
                    parent.AddLoaded(o);
                    parent = o;
                    break;
                case JsonToken.EndObject:
                    if (parent == this)
                    {
                        return;
                    }

                    parent = parent.Parent;
                    break;
                case JsonToken.String:
                case JsonToken.Integer:
                case JsonToken.Float:
                case JsonToken.Date:
                case JsonToken.Boolean:
                case JsonToken.Bytes:
                    var value = r.Value;
                    // for the typical value shapes the token type already determines the
                    // JTokenType, skipping the type-test ladder in the JValue(object) ctor;
                    // unusual shapes (custom readers) keep the general path
                    var knownType = r.TokenType switch
                    {
                        JsonToken.String when value is string => JTokenType.String,
                        JsonToken.Integer when value is long or int or ulong or BigInteger => JTokenType.Integer,
                        JsonToken.Float when value is double or decimal or float => JTokenType.Float,
                        JsonToken.Date when value is DateTime or DateTimeOffset => JTokenType.Date,
                        JsonToken.Boolean when value is bool => JTokenType.Boolean,
                        _ => JTokenType.None
                    };
                    var v = knownType == JTokenType.None
                        ? new JValue(value)
                        : new JValue(value, knownType);
                    v.SetLineInfo(lineInfo, settings);
                    parent.AddLoaded(v);
                    break;
                case JsonToken.Comment:
                    if (settings is {CommentHandling: CommentHandling.Load})
                    {
                        v = JValue.CreateComment((string?) r.GetValue());
                        v.SetLineInfo(lineInfo, settings);
                        parent.AddLoaded(v);
                    }

                    break;
                case JsonToken.Null:
                    v = JValue.CreateNull();
                    v.SetLineInfo(lineInfo, settings);
                    parent.AddLoaded(v);
                    break;
                case JsonToken.Undefined:
                    v = JValue.CreateUndefined();
                    v.SetLineInfo(lineInfo, settings);
                    parent.AddLoaded(v);
                    break;
                case JsonToken.PropertyName:
                    var property = ReadProperty(r, settings, lineInfo, parent);
                    parent = property;
                    break;
                default:
                    throw new InvalidOperationException($"The JsonReader should not be on a token of type {r.TokenType}.");
            }
        } while (r.Read());
    }

    static JProperty ReadProperty(JsonReader reader, JsonLoadSettings? settings, IJsonLineInfo? lineInfo, JContainer parent)
    {
        var parentObject = (JObject) parent;
        var propertyName = (string) reader.GetValue();
        var property = new JProperty(propertyName);
        property.SetLineInfo(lineInfo, settings);
        try
        {
            // JObject.ValidateToken rejects duplicate names, so a separate
            // pre-check would hash the name a second time on every property
            parentObject.AddLoaded(property);
        }
        catch (ArgumentException)
        {
            throw JsonReaderException.Create(reader, $"Property with the name '{propertyName}' already exists in the current JSON object.");
        }

        return property;
    }

    internal int ContentsHashCode()
    {
        var hashCode = 0;
        var children = ChildrenTokens;
        for (var i = 0; i < children.Count; i++)
        {
            hashCode ^= children[i].GetDeepHashCode();
        }

        return hashCode;
    }

    #region IList<JToken> Members

    int IList<JToken>.IndexOf(JToken item) =>
        IndexOfItem(item);

    void IList<JToken>.Insert(int index, JToken item) =>
        InsertItem(index, item, false);

    void IList<JToken>.RemoveAt(int index) =>
        RemoveItemAt(index);

    JToken IList<JToken>.this[int index]
    {
        get => GetItem(index);
        set => SetItem(index, value);
    }

    #endregion

    #region ICollection<JToken> Members

    void ICollection<JToken>.Add(JToken item) =>
        Add(item);

    void ICollection<JToken>.Clear() =>
        ClearItems();

    bool ICollection<JToken>.Contains(JToken item) =>
        ContainsItem(item);

    void ICollection<JToken>.CopyTo(JToken[] array, int arrayIndex) =>
        CopyItemsTo(array, arrayIndex);

    bool ICollection<JToken>.IsReadOnly => false;

    bool ICollection<JToken>.Remove(JToken item) =>
        RemoveItem(item);

    #endregion

    /// <summary>
    /// Gets the count of child JSON tokens.
    /// </summary>
    public int Count => ChildrenTokens.Count;
}