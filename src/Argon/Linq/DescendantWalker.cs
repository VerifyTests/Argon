namespace Argon;

/// <summary>
/// Walks the tokens below a container in document order, using their parent and sibling links.
/// </summary>
/// <remarks>
/// Whoever is given a token may remove or replace it, or remove the property holding it, before
/// asking for the next one. Doing so unlinks the token, so where to continue from is captured before
/// the token is handed out. The content of a token that was removed or replaced is not walked.
/// </remarks>
struct DescendantWalker(JContainer root)
{
    JContainer? parent;
    JToken? next;

    // the same for the property holding the current token, when there is one
    JContainer? propertyParent;
    JToken? propertyNext;

    public JToken? Current { get; private set; }

    public bool MoveNext()
    {
        var token = Current == null ? root.First : Advance(Current);
        Current = token;
        if (token == null)
        {
            return false;
        }

        parent = token.Parent;
        next = token.Next;
        if (parent is JProperty &&
            parent != root)
        {
            propertyParent = parent.Parent;
            propertyNext = parent.Next;
        }
        else
        {
            propertyParent = null;
        }

        return true;
    }

    readonly JToken? Advance(JToken token)
    {
        if (propertyParent != null &&
            parent!.Parent != propertyParent)
        {
            return Resume(propertyNext, propertyParent);
        }

        if (token.Parent != parent)
        {
            return Resume(next, parent!);
        }

        if (token is JContainer {HasValues: true} container)
        {
            return container.First;
        }

        return Following(token);
    }

    readonly JToken? Resume(JToken? captured, JContainer capturedParent)
    {
        if (captured == null)
        {
            return Following(capturedParent);
        }

        EnsureLinked(captured, capturedParent);
        return captured;
    }

    // the next token in document order that is not inside the given one
    readonly JToken? Following(JToken token)
    {
        while (token != root)
        {
            if (token.Next != null)
            {
                return token.Next;
            }

            token = token.Parent ?? throw Modified();
        }

        return null;
    }

    /// <summary>
    /// Gets the sibling to continue with after <paramref name="token" />, which may have been removed
    /// or replaced since <paramref name="next" /> was captured from it.
    /// </summary>
    public static JToken? NextSibling(JToken token, JContainer parent, JToken? next)
    {
        if (token.Parent == parent)
        {
            return token.Next;
        }

        if (next != null)
        {
            EnsureLinked(next, parent);
        }

        return next;
    }

    static void EnsureLinked(JToken token, JContainer parent)
    {
        if (token.Parent != parent)
        {
            throw Modified();
        }
    }

    static InvalidOperationException Modified() =>
        new("Tokens were modified in a way that prevents the enumeration from continuing.");
}
