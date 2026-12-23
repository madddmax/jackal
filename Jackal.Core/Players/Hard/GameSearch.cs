using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Jackal.Core.Players.Medium;

namespace Jackal.Core.Players.Hard;

/// <summary>
/// Поиск вперёд с бюджетом времени: кандидаты - лучшие ходы по жадной оценке,
/// каждый проверяется партией на копии игры. Партия доигрывается полуходами волнами:
/// за волну все живые кандидаты углубляются на один полуход, после каждой волны
/// ветки, отставшие от лидера, отсекаются, а волны продолжаются, пока позволяет бюджет времени.
/// Ценность кандидата: его польза минус ответы противника плюс наши доигрыши,
/// со скидкой в половину за каждую пару полуходов; конец партии стоит всех монет.
/// Настоящая игра при поиске не меняется - вся партия играется на копии
/// </summary>
internal static class GameSearch
{
    /// <summary>
    /// Сколько лучших жадных ходов проверяем партией вперёд
    /// </summary>
    public const int MaxCandidates = 5;

    /// <summary>
    /// Если жадный лидер опережает второго кандидата заметно сильнее ответа противника,
    /// поиск выбор не поменяет - не запускаем его вовсе
    /// </summary>
    public const double ObviousGap = 1.0;

    /// <summary>
    /// Бюджет времени поиска одного решения, мс:
    /// полуходы добавляются волнами, пока бюджет позволяет
    /// </summary>
    public const int TimeBudgetMs = 50;

    /// <summary>
    /// Максимум полуходов симуляции: глубже этой глубины вклад в ценность уже шум
    /// </summary>
    private const int MaxPhases = 8;

    /// <summary>
    /// Отбрасывать ветки, отставшие от лидера больше этой величины
    /// </summary>
    private const double PruneValueMargin = 1.0;

    /// <summary>
    /// Ценность конца партии в симуляции: победа или поражение стоят всех монет
    /// </summary>
    public const double WinScore = 1000.0;

    /// <summary>
    /// Лимит полуходов одной ветки на случай непредвиденного застревания
    /// </summary>
    private const int MaxSimTurns = 160;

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

        var stopwatch = Stopwatch.StartNew();
        var sims = candidates
            .Select(candidate => CreateSim(state, candidate, scores[candidate]))
            .Where(sim => sim != null)
            .Cast<Sim>()
            .ToList();

        // волны полуходов: за волну каждый живой кандидат углубляется на один полуход
        for (int phase = 1; phase <= MaxPhases && stopwatch.ElapsedMilliseconds < TimeBudgetMs; phase++)
        {
            AdvanceWave(sims, phase);
            PruneLostBranches(sims);

            if (sims.All(sim => sim.Finished))
            {
                break;
            }
        }

        double bestValue = sims.Max(sim => sim.Value);
        var bestCandidates = sims
            .Where(sim => sim.Value >= bestValue - 1e-9)
            .Select(sim => sim.CandidateNum)
            .ToList();

