using System;
using System.Collections.Generic;
using Jackal.Core.Domain;

namespace Jackal.Core.Players.Hard;

/// <summary>
/// Игрок жадной политики для симуляции поиска: первым ходом сыгрывает заданного кандидата,
/// дальше ходит как обычный жадный бот. Записывает лучшую ценность выбранного хода -
/// так поиск узнаёт, сколько зарабатывает противник своим ответом и сколько мы следующим ходом.
/// Клетка разлома помнится между полуходами составного хода
/// </summary>
internal sealed class PolicyPlayer : IPlayer
{
    private Random _rnd = new(1);

    private Position? _quakeFirstCell;

    private int? _scriptedMoveNum;

    /// <summary>
    /// Лучшая ценность выбранного хода с момента последней записи
    /// </summary>
    public double BestChosenScore { get; private set; }

    /// <summary>
    /// Задать первый ход симуляции - кандидата поиска
    /// </summary>
    public void ScriptFirstMove(int moveNum)
    {
        _scriptedMoveNum = moveNum;
    }

    /// <summary>
    /// Начать новую запись ценности выбранного хода
    /// </summary>
    public void ResetRecording()
    {
        BestChosenScore = double.NegativeInfinity;
    }

    public void OnNewGame()
    {
        _rnd = new Random(1);
        _quakeFirstCell = null;
    }

    public (int moveNum, Guid? pirateId) OnMove(GameState gameState)
    {
        Move[] moves = gameState.AvailableMoves;

        if (_scriptedMoveNum.HasValue)
        {
            int scripted = _scriptedMoveNum.Value;
            _scriptedMoveNum = null;

            if (moves[scripted].WithQuakeFirst)
            {
                _quakeFirstCell = moves[scripted].To.Position;
            }

            return (scripted, null);
        }

        var (scores, bestMoveNum) = GreedyChooser.ScoreMoves(gameState, _rnd, _quakeFirstCell);
        double chosenScore = scores[bestMoveNum];
        if (double.IsNegativeInfinity(chosenScore) == false)
        {
            BestChosenScore = Math.Max(BestChosenScore, chosenScore);
        }

        return (bestMoveNum, null);
    }
}
