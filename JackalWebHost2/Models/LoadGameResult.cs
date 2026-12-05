using Jackal.Core;

namespace JackalWebHost2.Models;

public class LoadGameResult
{
    public long GameId { get; init; }
    
    public GameModeType GameMode { get; init; }
    
    public string TilesPackName { get; init; }
    
    public List<PirateChange> Pirates { get; init; }
    
    public DrawMap Map { get; init; }

    /// <summary>
    /// Номер карты; null, пока секретная карта не раскрыта - тогда заполнен SecretMapId
    /// </summary>
    public int? MapId { get; init; }

    /// <summary>
    /// Код секретной карты, пока партия не окончена
    /// </summary>
    public string? SecretMapId { get; init; }
    
    public GameStatistics Statistics { get; init; }
    
    public List<DrawTeam> Teams { get; set; }
    
    public List<TeamScore> TeamScores { get; set; }
    
    public List<DrawMove> Moves { get; init; }
}