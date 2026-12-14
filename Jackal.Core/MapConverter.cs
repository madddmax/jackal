using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using Jackal.Core.Domain;

namespace Jackal.Core;

/// <summary>
/// Карта - двумерный массив клеток: System.Text.Json двумерные массивы не сериализует,
/// пишем по рядам - внешний индекс Y, внутренний X
/// </summary>
public sealed class MapConverter : JsonConverter<Map>
{
    public override Map Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var rows = JsonSerializer.Deserialize<Tile[][]>(ref reader, options)
                   ?? throw new JsonException("Map rows are missing");

        int height = rows.Length;
        int width = height > 0 ? rows[0].Length : 0;
        var map = new Map(width);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                map[x, y] = rows[y][x];
            }
        }

        return map;
    }

    public override void Write(Utf8JsonWriter writer, Map value, JsonSerializerOptions options)
    {
        var rows = new Tile[value.MapSize][];
        for (int y = 0; y < value.MapSize; y++)
        {
            var row = new Tile[value.MapSize];
            for (int x = 0; x < value.MapSize; x++)
            {
                row[x] = value[x, y];
            }

            rows[y] = row;
        }

        JsonSerializer.Serialize(writer, rows, options);
    }
}
