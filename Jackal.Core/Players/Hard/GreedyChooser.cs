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
    /// Штраф за приводнение в открытую воду: вплавь пират отрезан от суши
    /// </summary>
    public const double WaterLandingPenalty = 0.3;

    /// <summary>
    /// Цена шага вплавь на одну клетку ближе к своему кораблю:
    /// без неё пират бултыхается на месте в углах карты
    /// </summary>
    public const double SwimProgressFactor = 0.1;

    /// <summary>
    /// Штраф за ход-маятник: обратно на клетку, из которой пират только что пришёл
    /// </summary>
    public const double OscillationPenalty = 0.15;

    /// <summary>
    /// Оценить все ходы. Возвращает ценность каждого хода и номер лучшего -
    /// равные по ценности ходы разыгрываются случайно, чтобы бот не ходил по кругу
    /// </summary>
    /// <param name="gameState">Состояние игры</param>
    /// <param name="rnd">Рандом для розыгрыша равных ходов</param>
    /// <param name="quakeFirstCell">Первая клетка разлома: нужна, пока выбирается вторая</param>
    /// <param name="antiLoop">Память последних ходов пиратов, null - маятники не отслеживаются
    /// (в симуляции поиска маятники не мешают - они почти не меняют ценность позиции)</param>
    public static (double[] Scores, int BestMoveNum) ScoreMoves(
        GameState gameState, Random rnd, Position? quakeFirstCell, AntiLoopMemory? antiLoop = null)
    {
        Move[] moves = gameState.AvailableMoves;
        var scores = new double[moves.Length];
        Array.Fill(scores, double.NegativeInfinity);

        Board board = gameState.Board;
        var analysis = new TurnAnalysis(board, gameState.TeamId);

        // первая клетка разлома нужна, только пока выбирается вторая - тогда все ходы за неё
        Position? quakeFirst = moves[0].WithQuakeLast ? quakeFirstCell : null;
        var scorer = new MoveScorer(analysis, quakeFirst, WaterLandingPenalty, SwimProgressFactor);

        // при хи-хи траве ход команды делает соперник: выбираем ход, который ей вреден
        bool sabotage = board.Teams[gameState.TeamId].PlayerName != gameState.PlayerName;
        double sign = sabotage ? -1 : 1;

        double bestScore = double.NegativeInfinity;
        var bestMoves = new List<int>();
        for (int i = 0; i < moves.Length; i++)
        {
            Move move = moves[i];

            // клетку за монету бот не покупает и ром на героев не тратит
            if (move.WithBuyTile || move.WithRumOnFriday || move.WithRumOnMissioner)
            {
                continue;
            }

            double score = sign * scorer.Score(move);
            scores[i] = score;

            if (antiLoop != null)
            {
                foreach (var actor in board.GetMoveActors(gameState.TeamId, move))
                {
                    if (antiLoop.IsReverse(actor.Id, move.From.Position, move.To.Position))
                    {
                        score -= OscillationPenalty;
                    }
                }

                scores[i] = score;
            }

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
