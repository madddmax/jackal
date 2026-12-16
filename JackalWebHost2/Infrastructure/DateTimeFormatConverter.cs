using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace JackalWebHost2.Infrastructure;

/// <summary>
/// Дата в строку заданного формата и обратно - как это делал Newtonsoft DateFormatString
/// </summary>
public sealed class DateTimeFormatConverter(string format) : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return DateTime.ParseExact(reader.GetString() ?? string.Empty, format, CultureInfo.InvariantCulture);
    }

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.ToString(format, CultureInfo.InvariantCulture));
    }
}

/// <summary>
/// Дата со смещением в строку заданного формата и обратно
/// </summary>
public sealed class DateTimeOffsetFormatConverter(string format) : JsonConverter<DateTimeOffset>
{
    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return DateTimeOffset.ParseExact(reader.GetString() ?? string.Empty, format, CultureInfo.InvariantCulture);
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.ToString(format, CultureInfo.InvariantCulture));
    }
}
