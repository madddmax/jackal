using System;
using System.Collections.Generic;
using Jackal.Core.Domain;
using Jackal.Core.Players.Medium;

namespace Jackal.Core.Players.Hard;

/// <summary>
/// Жадная политика выбора хода: каждый ход оценен полезностью для команды (в монетах) -
/// что пират добудет и чем рискует. Пути считаются по открытым клеткам,
/// закрытые клетки не подглядываются. Используется и как основа сильного бота,
/// и как политика игроков в симуляции поиска вперёд
/// </summary>
internal static class GreedyChooser
{
    /// <summary>
    /// Бонус за открытие закрытой клетки: без него высадка на закрытую клетку своей высадки
    /// соперничает за ходы с перестановками корабля на равных - и корабль ходит туда-сюда
    /// </summary>
    public const double ScoutOpenBonus = 0.15;

    /// <summary>
    /// Оценить все ходы. Возвращает ценность каждого хода и номер лучшего -
    /// равные по ценности ходы разыгрываются случайно, чтобы бот не ходил по кругу
    /// </summary>
    /// <param name="gameState">Состояние игры</param>
    /// <param name="rnd">Рандом для розыгрыша равных ходов</param>
    /// <param name="quakeFirstCell">Первая клетка разлома: нужна, пока выбирается вторая</param>
    /// <param name="useZoneQuakeModel">Модель разлома: зональная или старая</param>
    public static (double[] Scores, int BestMoveNum) ScoreMoves(
        GameState gameState, Random rnd, Position? quakeFirstCell, bool useZoneQuakeModel = true)
    {
        Move[] moves = gameState.AvailableMoves;
        var scores = new double[moves.Length];
        Array.Fill(scores, double.NegativeInfinity);

        Board board = gameState.Board;
        var analysis = new TurnAnalysis(board, gameState.TeamId);

        // первая клетка разлома нужна, только пока выбирается вторая - тогда все ходы за неё
        Position? quakeFirst = moves[0].WithQuakeLast ? quakeFirstCell : null;
        var scorer = new MoveScorer(analysis, quakeFirst, useZoneQuakeModel, ScoutOpenBonus);

        // при хи-хи траве ход команды делает соперник: выбираем ход, который ей вреден
        bool sabotage = board.Teams[gameState.TeamId].PlayerName != gameState.PlayerName;
        double sign = sabotage ? -1 : 1;

        double bestScore = double.NegativeInfinity;
        var bestMoves = new List<int>();
        for (int i = 0; i < moves.Length; i++)
        {
            Move move = moves[i];
            double score;

            // ром на героев не тратим; покупка - только конь на чужой высадке,
            // если прыжки коня дают противнику больше трёх монет
            if (move.WithRumOnFriday || move.WithRumOnMissioner)
            {
                continue;
            }

            if (move.WithBuyTile)
            {
                if (scorer.TryBuyScore(move.To.Position, out var buyScore))
                {
                    score = sign * buyScore;
                }
                else
                {
                    continue;
                }
            }
            else
            {
                score = sign * scorer.Score(move);
            }

            scores[i] = score;

            if (score < bestScore - 1e-9)
            {
                continue;
            }

            if (score > bestScore + 1e-9)
            {
                bestScore = score;
                bestMoves.Clear();
            }

            bestMoves.Add(i);
        }

        int bestMoveNum = bestMoves.Count > 0 ? bestMoves[rnd.Next(bestMoves.Count)] : 0;
        return (scores, bestMoveNum);
    }
}
