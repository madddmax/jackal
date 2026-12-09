using System;
using System.Collections.Generic;
using Jackal.Core.Domain;
using Jackal.Core.Players.Medium;

namespace Jackal.Core.Players;

/// <summary>
/// Бот средней силы: каждый ход оценивает по пользе для команды -
/// что пират добудет (монеты, разведка) и чем рискует (удар противника, гибель, ловушка).
/// Пути считает по открытым клеткам, закрытые клетки не подглядывает.
/// Играет сильней <see cref="VeryEasyPlayer"/> и <see cref="EasyPlayer"/>, но медленней
/// </summary>
public class MediumPlayer : IPlayer
{
    private Random _rnd = new(1);

    /// <summary>
    /// Первая клетка разлома: её нужно помнить, пока выбирается вторая
    /// </summary>
    private Position? _quakeFirstCell;

    public void OnNewGame()
    {
        _rnd = new Random(1);
        _quakeFirstCell = null;
    }

    public (int moveNum, Guid? pirateId) OnMove(GameState gameState)
    {
        Move[] moves = gameState.AvailableMoves;
        if (moves.Length <= 1)
        {
            return (0, null);
        }

        Board board = gameState.Board;
        var analysis = new TurnAnalysis(board, gameState.TeamId);

        // первая клетка разлома нужна, только пока выбирается вторая - тогда все ходы за неё
        Position? quakeFirstCell = moves[0].WithQuakeLast ? _quakeFirstCell : null;
        var scorer = new MoveScorer(analysis, quakeFirstCell);

        // при хи-хи траве ход команды делает соперник: выбираем ход, который ей вреден
        bool sabotage = board.Teams[gameState.TeamId].PlayerName != gameState.PlayerName;
        double sign = sabotage ? -1 : 1;

        double bestScore = double.NegativeInfinity;
        List<int> bestMoves = [];
        for (int i = 0; i < moves.Length; i++)
        {
            Move move = moves[i];

            // клетку за монету бот не покупает и ром на героев не тратит
            if (move.WithBuyTile || move.WithRumOnFriday || move.WithRumOnMissioner)
            {
                continue;
            }

            double score = sign * scorer.Score(move);
            if (score < bestScore - 1e-9)
            {
                continue;
            }

            // равные по ценности ходы разыгрываем, чтобы бот не ходил по кругу
            if (score > bestScore + 1e-9)
            {
                bestScore = score;
                bestMoves.Clear();
            }

            bestMoves.Add(i);
        }

        if (bestMoves.Count == 0)
        {
            return (0, null);
        }

        int moveNum = bestMoves[_rnd.Next(bestMoves.Count)];
        if (moves[moveNum].WithQuakeFirst)
        {
            _quakeFirstCell = moves[moveNum].To.Position;
        }

        return (moveNum, null);
    }
}