        return (bestCandidates[rnd.Next(bestCandidates.Count)], null);
    }

    /// <summary>
    /// Симулятор одного кандидата: копия игры с партией, доигрываемой по полуходам
    /// </summary>
    private sealed class Sim
    {
        public required Game Clone;
        public required PolicyPlayer Us;
        public required PolicyPlayer Enemy;
        public required int CandidateNum;
        public required int TeamId;
        public required int AllyTeamId;
        public required int TeamsCount;
        public int OurTurnNumber;
        public int Played;
        public double Value;
        public bool Finished;
    }

    /// <summary>
    /// Создать симулятор кандидата: копия игры, ход кандидата и доигрывание его составного хода
    /// </summary>
    private static Sim? CreateSim(GameState state, int candidateNum, double rootScore)
    {
        // игроки подставляются по индексу команды: наш - за нашу команду, политика противника - за остальные
        var players = new IPlayer[state.Board.Teams.Length];
        var us = new PolicyPlayer();
        us.ScriptFirstMove(candidateNum, state.SearchInfo.TurnNumber);
        var enemy = new PolicyPlayer();
        for (int team = 0; team < players.Length; team++)
        {
            players[team] = team == state.TeamId ? us : enemy;
        }

        Game? clone = Game.CloneForSearch(state, players);
        if (clone == null)
        {
            return null;
        }

        int turnNumber = clone.TurnNumber;
        int played = 0;
        clone.Turn();
        played++;
        while (clone.IsGameOver == false && clone.TurnNumber == turnNumber && played < MaxSimTurns)
        {
            clone.Turn();
            played++;
        }

        double value = rootScore;
        if (clone.IsGameOver)
        {
            value += TerminalValue(clone.Board, state.TeamId, state.Board.Teams[state.TeamId].AllyTeamId ?? -1);
        }

        return new Sim
        {
            Clone = clone,
            Us = us,
            Enemy = enemy,
            CandidateNum = candidateNum,
            TeamId = state.TeamId,
            AllyTeamId = state.Board.Teams[state.TeamId].AllyTeamId ?? -1,
            TeamsCount = state.Board.Teams.Length,
            OurTurnNumber = turnNumber,
            Played = played,
            Value = value,
            Finished = clone.IsGameOver
        };
    }

    /// <summary>
    /// Волна полуходов: за волну каждая живая ветка играет один командный ход.
    /// Ходит команда с номером (своя + номер фазы) по кругу: за наш ход и ход союзника
    /// ценность ветки растёт, за ход противника - падает; вес падает вдвое за пару полуходов
    /// </summary>
    private static void AdvanceWave(List<Sim> sims, int phase)
    {
        double weight = 1.0 / (1 << ((phase - 1) / 2));

        foreach (var sim in sims.Where(sim => sim.Finished == false))
        {
            int moverTeam = (sim.TeamId + phase) % sim.TeamsCount;
            bool moverIsEnemy = moverTeam != sim.TeamId && moverTeam != sim.AllyTeamId;
            var recorder = moverIsEnemy ? sim.Enemy : sim.Us;
            recorder.ResetRecording();

            int phaseTurnNumber = sim.OurTurnNumber + phase;
            while (sim.Clone.IsGameOver == false &&
                   sim.Clone.TurnNumber == phaseTurnNumber &&
                   sim.Played < MaxSimTurns)
            {
                sim.Clone.Turn();
                sim.Played++;
            }

            double gain = TakeScore(recorder);

            // вес хода противника делится на число противников: в 4-игровой партии
            // ходы соперников ослабляют не только нас, но и друг друга
            double enemyFactor = sim.TeamsCount > 2 ? 1.0 / (sim.TeamsCount - 1) : 1.0;
            sim.Value += (moverIsEnemy ? -1 : 1) * weight * enemyFactor * gain;

            if (sim.Clone.IsGameOver)
            {
                sim.Value += TerminalValue(sim.Clone.Board, sim.TeamId, sim.AllyTeamId);
                sim.Finished = true;
            }
        }
    }

    /// <summary>
    /// Отсечь ветки, отставшие от лидера больше допустимого:
    /// углублять заведомо проигранные ветки - трата бюджета
    /// </summary>
    private static void PruneLostBranches(List<Sim> sims)
    {
        double maxValue = sims.Max(sim => sim.Value);
        foreach (var sim in sims.Where(sim => sim.Finished == false && sim.Value < maxValue - PruneValueMargin))
        {
            sim.Finished = true;
        }
    }

    /// <summary>
    /// Лучшая ценность хода игрока: ходов не было - выигрыша тоже нет
    /// </summary>
    private static double TakeScore(PolicyPlayer player) =>
        double.IsNegativeInfinity(player.BestChosenScore) ? 0 : player.BestChosenScore;

    /// <summary>
    /// Цена конца партии: победа или ничья стоят всех монет, поражение - тоже.
    /// В режиме 2x2 монеты синхронизированы в паре - сравниваем суммарные монеты пар
    /// </summary>
    private static double TerminalValue(Board board, int ourTeamId, int allyTeamId)
    {
        int ourPairCoins = board.Teams[ourTeamId].Coins +
                           (allyTeamId >= 0 ? board.Teams[allyTeamId].Coins : 0);

        var otherPairCoins = board.Teams
            .Where(team => team.Id != ourTeamId && team.Id != allyTeamId)
            .GroupBy(team => team.AllyTeamId.HasValue ? Math.Min(team.Id, team.AllyTeamId.Value) : team.Id)
            .Select(group => group.Sum(team => team.Coins))
            .ToList();

        int maxOtherPairCoins = otherPairCoins.Count > 0 ? otherPairCoins.Max() : 0;

        if (ourPairCoins < maxOtherPairCoins)
        {
            return -WinScore;
        }

        bool isTie = ourPairCoins == maxOtherPairCoins;
        return isTie ? 0 : WinScore;
    }
}
