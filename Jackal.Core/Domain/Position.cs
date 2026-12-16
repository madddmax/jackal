
using System.Text.Json.Serialization;

namespace Jackal.Core.Domain;

public record Position
{
    public readonly int X;

    public readonly int Y;

    public Position()
    {
    }

    [JsonConstructor]
    public Position(int x, int y)
    {
        X = x;
        Y = y;
    }

    public Position(Position position)
    {
        X = position.X;
        Y = position.Y;
    }

    public static Position GetDelta(Position from, Position to)
    {
        return new Position(to.X - from.X, to.Y - from.Y);
    }

    public static Position AddDelta(Position pos, Position delta)
    {
        return new Position(pos.X + delta.X, pos.Y + delta.Y);
    }
}