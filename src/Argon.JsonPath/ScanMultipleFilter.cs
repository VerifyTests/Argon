namespace Argon;

class ScanMultipleFilter(List<string> names) :
    PathFilter
{
    public override IEnumerable<JToken> ExecuteFilter(JToken root, IEnumerable<JToken> current, JsonSelectSettings settings)
    {
        foreach (var c in current)
        {
            if (c is not JContainer container)
            {
                continue;
            }

            var walker = new DescendantWalker(container);
            while (walker.MoveNext())
            {
                if (walker.Current is JProperty property)
                {
                    foreach (var name in names)
                    {
                        if (property.Name == name)
                        {
                            yield return property.Value;
                        }
                    }
                }
            }
        }
    }
}