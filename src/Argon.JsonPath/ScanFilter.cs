namespace Argon;

class ScanFilter(string? name) :
    PathFilter
{
    internal string? Name = name;

    public override IEnumerable<JToken> ExecuteFilter(JToken root, IEnumerable<JToken> current, JsonSelectSettings settings)
    {
        foreach (var c in current)
        {
            if (Name == null)
            {
                yield return c;
            }

            if (c is not JContainer container)
            {
                continue;
            }

            var walker = new DescendantWalker(container);
            while (walker.MoveNext())
            {
                if (walker.Current is JProperty property)
                {
                    if (property.Name == Name)
                    {
                        yield return property.Value;
                    }
                }
                else
                {
                    if (Name == null)
                    {
                        yield return walker.Current!;
                    }
                }
            }
        }
    }
}