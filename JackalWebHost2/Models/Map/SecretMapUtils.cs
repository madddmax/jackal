namespace JackalWebHost2.Models.Map;

/// <summary>
/// Код секретной карты публичной игры вида secret-N-V, где N - номер публичной игры,
/// V - сколько раз сменили карту: номер карты знает только сервер
/// </summary>
public static class SecretMapUtils
{
    private const string Prefix = "secret-";

    public static string Create(long netGameId, int version)
    {
        return $"{Prefix}{netGameId}-{version}";
    }

    public static bool TryParseNetGameId(string? code, out long netGameId)
    {
        netGameId = 0;
        if (code == null || !code.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var separatorIndex = code.IndexOf('-', Prefix.Length);
        return separatorIndex > Prefix.Length &&
               long.TryParse(code.AsSpan(Prefix.Length, separatorIndex - Prefix.Length), out netGameId);
    }
}
