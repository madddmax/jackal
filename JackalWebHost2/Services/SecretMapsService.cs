using System.Collections.Concurrent;
using JackalWebHost2.Interfaces;

namespace JackalWebHost2.Services;

public class SecretMapsService : ISecretMapsService
{
    // партия живёт в памяти процесса, как и её код; запись удаляется с концом партии
    private readonly ConcurrentDictionary<long, string> _secretMapIds = new();

    public void Add(long gameId, string secretMapId)
    {
        _secretMapIds[gameId] = secretMapId;
    }

    public bool TryGet(long gameId, out string? secretMapId)
    {
        return _secretMapIds.TryGetValue(gameId, out secretMapId);
    }

    public void Remove(long gameId)
    {
        _secretMapIds.TryRemove(gameId, out _);
    }
}
