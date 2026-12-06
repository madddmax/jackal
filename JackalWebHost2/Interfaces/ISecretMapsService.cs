namespace JackalWebHost2.Interfaces;

/// <summary>
/// Партии публичных игр, начатые со секретной картой:
/// код карты отдаётся клиентам вместо номера до конца партии
/// </summary>
public interface ISecretMapsService
{
    /// <summary>
    /// Запомнить код секретной карты партии
    /// </summary>
    void Add(long gameId, string secretMapId);

    /// <summary>
    /// Код секретной карты партии
    /// </summary>
    bool TryGet(long gameId, out string? secretMapId);

    /// <summary>
    /// Забыть код секретной карты партии
    /// </summary>
    void Remove(long gameId);
}
