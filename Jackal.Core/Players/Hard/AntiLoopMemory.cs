using System;
using System.Collections.Generic;
using System.Linq;
using Jackal.Core.Domain;

namespace Jackal.Core.Players.Hard;

/// <summary>
/// Память последнего хода каждого пирата: ловит ходы-маятники.
/// Жадная политика в пустых зонах (вода, море у берега, закрытые клетки перед кораблём)
/// видит одинаковые цены хода туда и обратно - разыгрывает их случайно и ходит по кругу.
/// Обратный ход получает штраф, маятник останавливается
/// </summary>
internal sealed class AntiLoopMemory
{
    private readonly Dictionary<Guid, (Position From, Position To)> _lastMoves = [];

    /// <summary>
    /// Ход-маятник: пират возвращается на клетку, из которой только что пришёл
    /// </summary>
    public bool IsReverse(Guid pirateId, Position from, Position to)
    {
        return _lastMoves.TryGetValue(pirateId, out var last) && last.To == from && last.From == to;
    }

    /// <summary>
    /// Запомнить сделанный ход пирата
    /// </summary>
    public void Remember(Guid pirateId, Position from, Position to)
    {
        _lastMoves[pirateId] = (from, to);
    }

    /// <summary>
    /// Забыть всё: новая игра
    /// </summary>
    public void Clear()
    {
        _lastMoves.Clear();
    }

    /// <summary>
    /// Забыть ходы погибших пиратов
    /// </summary>
    public void ForgetAbsent(Board board)
    {
        var alive = board.AllPirates.Select(pirate => pirate.Id).ToHashSet();
        var gone = _lastMoves.Keys.Where(id => alive.Contains(id) == false).ToList();
        foreach (var id in gone)
        {
            _lastMoves.Remove(id);
        }
    }
}
