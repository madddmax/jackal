using JackalWebHost2.Models;

namespace JackalWebHost2.Controllers.Models;

public class TurnGameResponse
{
    public long GameId { get; set; }
    
    public List<PirateChange> PirateChanges { get; set; }
    
    public List<TileChange> Changes { get; set; }
    
    public GameStatistics Stats { get; set; }
    
    public List<TeamScore> TeamScores { get; set; }

    /// <summary>
    /// Номер карты; передаётся только с последним ходом партии
    /// </summary>
    public int? MapId { get; set; }
    
    public List<DrawMove> Moves { get; set; }
}