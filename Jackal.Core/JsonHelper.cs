using System.Text.Json;
using System.Text.Json.Serialization;

namespace Jackal.Core;

/// <summary>
/// Типизированная сериализация на System.Text.Json: полная копия состояния карты,
/// чтобы разобрать, что изменилось за ход. Публичные поля пишутся под своими именами,
/// все типы в графе конкретные - метаданные типов, как и раньше, не нужны
/// </summary>
public static class JsonHelper
{
    private static JsonSerializerOptions CreateOptions(bool indented) => new()
    {
        IncludeFields = true,
        WriteIndented = indented,
        Converters = { new MapConverter() }
    };

    private static readonly JsonSerializerOptions DefaultOptions = CreateOptions(indented: false);

    private static readonly JsonSerializerOptions IndentedOptions = CreateOptions(indented: true);

    public static string SerializeWithType<T>(T obj, bool indented = false)
    {
        return JsonSerializer.Serialize(obj, indented ? IndentedOptions : DefaultOptions);
    }

    public static T? DeserializeWithType<T>(string str)
    {
        return JsonSerializer.Deserialize<T>(str, DefaultOptions);
    }
}
