namespace JackalWebHost2.Models;

public class TurnGameResult
{
    public List<PirateChange> PirateChanges { get; init; }
    
    public List<TileChange> Changes { get; init; }
    
    public GameStatistics Statistics { get; init; }
    
    public List<TeamScore> TeamScores { get; set; }

    /// <summary>
    /// Номер карты; заполнен только в последнем ходе партии - с ним сервер раскрывает секретную карту
    /// </summary>
    public int? MapId { get; set; }
    
    public List<DrawMove> Moves { get; init; }
}