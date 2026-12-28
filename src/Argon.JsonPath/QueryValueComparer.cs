namespace Argon;

/// <summary>
/// Orders the two values of a query such as <c>@.a &lt; 10</c>.
/// </summary>
static class QueryValueComparer
{
    /// <summary>
    /// Compares two values. Text is converted to the type of the value it is compared with.
    /// </summary>
    /// <returns>
    /// <c>false</c> when the values have no order, such as a number and text that isn't a number.
    /// </returns>
    public static bool TryCompare(JValue left, JValue right, out int result)
    {
        var leftValue = left.Value;
        var rightValue = right.Value;

        // the same choice as JValue.CompareTo
        var type = left.Type == JTokenType.String ? right.Type : left.Type;

        // null is before every other value
        if (leftValue != null &&
            rightValue != null &&
            !TryConvert(type, left, right, ref leftValue, ref rightValue))
        {
            result = 0;
            return false;
        }

        result = JValue.Compare(type, leftValue, rightValue);
        return true;
    }

    // JValue.Compare throws for values that it can't convert to the type
    static bool TryConvert(JTokenType type, JValue left, JValue right, ref object leftValue, ref object rightValue)
    {
        switch (type)
        {
            case JTokenType.Integer:
            case JTokenType.Float:
                return TryGetNumber(left, right, ref leftValue) &&
                       TryGetNumber(right, left, ref rightValue);
            case JTokenType.Boolean:
                return TryGetBoolean(left, ref leftValue) &&
                       TryGetBoolean(right, ref rightValue);
            case JTokenType.Date:
                return IsDate(left) &&
                       IsDate(right);
            case JTokenType.String:
            case JTokenType.Raw:
            case JTokenType.Comment:
                return true;
            case JTokenType.Bytes:
            case JTokenType.Guid:
            case JTokenType.Uri:
            case JTokenType.TimeSpan:
                return left.Type == right.Type;
            default:
                return false;
        }
    }

    static bool TryGetNumber(JValue token, JValue other, ref object value)
    {
        switch (token.Type)
        {
            case JTokenType.Integer:
            case JTokenType.Float:
            case JTokenType.Boolean:
                return true;
            case JTokenType.String:
            case JTokenType.Raw:
            case JTokenType.Comment:
                return TryParseNumber(GetText(value), other, out value);
            default:
                return false;
        }
    }

    static bool TryParseNumber(string text, JValue other, out object value)
    {
        if (other.Type != JTokenType.Float ||
            other.Value is decimal)
        {
            if (long.TryParse(text, NumberStyles.Integer, InvariantCulture, out var integer))
            {
                value = integer;
                return true;
            }

            if (other.Value is BigInteger &&
                BigInteger.TryParse(text, NumberStyles.Integer, InvariantCulture, out var bigInteger))
            {
                value = bigInteger;
                return true;
            }

            if (decimal.TryParse(text, NumberStyles.Number, InvariantCulture, out var number))
            {
                value = number;
                return true;
            }
        }

        // the text NaN isn't a number either
        var parsed = double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, InvariantCulture, out var d);
        value = d;
        return parsed &&
               !double.IsNaN(d);
    }

    static bool TryGetBoolean(JValue token, ref object value)
    {
        switch (token.Type)
        {
            case JTokenType.Boolean:
                return true;
            case JTokenType.Integer:
            case JTokenType.Float:
                // Convert.ToBoolean takes every number apart from this one
                if (ConvertUtils.NormalizeModernNumber(value) is BigInteger integer)
                {
                    value = !integer.IsZero;
                }

                return true;
            case JTokenType.String:
            case JTokenType.Raw:
            case JTokenType.Comment:
                var parsed = bool.TryParse(GetText(value), out var boolean);
                value = boolean;
                return parsed;
            default:
                return false;
        }
    }

    static bool IsDate(JValue token) =>
        token.Type == JTokenType.Date ||
        (token.Value is string text &&
         DateTime.TryParse(text, InvariantCulture, DateTimeStyles.None, out _));

    // the value of a text token isn't always a string: it can be a char
    static string GetText(object value) =>
        Convert.ToString(value, InvariantCulture)!;
}
