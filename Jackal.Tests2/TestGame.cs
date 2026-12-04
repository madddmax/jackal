using System;
using System.Collections.Generic;
using Jackal.Core;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Jackal.Core.Players;

namespace Jackal.Tests2;

/// <summary>
/// Класс обертка для тестирования игры,
/// чтобы не плодить зависимости на Game
/// </summary>
public class TestGame
{
    /// <summary>
    /// Тестовая игра
    /// </summary>
    private readonly Game _testGame;
    
    /// <summary>
    /// Игровое поле
    /// </summary>
    public Board Board => _testGame.Board;
    
    /// <summary>
    /// Текущий ход - определяет какая команда ходит
    /// </summary>
    public int TurnNumber => _testGame.TurnNumber;

    /// <summary>
    /// Конец игры
    /// </summary>
    public bool IsGameOver => _testGame.IsGameOver;

    /// <summary>
    /// Игровое сообщение
    /// </summary>
    public string GameMessage => _testGame.GameMessage;

    /// <summary>
    /// Индекс игрока чей ход,
    /// отличается от ИД команды при розыгрыше хи-хи травы
    /// </summary>
    public int CurrentPlayerIndex => _testGame.CurrentPlayerIndex;

    /// <summary>
    /// Состояние дополнительного хода
    /// </summary>
    public SubTurnState SubTurn => _testGame.SubTurn;

    /// <summary>
    /// Конструктор, всегда тестируем - производим ход только одной командой.
    /// Пиратов команды противника добавляем отдельно, за них не ходим.
    /// </summary>
    /// <param name="generator">Генератор карты</param>
    /// <param name="mapSize">Размер карты вместе с морем, по умолчанию минимальный 5x5 (поле из 5 клеток)</param>
    /// <param name="piratesPerPlayer">Пиратов в команде, по умолчанию 1</param>
    /// <param name="players">Игроки, по умолчанию один живой игрок;
    /// несколько игроков нужны для проверки режима хи-хи травы (кто выбирает ход)</param>
    public TestGame(IMapGenerator generator, int mapSize = 5, int piratesPerPlayer = 1, IPlayer[]? players = null)
    {
        IPlayer[] gamePlayers = players ?? [new HumanPlayer(1, "HumanPlayer")];
        var gameRequest = new GameRequest(
            mapSize, generator, gamePlayers, GameModeType.FreeForAll, piratesPerPlayer
        );
        _testGame = new Game(gameRequest);
    }

    /// <summary>
    /// Добавить монету в игру
    /// </summary>
    /// <param name="coinPosition">Позиция монеты</param>
    public void AddCoin(TilePosition coinPosition)
    {
        if (Board.Map[coinPosition.Position].Type == TileType.Unknown)
        {
            throw new Exception("Tile must not be Unknown");
        }

        _testGame.CoinsOnMap++;
        Board.Map[coinPosition].Coins++;
    }
    
    /// <summary>
    /// Добавить вражескую команду и пирата в игру,
    /// при этом не добавляем сущность игрока противника
    /// следовательно ход не будет передаваться вражеской команде
    /// </summary>
    /// <param name="piratePosition">Позиция пирата противника</param>
    /// <param name="coins">Количество затащенных монет</param>
    /// <param name="type">Тип пирата</param>
    public void AddEnemyTeamAndPirate(TilePosition piratePosition, int coins = 0, PirateType type = PirateType.Usual)
    {
        const int enemyTeamId = 1;
        
        // помещаем корабль противника сверху на противоположный берег
        var shipPosition = new Position((Board.MapSize - 1) / 2, Board.MapSize - 1);
        var enemyTeam = new Team(enemyTeamId, "Test enemy team", 0, shipPosition, [])
        {
            Coins = coins,
            EnemyTeamIds = [0]
        };

        Board.Teams[0].EnemyTeamIds = [1];
        Board.Teams = [Board.Teams[0], enemyTeam];
        _testGame.AddPirate(enemyTeamId, piratePosition, type);
    }

    /// <summary>
    /// Добавить ещё одного пирата противника, после AddEnemyTeamAndPirate
    /// </summary>
    /// <param name="piratePosition">Позиция пирата противника</param>
    /// <param name="type">Тип пирата</param>
    public void AddEnemyPirate(TilePosition piratePosition, PirateType type = PirateType.Usual)
    {
        const int enemyTeamId = 1;

        _testGame.AddPirate(enemyTeamId, piratePosition, type);
    }

