# Basic Reading and Writing JSON

To manually read and write JSON, Json.NET provides the `Argon.JsonReader` and `Argon.JsonWriter` classes.


## JsonTextReader and JsonTextWriter

To quickly work with JSON, either the serializer - [SerializingJSON] - or using [LINQtoJSON] is recommended.

`Argon.JsonTextReader` and `Argon.JsonTextWriter` are used to read and write JSON text. The JsonTextWriter has settings on it to control how JSON is formatted when it is written. These options include formatting, indentation character, indent count, and quote character.

<!-- snippet: ReadingAndWritingJsonText -->
<a id='snippet-ReadingAndWritingJsonText'></a>
```cs
var stringWriter = new StringWriter();

using var jsonWriter = new JsonTextWriter(stringWriter);
jsonWriter.Formatting = Formatting.Indented;

jsonWriter.WriteStartObject();
jsonWriter.WritePropertyName("CPU");
jsonWriter.WriteValue("Intel");
jsonWriter.WritePropertyName("PSU");
jsonWriter.WriteValue("500W");
jsonWriter.WritePropertyName("Drives");
jsonWriter.WriteStartArray();
jsonWriter.WriteValue("DVD read/writer");
jsonWriter.WriteComment("(broken)");
jsonWriter.WriteValue("500 gigabyte hard drive");
jsonWriter.WriteValue("200 gigabyte hard drive");
jsonWriter.WriteEnd();
jsonWriter.WriteEndObject();

// {
//   "CPU": "Intel",
//   "PSU": "500W",
//   "Drives": [
//     "DVD read/writer"
//     /*(broken)*/,
//     "500 gigabyte hard drive",
//     "200 gigabyte hard drive"
//   ]
// }
```
<sup><a href='/src/ArgonTests/Documentation/ReadingAndWritingJsonTests.cs#L12-L44' title='Snippet source file'>snippet source</a> | <a href='#snippet-ReadingAndWritingJsonText' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

JsonTextReader has settings on it for reading different date formats, time zones, and the cultures when reading text values.

<!-- snippet: ReadingJsonText -->
<a id='snippet-ReadingJsonText'></a>
```cs
var json = """
    {
       'CPU': 'Intel',
       'PSU': '500W',
       'Drives': [
         'DVD read/writer'
         /*(broken)*/,
         '500 gigabyte hard drive',
         '200 gigabyte hard drive'
       ]
    }
    """;

var reader = new JsonTextReader(new StringReader(json));
while (reader.Read())
{
    if (reader.Value != null)
    {
        Console.WriteLine("Token: {0}, Value: {1}", reader.TokenType, reader.Value);
    }
    else
    {
        Console.WriteLine("Token: {0}", reader.TokenType);
    }
}

// Token: StartObject
// Token: PropertyName, Value: CPU
// Token: String, Value: Intel
// Token: PropertyName, Value: PSU
// Token: String, Value: 500W
// Token: PropertyName, Value: Drives
// Token: StartArray
// Token: String, Value: DVD read/writer
// Token: Comment, Value: (broken)
// Token: String, Value: 500 gigabyte hard drive
// Token: String, Value: 200 gigabyte hard drive
// Token: EndArray
// Token: EndObject
```
<sup><a href='/src/ArgonTests/Documentation/ReadingAndWritingJsonTests.cs#L88-L130' title='Snippet source file'>snippet source</a> | <a href='#snippet-ReadingJsonText' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->


### OmitTrailingIndentSpace

With `Formatting.Indented`, JsonWriter writes a space after each property name, before the value. When the value writes no text, either an empty raw value (`WriteRawValue("")`) or an empty string with `QuoteValue` off, that space can be the last character on the line. Tools that trim trailing whitespace, such as editors that trim on save, then change the output once it is stored in a source file, for example as an inline snapshot.

Setting `OmitTrailingIndentSpace` to `true` leaves that space off when the empty value is the last in its object, so the line ends at the colon. Before a following comma the space is still written, so `CPU: ,` is unchanged. It defaults to `false`, which keeps the output of earlier versions.

When serializing with `JsonSerializer`, set `JsonSerializerSettings.OmitTrailingIndentSpace` (or `JsonSerializer.OmitTrailingIndentSpace`) instead. Like `Formatting` and `EscapeHandling`, it is applied to the writer for the duration of the serialization, and when it is left `null` the writer's own value is used.

<!-- snippet: OmitTrailingIndentSpace -->
<a id='snippet-OmitTrailingIndentSpace'></a>
```cs
var stringWriter = new StringWriter();

using var jsonWriter = new JsonTextWriter(stringWriter);
jsonWriter.Formatting = Formatting.Indented;
jsonWriter.QuoteName = false;
jsonWriter.QuoteValue = false;
jsonWriter.OmitTrailingIndentSpace = true;

jsonWriter.WriteStartObject();
jsonWriter.WritePropertyName("CPU");
jsonWriter.WriteValue("");
jsonWriter.WritePropertyName("PSU");
jsonWriter.WriteValue("");
jsonWriter.WriteEndObject();

// {
//   CPU: ,
//   PSU:
// }
```
<sup><a href='/src/ArgonTests/Documentation/ReadingAndWritingJsonTests.cs#L50-L72' title='Snippet source file'>snippet source</a> | <a href='#snippet-OmitTrailingIndentSpace' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->


## JTokenReader and JTokenWriter</title>

`Argon.JTokenReader` and `Argon.JTokenWriter` read and write LINQ to JSON objects. These objects support the use LINQ to JSON objects with objects that read and write JSON, such as the JsonSerializer. For example to deserialize from a LINQ to JSON object into a regular .NET object and vice versa.

<!-- snippet: ReadingAndWritingJsonLinq -->
<a id='snippet-ReadingAndWritingJsonLinq'></a>
```cs
var o = new JObject(
    new JProperty("Name", "John Smith"),
    new JProperty("BirthDate", new DateTime(1983, 3, 20))
);

var serializer = new JsonSerializer();
var p = serializer.Deserialize<Person>(new JTokenReader(o));

Console.WriteLine(p.Name);
// John Smith
```
<sup><a href='/src/ArgonTests/Documentation/ReadingAndWritingJsonTests.cs#L136-L149' title='Snippet source file'>snippet source</a> | <a href='#snippet-ReadingAndWritingJsonLinq' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->


## Related Topics

 * `Argon.JsonReader`
 * `Argon.JsonWriter`
 * `Argon.JTokenReader`
 * `Argon.JTokenWriter`
