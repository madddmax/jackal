using System;
using System.Collections.Generic;
using System.Linq;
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
    /// Особые решения текущей партии: разломы и покупки - телеметрия арены
    /// </summary>
    private readonly List<HardDecision> _decisions = [];

    /// <summary>
    /// Особые решения текущей партии: разломы и покупки
    /// </summary>
    public IReadOnlyList<HardDecision> Decisions => _decisions;

    /// <summary>
    /// Выбрать разведчика для хода на закрытую клетку:
    /// в приоритете Пятница - он не боится людоеда и сам выбирается из ловушки.
    /// null - пятницы среди исполнителей нет, ходит первый доступный пират
    /// </summary>
    public static Guid? PickScoutPirateId(Board board, int teamId, Move move)
    {
        if (board.Map[move.To.Position].Type != TileType.Unknown)
        {
            return null;
        }

        var friday = board.GetMoveActors(teamId, move)
            .FirstOrDefault(pirate => pirate.Type == PirateType.Friday);

        return friday?.Id;
    }

    public void OnNewGame()
    {
        _rnd = new Random(1);
        _quakeFirstCell = null;
        _decisions.Clear();
    }

    public (int moveNum, Guid? pirateId) OnMove(GameState gameState)
    {
        Move[] moves = gameState.AvailableMoves;
        if (moves.Length <= 1)
        {
            return (0, null);
        }

        var (scores, bestMoveNum) = GreedyChooser.ScoreMoves(gameState, _rnd, _quakeFirstCell);
        int moveNum = bestMoveNum;

        // при хи-хи траве ход команды делает соперник: его выбор в поиск не моделируем
        bool sabotage = gameState.Board.Teams[gameState.TeamId].PlayerName != gameState.PlayerName;
        if (sabotage == false)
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

        // ход на закрытую клетку - разведка: в приоритете Пятница
        Guid? pirateId = PickScoutPirateId(gameState.Board, gameState.TeamId, chosen);

        if (double.IsNegativeInfinity(scores[moveNum]) == false)
        {
            if (chosen.WithQuakeLast)
            {
                _decisions.Add(new HardDecision(HardDecisionKind.QuakeSwap, Math.Abs(scores[moveNum])));
            }
            else if (chosen.WithBuyTile)
            {
                _decisions.Add(new HardDecision(HardDecisionKind.Buy, Math.Abs(scores[moveNum])));
            }
        }

        return (moveNum, pirateId);
    }
}