    /// <summary>
    /// Добавить своего пирата в игру
    /// </summary>
    /// <param name="piratePosition">Позиция своего пирата</param>
    /// <param name="type">Тип пирата</param>
    public void AddOwnTeamPirate(TilePosition piratePosition, PirateType type)
    {
        const int ownTeamId = 0;
        
        _testGame.AddPirate(ownTeamId, piratePosition, type);
    }

    /// <summary>
    /// Убрать пирата из игры
    /// </summary>
    /// <param name="pirate">Пират</param>
    public void KillPirate(Pirate pirate) => _testGame.KillPirate(pirate);
    
    /// <summary>
    /// Получить возможные ходы
    /// </summary>
    public List<Move> GetAvailableMoves()
    {
        return _testGame.GetAvailableMoves();
    }
    
    /// <summary>
    /// Сделать ход по умолчанию,
    /// выбирает первый доступный ход,
    /// если ход всего один то сделает его
    /// </summary>
    /// <param name="moveNum">Номер хода</param>
    /// <param name="pirateId">ИД пирата, которым делаем ход, по умолчанию первый доступный пират</param>
    public void Turn(int moveNum = 0, Guid? pirateId = null)
    {
        if (_testGame.CurrentPlayer is IHumanPlayer humanPlayer)
        {
            humanPlayer.SetMove(moveNum, pirateId);
        }
        
        _testGame.Turn();
    }
    
    /// <summary>
    /// Сделать ход по координатам целевой клетки
    /// </summary>
    /// <param name="x">X координата куда делаем ход</param>
    /// <param name="y">Y координата куда делаем ход</param>
    /// <param name="withCoin">С монетой</param>
    /// <param name="withBigCoin">С большой монетой</param>
    public void SetMoveAndTurn(int x, int y, bool withCoin = false, bool withBigCoin = false)
    {
        var position = new TilePosition(x, y);
        var moves = _testGame.GetAvailableMoves();
        var moveNum = moves.FindIndex(a =>
            a.To == position && a.WithCoin == withCoin && a.WithBigCoin == withBigCoin &&
            a.WithRumOnMissioner == false && a.WithRumOnFriday == false && a.WithBuyTile == false
        );
        Turn(moveNum);
    }

    /// <summary>
    /// Сделать ход по позициям клеток,
    /// используется если несколько пиратов
    /// и надо выбрать с какой клетки делать ход
    /// </summary>
    /// <param name="from">Позиция откуда делаем ход</param>
    /// <param name="to">Позиция куда делаем ход</param>
    public void SetMoveAndTurn(TilePosition from, TilePosition to)
    {
        var moves = _testGame.GetAvailableMoves();
        var moveNum = moves.FindIndex(a =>
            a.From == from && a.To == to && a.WithRumOnMissioner == false && a.WithRumOnFriday == false &&
            a.WithBuyTile == false
        );
        Turn(moveNum);
    }

    /// <summary>
    /// Сделать ход конкретным пиратом по позициям клеток,
    /// используется если на одной клетке несколько пиратов
    /// и ход доступен не всем
    /// </summary>
    /// <param name="from">Позиция откуда делаем ход</param>
    /// <param name="to">Позиция куда делаем ход</param>
    /// <param name="pirate">Пират, которым делаем ход</param>
    /// <param name="withCoin">С монетой</param>
    public void SetMoveAndTurn(TilePosition from, TilePosition to, Pirate pirate, bool withCoin = false)
    {
        var moves = _testGame.GetAvailableMoves();
        var moveNum = moves.FindIndex(a =>
            a.From == from && a.To == to &&
            !a.WithRumBottle && a.WithRumOnMissioner == false && a.WithRumOnFriday == false && a.WithBuyTile == false &&
            a.WithCoin == withCoin && a.WithBigCoin == false
        );
        Turn(moveNum, pirate.Id);
    }

    /// <summary>
    /// Сделать ход покупкой клетки за монету по координатам клетки
    /// </summary>
    /// <param name="x">X координата покупаемой клетки</param>
    /// <param name="y">Y координата покупаемой клетки</param>
    public void BuyTileAndTurn(int x, int y)
    {
        var position = new TilePosition(x, y);
        var moves = _testGame.GetAvailableMoves();
        var moveNum = moves.FindIndex(a => a.To == position && a.WithBuyTile);
        Turn(moveNum);
    }
}