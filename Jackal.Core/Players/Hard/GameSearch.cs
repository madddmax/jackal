using System;
using System.Collections.Generic;
using System.Linq;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Jackal.Core.Players.Medium;

namespace Jackal.Core.Players.Hard;

/// <summary>
/// Поиск вперёд по отобранным кандидатам: жадная оценка знает цену одного хода,
/// поиск проверяет кандидата партией на копии игры - ответ противника моделируется
/// той же жадной политикой. Ценность кандидата: его польза минус лучший ответ противника
/// минус наш ответный выигрыш после него. Конец партии в симуляции стоит всех монет.
/// Настоящая игра при поиске не меняется - вся партия играется на копии
/// </summary>
internal static class GameSearch
{
    /// <summary>
    /// Сколько лучших жадных ходов проверяем партией вперёд
    /// </summary>
    public const int MaxCandidates = 3;

    /// <summary>
    /// Если жадный лидер опережает второго кандидата заметно сильнее ответа противника,
    /// поиск выбор не поменяет - не запускаем его вовсе
    /// </summary>
    public const double ObviousGap = 1.0;

    /// <summary>
    /// Сколько стоит лучший ответ противника против нашего хода
    /// </summary>
    public const double EnemyReplyWeight = 1.0;

    /// <summary>
    /// Считать ли наш ответный ход после ответа противника (третий полуход)
    /// </summary>
    public const bool UseFollowUpTurn = true;

    /// <summary>
    /// Во сколько раз наш ответный выигрыш после хода противника дешевле хода кандидата:
    /// до него ещё дожить - противник будет мешать
    /// </summary>
    public const double FollowUpWeight = 0.5;

    /// <summary>
    /// Считать ли четвёртый полуход - ответ противника на наш доигрыш:
    /// ловит доигрыши, которые противник наказывает
    /// </summary>
    public const bool UseSecondEnemyReply = true;

    /// <summary>
    /// Во сколько раз четвёртый полуход дешевле хода кандидата
    /// </summary>
    public const double SecondEnemyReplyWeight = 0.5;

    /// <summary>
    /// Ценность конца партии в симуляции: победа или поражение стоят всех монет
    /// </summary>
    public const double WinScore = 1000.0;

    /// <summary>
    /// Лимит полуходов симуляции на случай непредвиденного застревания
    /// </summary>
    private const int MaxSimTurns = 40;

    /// <summary>
    /// Выбрать ход поиском.
    /// Возвращает null - поиск недоступен (нет состояния игры или генератор не копируется),
    /// тогда бот играет жадной политикой
    /// </summary>
    /// <param name="state">Состояние игры с заполненным состоянием поиска</param>
    /// <param name="scores">Жадная ценность каждого хода</param>
    /// <param name="rnd">Рандом для розыгрыша равных кандидатов</param>
    public static (int MoveNum, Guid? PirateId)? Choose(GameState state, double[] scores, Random rnd)
    {
        if (state.SearchInfo == null || state.Board.Generator is RandomMapGenerator == false)
        {
            return null;
        }

        // кандидаты - лучшие по жадной оценке; самоубийственные ходы не проверяем
        int[] candidates = Enumerable.Range(0, scores.Length)
            .Where(i => scores[i] > ScoreWeights.DeathScore + 1)
            .OrderByDescending(i => scores[i])
            .Take(MaxCandidates)
            .ToArray();

        if (candidates.Length == 0)
        {
            return null;
        }

        if (candidates.Length == 1)
        {
            return (candidates[0], null);
        }

        // ход очевиден: лидер далеко впереди, противник за ход не отыграет столько
        if (scores[candidates[0]] - scores[candidates[1]] > ObviousGap)
        {
            return null;
        }

        var rndForTies = new Random(state.SearchInfo.TurnNumber * 7919 + candidates.Length);
        double bestValue = double.NegativeInfinity;
        var bestCandidates = new List<int>();
        foreach (int candidate in candidates)
        {
            double value = Simulate(state, candidate, scores[candidate]);
            if (value < bestValue - 1e-9)
            {
                continue;
            }

            if (value > bestValue + 1e-9)
            {
                bestValue = value;
                bestCandidates.Clear();
            }

            bestCandidates.Add(candidate);
        }

        return (bestCandidates[rndForTies.Next(bestCandidates.Count)], null);
    }

