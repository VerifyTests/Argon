namespace Argon;

/// <summary>
/// Applies an array indexer to every array at or below a token, as in <c>..[0]</c>.
/// </summary>
class ArrayScanFilter(PathFilter filter) :
    PathFilter
{
    // like the other scans, an array with nothing to find is not an error
    static readonly JsonSelectSettings noErrors = new();

    internal PathFilter Filter = filter;

    public override IEnumerable<JToken> ExecuteFilter(JToken root, IEnumerable<JToken> current, JsonSelectSettings settings) =>
        Filter.ExecuteFilter(root, FindArrays(current), noErrors);

    static IEnumerable<JToken> FindArrays(IEnumerable<JToken> current)
    {
        foreach (var token in current)
        {
            if (token is not JContainer container)
            {
                continue;
            }

            // find every array first: one that is put in place of a match must not be searched too,
            // since that could go on forever
            var arrays = new List<JToken>();
            if (container is JArray)
            {
                arrays.Add(container);
            }

            var walker = new DescendantWalker(container);
            while (walker.MoveNext())
            {
                if (walker.Current is JArray array)
                {
                    arrays.Add(array);
                }
            }

            foreach (var array in arrays)
            {
                yield return array;
            }
        }
    }
}
