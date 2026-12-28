namespace Argon;

class DriveInfoConverter :
    JsonConverter<DriveInfo>
{
    public override void WriteJson(JsonWriter writer, DriveInfo value, JsonSerializer serializer) =>
        writer.WriteValue(value.Name.Replace('\\', '/'));

    public override DriveInfo ReadJson(JsonReader reader, Type type, DriveInfo? existingValue, bool hasExisting, JsonSerializer serializer) =>
        reader.ConvertString(type, reader.GetConverterString(type), static _ => new DriveInfo(_));
}