    /// <summary>
    /// Цена кандидата: партия вперёд на копии игры - наш ход, ответ противника, наш ответ
    /// </summary>
    private static double Simulate(GameState state, int candidateNum, double rootScore)
    {
        // игроки подставляются по индексу команды: наш - за нашу команду, политика противника - за остальные
        var players = new IPlayer[state.Board.Teams.Length];
        var us = new PolicyPlayer();
        us.ScriptFirstMove(candidateNum);
        var enemy = new PolicyPlayer();
        for (int team = 0; team < players.Length; team++)
        {
            players[team] = team == state.TeamId ? us : enemy;
        }

        Game? clone = Game.CloneForSearch(state, players);
        if (clone == null)
        {
            return rootScore;
        }

        int ourTeamId = state.TeamId;

        // ход кандидата и его продолжение - составной ход нашей команды
        int ourTurnNumber = clone.TurnNumber;
        int played = 0;
        clone.Turn();
        played++;
        while (clone.IsGameOver == false && clone.TurnNumber == ourTurnNumber && played < MaxSimTurns)
        {
            clone.Turn();
            played++;
        }

        if (clone.IsGameOver)
        {
            return TerminalValue(clone.Board, ourTeamId);
        }

        // лучший ответ противника
        enemy.ResetRecording();
        int enemyTurnNumber = ourTurnNumber + 1;
        while (clone.IsGameOver == false && clone.TurnNumber == enemyTurnNumber && played < MaxSimTurns)
        {
            clone.Turn();
            played++;
        }

        double enemyReply = TakeScore(enemy);
        double value = rootScore - EnemyReplyWeight * enemyReply;

        if (clone.IsGameOver)
        {
            return value + TerminalValue(clone.Board, ourTeamId);
        }

        // наш ответный выигрыш - что сможем взять следующим ходом
        if (UseFollowUpTurn)
        {
            us.ResetRecording();
            int followUpTurnNumber = enemyTurnNumber + 1;
            while (clone.IsGameOver == false && clone.TurnNumber == followUpTurnNumber && played < MaxSimTurns)
            {
                clone.Turn();
                played++;
            }

            value += FollowUpWeight * TakeScore(us);
        }

        if (clone.IsGameOver)
        {
            return value + TerminalValue(clone.Board, ourTeamId);
        }

        // четвёртый полуход: противник наказывает неудачный доигрыш
        if (UseSecondEnemyReply && UseFollowUpTurn)
        {
            enemy.ResetRecording();
            int replyTurnNumber = enemyTurnNumber + 2;
            while (clone.IsGameOver == false && clone.TurnNumber == replyTurnNumber && played < MaxSimTurns)
            {
                clone.Turn();
                played++;
            }

            value -= SecondEnemyReplyWeight * TakeScore(enemy);
        }

        return value;
    }

    /// <summary>
    /// Лучшая ценность хода игрока: ходов не было - выигрыша тоже нет
    /// </summary>
    private static double TakeScore(PolicyPlayer player) =>
        double.IsNegativeInfinity(player.BestChosenScore) ? 0 : player.BestChosenScore;

    /// <summary>
    /// Цена конца партии: победа или ничья стоят всех монет, поражение - тоже
    /// </summary>
    private static double TerminalValue(Board board, int ourTeamId)
    {
        int maxCoins = board.Teams.Max(team => team.Coins);
        if (board.Teams[ourTeamId].Coins < maxCoins)
        {
            return -WinScore;
        }

        bool isTie = board.Teams.Count(team => team.Coins == maxCoins) > 1;
        return isTie ? 0 : WinScore;
    }
}
