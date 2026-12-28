namespace Argon;

class ArrayMultipleIndexFilter(List<int> indexes) :
    PathFilter
{
    internal List<int> Indexes = indexes;

    public override IEnumerable<JToken> ExecuteFilter(JToken root, IEnumerable<JToken> current, JsonSelectSettings settings)
    {
        foreach (var token in current)
        {
            // find every match first, since removing one moves the tokens after it. a missing
            // index is left until its turn, so that the matches before it are returned
            var matches = new JToken?[Indexes.Count];
            if (token is JArray array)
            {
                for (var i = 0; i < matches.Length; i++)
                {
                    var index = Indexes[i];
                    if (index >= 0 && index < array.Count)
                    {
                        matches[i] = array[index];
                    }
                }
            }

            for (var i = 0; i < matches.Length; i++)
            {
                var v = matches[i] ?? GetTokenIndex(token, settings, Indexes[i]);

                if (v != null)
                {
                    yield return v;
                }
            }
        }
    }
}