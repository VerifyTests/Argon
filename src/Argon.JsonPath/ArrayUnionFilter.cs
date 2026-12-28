namespace Argon;

/// <summary>
/// Combines indexes, slices and wildcards that are separated by commas, as in <c>[0:2,4]</c>.
/// </summary>
class ArrayUnionFilter(List<PathFilter> filters) :
    PathFilter
{
    internal List<PathFilter> Filters = filters;

    public override IEnumerable<JToken> ExecuteFilter(JToken root, IEnumerable<JToken> current, JsonSelectSettings settings)
    {
        foreach (var token in current)
        {
            // find every match first, since removing one moves the tokens after it
            var matches = new List<JToken>();
            foreach (var filter in Filters)
            {
                matches.AddRange(filter.ExecuteFilter(root, [token], settings));
            }

            foreach (var match in matches)
            {
                yield return match;
            }
        }
    }
}
