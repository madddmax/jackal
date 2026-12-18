using System;
using Jackal.Core.Domain;
using Jackal.Core.Players.Hard;

namespace Jackal.Core.Players;

/// <summary>
/// Бот сильной силы: жадная политика с поиском вперёд по отобранным кандидатам.
/// Каждый ход оценен полезностью для команды (в монетах) - что пират добудет
/// и чем рискует; пути считаются по открытым клеткам, закрытые клетки не подглядываются.
/// Лучшие кандидаты проверяются партией вперёд на копии игры: ответ противника
/// моделируется той же жадной политикой, конец партии стоит всех монет.
/// Играет сильней <see cref="MediumPlayer"/> и <see cref="EasyPlayer"/>, но медленней
/// </summary>
public class HardPlayer : IPlayer
{
    private Random _rnd = new(1);

    /// <summary>
    /// Первая клетка разлома: её нужно помнить, пока выбирается вторая
    /// </summary>
    private Position? _quakeFirstCell;

    /// <summary>
    /// Последние ходы пиратов: ловит ходы-маятники в пустых зонах -
    /// вплавь у углов карты и перед закрытыми клетками
    /// </summary>
    private readonly AntiLoopMemory _antiLoop = new();

    /// <summary>
    /// Сам бот ищет вперёд: кандидаты проверяются партией на копии игры
    /// </summary>
    private readonly bool _searchEnabled;

    public HardPlayer()
        : this(searchEnabled: true)
    {
    }

    private HardPlayer(bool searchEnabled)
    {
        _searchEnabled = searchEnabled;
    }

    public void OnNewGame()
    {
        _rnd = new Random(1);
        _quakeFirstCell = null;
        _antiLoop.Clear();
    }

    public (int moveNum, Guid? pirateId) OnMove(GameState gameState)
    {
        Move[] moves = gameState.AvailableMoves;
        if (moves.Length <= 1)
        {
            return (0, null);
        }

        _antiLoop.ForgetAbsent(gameState.Board);
        var (scores, bestMoveNum) = GreedyChooser.ScoreMoves(gameState, _rnd, _quakeFirstCell, _antiLoop);
        int moveNum = bestMoveNum;

        // при хи-хи траве ход команды делает соперник: его выбор в поиск не моделируем
        bool sabotage = gameState.Board.Teams[gameState.TeamId].PlayerName != gameState.PlayerName;
        if (_searchEnabled && sabotage == false)
        {
            int? searched = GameSearch.Choose(gameState, scores, _rnd)?.MoveNum;
            if (searched.HasValue)
            {
                moveNum = searched.Value;
            }
        }

        Move chosen = moves[moveNum];
        if (chosen.WithQuakeFirst)
        {
            _quakeFirstCell = chosen.To.Position;
        }

        foreach (var actor in gameState.Board.GetMoveActors(gameState.TeamId, chosen))
        {
            _antiLoop.Remember(actor.Id, chosen.From.Position, chosen.To.Position);
        }

        return (moveNum, null);
    }
}
