namespace Argon;

abstract class PathFilter
{
    public abstract IEnumerable<JToken> ExecuteFilter(JToken root, IEnumerable<JToken> current, JsonSelectSettings settings);

    protected static JToken? GetTokenIndex(JToken t, JsonSelectSettings settings, int index)
    {
        if (t is JArray a)
        {
            if (index < 0 || a.Count <= index)
            {
                if (settings.ErrorWhenNoMatch)
                {
                    throw new JsonException($"Index {index} outside the bounds of JArray.");
                }

                return null;
            }

            return a[index];
        }

        if (settings.ErrorWhenNoMatch)
        {
            throw new JsonException($"Index {index} not valid on {t.GetType().Name}.");
        }

        return null;
    }
}