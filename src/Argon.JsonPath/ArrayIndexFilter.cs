namespace Argon;

class ArrayIndexFilter :
    PathFilter
{
    public int? Index { get; set; }

    public override IEnumerable<JToken> ExecuteFilter(JToken root, IEnumerable<JToken> current, JsonSelectSettings settings)
    {
        foreach (var t in current)
        {
            if (Index == null)
            {
                if (t is JArray array)
                {
                    // walk the children through the sibling links: foreach over a JToken goes
                    // through Children(), which boxes an enumerator per input token
                    var v = array.First;
                    while (v != null)
                    {
                        var next = v.Next;

                        yield return v;

                        v = DescendantWalker.NextSibling(v, array, next);
                    }
                }
                else
                {
                    if (settings.ErrorWhenNoMatch)
                    {
                        throw new JsonException($"Index * not valid on {t.GetType().Name}.");
                    }
                }
            }
            else
            {
                var v = GetTokenIndex(t, settings, Index.GetValueOrDefault());

                if (v != null)
                {
                    yield return v;
                }
            }
        }
    }
}