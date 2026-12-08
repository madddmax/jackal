using System.Security.Cryptography;

namespace JackalWebHost2.Infrastructure;

/// <summary>
/// Криптостойкое случайное число - вместо Random.Next(), когда значение не должно быть предсказуемым
/// </summary>
public static class SecureRandom
{
    /// <summary>
    /// Случайное целое 0..int.MaxValue, как Random.Next(): старший бит отбрасывается, поэтому в числе 31 бит
    /// </summary>
    public static int Next() => BitConverter.ToInt32(RandomNumberGenerator.GetBytes(4)) & int.MaxValue;

    /// <summary>
    /// Случайное целое число в заданном диапазоне, как Random.Next(fromInclusive, toExclusive)
    /// </summary>
    public static int Next(int fromInclusive, int toExclusive) =>
        RandomNumberGenerator.GetInt32(fromInclusive, toExclusive);
}
