using System;
using System.Collections.Generic;
using System.Linq;
using Jackal.Core;
using Jackal.Core.Domain;
using Jackal.Core.Players;
using Xunit;

namespace Jackal.Tests2.GameTests;

/// <summary>
/// Признак гибельного хода для подсказки игроку совпадает с исходом хода
/// </summary>
public class DeathMoveTests
{
    private const int OwnTeamId = 0;
    private const int EnemyTeamId = 1;

    /// <summary>
    /// Игра с заданными клетками, пират команды высадился с корабля на клетку (2, 1)
    /// </summary>
    private static TestGame Start(Dictionary<Position, TileParams> tiles)
    {
        var game = new TestGame(new FixedMapGenerator(tiles, []));
        game.Turn();
        return game;
    }

    private static Pirate PirateOf(TestGame game, int teamId, PirateType type) =>
        game.Board.Teams[teamId].Pirates.Single(p => p.Type == type);

    /// <summary>
    /// Гибельный ли ход для героя - как его вычисляет хост для подсказки
    /// </summary>
    private static bool IsDeath(Board board, int teamId, Move move, Pirate pirate) =>
        move.IsPirateMoving && board.IsDeathMove(board.Teams[teamId], pirate, move.To);

    private static bool IsAlive(TestGame game, Pirate pirate) =>
        game.Board.Teams[pirate.TeamId].Pirates.Contains(pirate);

    private static Move MoveTo(List<Move> moves, TilePosition from, int x, int y, int level = 0) =>
        moves.Single(m => m.From == from && m.To == new TilePosition(x, y, level));

    [Fact]
    public void PirateStepsOnCannibal_IsDeathMoveAndDies()
    {
        // Arrange - пират рядом с открытым людоедом
        var game = Start(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.Cannibal(),
        });
        game.Board.OpenTile(new Position(2, 2));
        var pirate = PirateOf(game, OwnTeamId, PirateType.Usual);

        var moves = game.GetAvailableMoves();
        var move = MoveTo(moves, pirate.Position, 2, 2);

        // Assert - шаг на людоеда гибельный
        Assert.True(IsDeath(game.Board, OwnTeamId, move, pirate));

        // Act
        game.Turn(moves.IndexOf(move), pirate.Id);

        // Assert - пират погиб
        Assert.False(IsAlive(game, pirate));
    }

    [Fact]
    public void PirateAndFridayOnOneTile_StepOnCannibal_IsDeathMoveForPirateOnly()
    {
        // Arrange - пират и Пятница на одной клетке рядом с людоедом
        var game = Start(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.Cannibal(),
        });
        game.Board.OpenTile(new Position(2, 2));
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var pirate = PirateOf(game, OwnTeamId, PirateType.Usual);
        var friday = PirateOf(game, OwnTeamId, PirateType.Friday);

        var moves = game.GetAvailableMoves();
        var move = MoveTo(moves, pirate.Position, 2, 2);

        // Assert - ход один на двоих, гибель грозит только обычному пирату
        Assert.Equal(2, game.Board.GetMoveActors(OwnTeamId, move).Count);
        Assert.True(IsDeath(game.Board, OwnTeamId, move, pirate));
        Assert.False(IsDeath(game.Board, OwnTeamId, move, friday));

        // Act - на людоеда заходит Пятница
        game.Turn(moves.IndexOf(move), friday.Id);

        // Assert - Пятница жив
        Assert.True(IsAlive(game, friday));
        Assert.Equal(new TilePosition(2, 2), friday.Position);
    }

    [Fact]
    public void PirateStepsOnEnemyShip_IsDeathMoveAndDies()
    {
        // Arrange - за клеткой пирата стрелки, одна из них ведёт на чужой корабль
        var game = Start(new Dictionary<Position, TileParams>
        {
            [new Position(2, 3)] = TileParams.FourArrowsPerpendicular(),
        });
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2));
        game.Board.OpenTile(new Position(2, 3));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 4));
        var pirate = PirateOf(game, OwnTeamId, PirateType.Usual);

        var moves = game.GetAvailableMoves();
        var shipMove = MoveTo(moves, pirate.Position, 2, 4);

        // Assert - шаг на чужой корабль гибельный,
        // нырки с тех же стрелок в пустую воду - нет
        Assert.True(IsDeath(game.Board, OwnTeamId, shipMove, pirate));
        Assert.Contains(moves, m => m.To == new TilePosition(1, 3));
        Assert.All(moves.Where(m => m != shipMove), m => Assert.False(IsDeath(game.Board, OwnTeamId, m, pirate)));

        // Act
        game.Turn(moves.IndexOf(shipMove), pirate.Id);

        // Assert - пират погиб на чужом корабле
        Assert.False(IsAlive(game, pirate));
    }

    [Fact]
    public void FridayStepsOnOccupiedEnemyShipByArrow_IsDeathMoveAndDies()
    {
        // Arrange - Пятница рядом со стрелками, одна из них ведёт на чужой корабль,
        // на корабле стоит враг
        var game = Start(new Dictionary<Position, TileParams>
        {
            [new Position(2, 3)] = TileParams.FourArrowsPerpendicular(),
        });
        game.Board.OpenTile(new Position(2, 2));
        game.Board.OpenTile(new Position(2, 3));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 4));
        game.AddOwnTeamPirate(new TilePosition(2, 2), PirateType.Friday);
        var friday = PirateOf(game, OwnTeamId, PirateType.Friday);
        var enemy = PirateOf(game, EnemyTeamId, PirateType.Usual);

        var moves = game.GetAvailableMoves();
        var shipMove = MoveTo(moves, friday.Position, 2, 4);

        // Assert - шаг по стрелке на занятый чужой корабль доступен Пятнице и гибелен для него,
        // остальные ходы Пятницы - в пустую воду и на закрытые клетки - нет
        Assert.Equal([friday], game.Board.GetMoveActors(OwnTeamId, shipMove));
        Assert.True(IsDeath(game.Board, OwnTeamId, shipMove, friday));
        Assert.All(
            moves.Where(m => m.From == friday.Position && m != shipMove),
            m => Assert.False(IsDeath(game.Board, OwnTeamId, m, friday)));

        // Act
        game.Turn(moves.IndexOf(shipMove), friday.Id);

        // Assert - Пятница погиб на чужом корабле, враг на корабле не тронут
        Assert.Equal([friday], game.Board.DeadPirates);
        Assert.Equal(new TilePosition(2, 4), enemy.Position);
        Assert.Contains(enemy, game.Board.Teams[EnemyTeamId].Pirates);
    }

    [Fact]
    public void FridaySwimsToOccupiedEnemyShip_IsDeathMoveAndDies()
    {
        // Arrange - Пятница нашей команды плывёт рядом с чужим кораблём,
        // на корабле стоит Пятница противника
        var game = Start([]);
        game.AddEnemyTeamAndPirate(new TilePosition(2, 4), type: PirateType.Friday);
        game.AddOwnTeamPirate(new TilePosition(3, 4), PirateType.Friday);
        var friday = PirateOf(game, OwnTeamId, PirateType.Friday);
        var enemyFriday = PirateOf(game, EnemyTeamId, PirateType.Friday);

        var moves = game.GetAvailableMoves();
        var shipMove = MoveTo(moves, friday.Position, 2, 4);

        // Assert - заплыв на занятый чужой корабль доступен Пятнице и гибелен для него,
        // заплывы в пустую воду - нет
        Assert.Equal([friday], game.Board.GetMoveActors(OwnTeamId, shipMove));
        Assert.True(IsDeath(game.Board, OwnTeamId, shipMove, friday));
        Assert.All(
            moves.Where(m => m.From == friday.Position && m != shipMove),
            m => Assert.False(IsDeath(game.Board, OwnTeamId, m, friday)));

        // Act
        game.Turn(moves.IndexOf(shipMove), friday.Id);

        // Assert - наш Пятница погиб на чужом корабле,
        // Пятница противника остался в своей команде - его не переманили
        Assert.Equal([friday], game.Board.DeadPirates);
        Assert.Equal(EnemyTeamId, enemyFriday.TeamId);
        Assert.Equal(new TilePosition(2, 4), enemyFriday.Position);
        Assert.Contains(enemyFriday, game.Board.Teams[EnemyTeamId].Pirates);
    }

    [Fact]
    public void CannonFiresFridayOnOccupiedEnemyShip_Turn_FridayDies()
    {
        // Arrange - открытая пушка в месте высадки стреляет в чужой корабль, на корабле стоит враг
        var game = new TestGame(new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(2, 1)] = TileParams.Cannon(DirectionType.Up),
        }, []));
        game.Board.OpenTile(new Position(2, 1));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 4));
        game.AddOwnTeamPirate(new TilePosition(2, 0), PirateType.Friday);
        var friday = PirateOf(game, OwnTeamId, PirateType.Friday);
        var enemy = PirateOf(game, EnemyTeamId, PirateType.Usual);

        var moves = game.GetAvailableMoves();
        var move = MoveTo(moves, friday.Position, 2, 1);

        // Assert - шаг на пушку гибельный: пушка выстреливает на чужой корабль
        Assert.True(IsDeath(game.Board, OwnTeamId, move, friday));

        // Act
        game.Turn(moves.IndexOf(move), friday.Id);

        // Assert - Пятница погиб на чужом корабле, обычный пират команды и враг живы
        Assert.Equal([friday], game.Board.DeadPirates);
        Assert.True(IsAlive(game, PirateOf(game, OwnTeamId, PirateType.Usual)));
        Assert.Equal(new TilePosition(2, 4), enemy.Position);
    }

    [Fact]
    public void FridayOpensArrowToOccupiedEnemyShip_OnlyStepIsDeathMoveAndDies()
    {
        // Arrange - за закрытой стрелкой вверх чужой корабль, на корабле стоит враг
        var game = Start(new Dictionary<Position, TileParams>
        {
            [new Position(2, 3)] = TileParams.OneArrowUp(),
        });
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 4));
        game.AddOwnTeamPirate(new TilePosition(2, 2), PirateType.Friday);
        var friday = PirateOf(game, OwnTeamId, PirateType.Friday);
        var enemy = PirateOf(game, EnemyTeamId, PirateType.Usual);

        // Act - Пятница открывает стрелку
        game.SetMoveAndTurn(new TilePosition(2, 2), new TilePosition(2, 3));

        // Assert - продолжить стрелку можно только шагом на корабль, он гибельный,
        // Пятница ещё жив на клетке стрелки
        var shipMove = Assert.Single(game.GetAvailableMoves());
        Assert.Equal(new TilePosition(2, 3), shipMove.From);
        Assert.Equal(new TilePosition(2, 4), shipMove.To);
        Assert.True(IsDeath(game.Board, OwnTeamId, shipMove, friday));
        Assert.True(IsAlive(game, friday));
        Assert.Null(game.Board.DeadPirates);

        // Act - шаг на чужой корабль
        game.Turn(0, friday.Id);

        // Assert - Пятница погиб на чужом корабле, враг на корабле не тронут
        Assert.Equal([friday], game.Board.DeadPirates);
        Assert.Equal(new TilePosition(2, 4), enemy.Position);
        Assert.Contains(enemy, game.Board.Teams[EnemyTeamId].Pirates);
    }

    [Fact]
    public void PirateNearAllyShip_InTwoPlayersInTeamMode_ShipIsNotDeathMove()
    {
        // Arrange - игра 2х2, команды 0 и 2 союзники
        IPlayer[] players =
        [
            new HumanPlayer(1, "HumanPlayer1"),
            new HumanPlayer(2, "HumanPlayer2"),
            new HumanPlayer(3, "HumanPlayer3"),
            new HumanPlayer(4, "HumanPlayer4"),
        ];
        var game = new Game(new GameRequest(5, new FixedMapGenerator([], []), players, GameModeType.TwoPlayersInTeam, 1));
        ((IHumanPlayer)game.CurrentPlayer).SetMove(0, null);
        game.Turn();
        var team = game.Board.Teams[0];
        var pirate = team.Pirates.Single(p => p.Type == PirateType.Usual);

        // Assert - корабль союзника не гибелен, корабли противников - гибельны
        Assert.False(game.Board.IsDeathMove(team, pirate, new TilePosition(game.Board.Teams[2].ShipPosition)));
        Assert.True(game.Board.IsDeathMove(team, pirate, new TilePosition(game.Board.Teams[1].ShipPosition)));
        Assert.True(game.Board.IsDeathMove(team, pirate, new TilePosition(game.Board.Teams[3].ShipPosition)));
    }

    [Fact]
    public void PirateAttacksEnemyOnEmptyTile_IsNotDeathMoveAndSurvives()
    {
        // Arrange - пират рядом с чужим пиратом
        var game = Start([]);
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2));
        var pirate = PirateOf(game, OwnTeamId, PirateType.Usual);
        var enemy = PirateOf(game, EnemyTeamId, PirateType.Usual);

        var moves = game.GetAvailableMoves();
        var move = MoveTo(moves, pirate.Position, 2, 2);

        // Assert - обычная атака не гибельна
        Assert.False(IsDeath(game.Board, OwnTeamId, move, pirate));

        // Act
        game.Turn(moves.IndexOf(move), pirate.Id);

        // Assert - пират жив и стоит на клетке, враг улетел на свой корабль
        Assert.True(IsAlive(game, pirate));
        Assert.Equal(new TilePosition(2, 2), pirate.Position);
        Assert.Equal(game.Board.Teams[EnemyTeamId].ShipPosition, enemy.Position.Position);
    }

    [Fact]
    public void FridayStepsOnEnemyMissioner_IsDeathMoveAndBothDie()
    {
        // Arrange - Пятница рядом с чужим миссионером в обычном состоянии
        var game = Start([]);
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Missioner);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = PirateOf(game, OwnTeamId, PirateType.Friday);
        var missioner = PirateOf(game, EnemyTeamId, PirateType.Missioner);

        var moves = game.GetAvailableMoves();
        var move = MoveTo(moves, friday.Position, 2, 2);

        // Assert - ход может сделать только Пятница, для него он гибельный
        Assert.Equal([friday], game.Board.GetMoveActors(OwnTeamId, move));
        Assert.True(IsDeath(game.Board, OwnTeamId, move, friday));

        // Act
        game.Turn(moves.IndexOf(move), friday.Id);

        // Assert - погибли оба
        Assert.False(IsAlive(game, friday));
        Assert.False(IsAlive(game, missioner));
    }

    [Fact]
    public void MissionerStepsOnEnemyFriday_IsDeathMoveAndBothDie()
    {
        // Arrange - миссионер в обычном состоянии рядом с чужой Пятницей
        var game = Start([]);
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Friday);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);
        var missioner = PirateOf(game, OwnTeamId, PirateType.Missioner);
        var friday = PirateOf(game, EnemyTeamId, PirateType.Friday);

        var moves = game.GetAvailableMoves();
        var move = MoveTo(moves, missioner.Position, 2, 2);

        // Assert - ход может сделать только миссионер, для него он гибельный
        Assert.Equal([missioner], game.Board.GetMoveActors(OwnTeamId, move));
        Assert.True(IsDeath(game.Board, OwnTeamId, move, missioner));

        // Act
        game.Turn(moves.IndexOf(move), missioner.Id);

        // Assert - погибли оба
        Assert.False(IsAlive(game, missioner));
        Assert.False(IsAlive(game, friday));
    }

    [Fact]
    public void FridayStepsOnOwnMissioner_IsDeathMoveAndBothDie()
    {
        // Arrange - Пятница рядом с миссионером своей команды
        var game = Start([]);
        game.Board.OpenTile(new Position(2, 2));
        game.AddOwnTeamPirate(new TilePosition(2, 2), PirateType.Missioner);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = PirateOf(game, OwnTeamId, PirateType.Friday);
        var missioner = PirateOf(game, OwnTeamId, PirateType.Missioner);

        var moves = game.GetAvailableMoves();
        var move = MoveTo(moves, friday.Position, 2, 2);

        // Assert - встреча гибельна и для героев одной команды
        Assert.True(IsDeath(game.Board, OwnTeamId, move, friday));

        // Act
        game.Turn(moves.IndexOf(move), friday.Id);

        // Assert - погибли оба
        Assert.False(IsAlive(game, friday));
        Assert.False(IsAlive(game, missioner));
    }

    [Fact]
    public void FridayReturnsToOwnShipWithMissioner_IsDeathMoveAndBothDie()
    {
        // Arrange - миссионер команды на своём корабле, Пятница на берегу
        var game = Start([]);
        game.AddOwnTeamPirate(new TilePosition(2, 0), PirateType.Missioner);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = PirateOf(game, OwnTeamId, PirateType.Friday);
        var missioner = PirateOf(game, OwnTeamId, PirateType.Missioner);

        var moves = game.GetAvailableMoves();
        var move = MoveTo(moves, friday.Position, 2, 0);

        // Assert - подъём на корабль к миссионеру гибелен
        Assert.True(IsDeath(game.Board, OwnTeamId, move, friday));

        // Act
        game.Turn(moves.IndexOf(move), friday.Id);

        // Assert - погибли оба
        Assert.False(IsAlive(game, friday));
        Assert.False(IsAlive(game, missioner));
    }

    [Fact]
    public void MissionerSwimsToEnemyFriday_IsDeathMoveAndBothDie()
    {
        // Arrange - миссионер в обычном состоянии плывёт рядом с чужой Пятницей
        var game = Start([]);
        game.AddEnemyTeamAndPirate(new TilePosition(1, 1), type: PirateType.Friday);
        game.AddOwnTeamPirate(new TilePosition(1, 0), PirateType.Missioner);
        var missioner = PirateOf(game, OwnTeamId, PirateType.Missioner);
        var friday = PirateOf(game, EnemyTeamId, PirateType.Friday);

        var moves = game.GetAvailableMoves();
        var move = MoveTo(moves, missioner.Position, 1, 1);

        // Assert - заплыв к Пятнице гибелен, заплыв в пустую воду - нет
        Assert.True(IsDeath(game.Board, OwnTeamId, move, missioner));
        var emptyWaterMove = MoveTo(moves, missioner.Position, 0, 1);
        Assert.False(IsDeath(game.Board, OwnTeamId, emptyWaterMove, missioner));

        // Act
        game.Turn(moves.IndexOf(move), missioner.Id);

        // Assert - погибли оба
        Assert.False(IsAlive(game, missioner));
        Assert.False(IsAlive(game, friday));
    }

    [Fact]
    public void FridayStepsDownToMissionerOnSpinning_IsDeathMoveOnlyForThatLevel()
    {
        // Arrange - Пятница на вершине горы, уровнем ниже чужой миссионер в обычном состоянии, рядом крокодил
        var game = Start(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.SpinningMount(),
            [new Position(2, 3)] = TileParams.Crocodile(),
        });
        game.Board.OpenTile(new Position(2, 2));
        game.Board.OpenTile(new Position(2, 3));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2, 3), type: PirateType.Missioner);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = PirateOf(game, OwnTeamId, PirateType.Friday);
        var missioner = PirateOf(game, EnemyTeamId, PirateType.Missioner);

        // Act - Пятница заходит на гору
        var moves = game.GetAvailableMoves();
        var enterMove = MoveTo(moves, friday.Position, 2, 2, 4);
        Assert.False(IsDeath(game.Board, OwnTeamId, enterMove, friday));
        game.Turn(moves.IndexOf(enterMove), friday.Id);
        Assert.Equal(new TilePosition(2, 2, 4), friday.Position);

        moves = game.GetAvailableMoves();

        // Assert - на той же клетке два хода: спуск к миссионеру и выход с возвратом на вершину;
        // гибелен только спуск
        var stepDown = MoveTo(moves, friday.Position, 2, 2, 3);
        var crocodileReturn = MoveTo(moves, friday.Position, 2, 2, 4);
        Assert.True(IsDeath(game.Board, OwnTeamId, stepDown, friday));
        Assert.False(IsDeath(game.Board, OwnTeamId, crocodileReturn, friday));
        Assert.All(moves.Where(m => m != stepDown), m => Assert.False(IsDeath(game.Board, OwnTeamId, m, friday)));

        // Act - Пятница спускается к миссионеру
        game.Turn(moves.IndexOf(stepDown), friday.Id);

        // Assert - погибли оба
        Assert.False(IsAlive(game, friday));
        Assert.False(IsAlive(game, missioner));
    }

    [Fact]
    public void FridayStepsDownToEmptySpinningLevel_IsNotDeathMove()
    {
        // Arrange - Пятница на вершине горы, чужой миссионер на два уровня ниже
        var game = Start(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.SpinningMount(),
        });
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2, 1), type: PirateType.Missioner);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = PirateOf(game, OwnTeamId, PirateType.Friday);

        // Act - Пятница заходит на гору
        var moves = game.GetAvailableMoves();
        game.Turn(moves.IndexOf(MoveTo(moves, friday.Position, 2, 2, 4)), friday.Id);

        moves = game.GetAvailableMoves();
        var stepDown = MoveTo(moves, friday.Position, 2, 2, 3);

        // Assert - на уровне пусто, спуск не гибелен
        Assert.False(IsDeath(game.Board, OwnTeamId, stepDown, friday));

        // Act - Пятница спускается
        game.Turn(moves.IndexOf(stepDown), friday.Id);

        // Assert - Пятница жив на уровне выше миссионера
        Assert.True(IsAlive(game, friday));
        Assert.Equal(new TilePosition(2, 2, 3), friday.Position);
    }

    [Fact]
    public void FridayStepsOnMissionerInSingleOpenHole_IsNotDeathMoveAndNobodyDies()
    {
        // Arrange - Пятница рядом с единственной открытой пещерой, в ней чужой миссионер
        var game = Start(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.Hole(),
        });
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Missioner);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = PirateOf(game, OwnTeamId, PirateType.Friday);
        var missioner = PirateOf(game, EnemyTeamId, PirateType.Missioner);

        var moves = game.GetAvailableMoves();
        var move = MoveTo(moves, friday.Position, 2, 2);

        // Assert - в единственной пещере герои не атакуют друг друга
        Assert.False(IsDeath(game.Board, OwnTeamId, move, friday));

        // Act
        game.Turn(moves.IndexOf(move), friday.Id);

        // Assert - оба живы, Пятница застрял в пещере
        Assert.True(IsAlive(game, friday));
        Assert.True(IsAlive(game, missioner));
        Assert.True(friday.IsInHole);
    }

    [Fact]
    public void FridayStepsOnMissionerInOneOfTwoHoles_IsDeathMoveAndBothDie()
    {
        // Arrange - на карте две пещеры, в одной чужой миссионер, Пятница рядом с ней
        var game = Start(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.Hole(),
            [new Position(1, 2)] = TileParams.Hole(),
        });
        game.Board.OpenTile(new Position(2, 2));
        game.Board.OpenTile(new Position(1, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Missioner);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = PirateOf(game, OwnTeamId, PirateType.Friday);
        var missioner = PirateOf(game, EnemyTeamId, PirateType.Missioner);

        var moves = game.GetAvailableMoves();
        var move = MoveTo(moves, friday.Position, 2, 2);

        // Assert - это не единственная пещера, встреча в ней гибельна
        Assert.True(IsDeath(game.Board, OwnTeamId, move, friday));

        // Act
        game.Turn(moves.IndexOf(move), friday.Id);

        // Assert - погибли оба
        Assert.False(IsAlive(game, friday));
        Assert.False(IsAlive(game, missioner));
    }

    [Fact]
    public void FridayStepsOnMissionerInJungle_IsDeathMoveAndBothDie()
    {
        // Arrange - Пятница рядом с джунглями, в них чужой миссионер в обычном состоянии
        var game = Start(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.Jungle(),
        });
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Missioner);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = PirateOf(game, OwnTeamId, PirateType.Friday);
        var missioner = PirateOf(game, EnemyTeamId, PirateType.Missioner);

        var moves = game.GetAvailableMoves();
        var move = MoveTo(moves, friday.Position, 2, 2);

        // Assert - в джунглях нет драки, но встреча Пятницы с миссионером гибельна и там
        Assert.True(IsDeath(game.Board, OwnTeamId, move, friday));

        // Act
        game.Turn(moves.IndexOf(move), friday.Id);

        // Assert - погибли оба
        Assert.False(IsAlive(game, friday));
        Assert.False(IsAlive(game, missioner));
    }

    [Fact]
    public void FridayFiredByCannonToEnemyMissioner_IsDeathMoveAndBothDie()
    {
        // Arrange - Пятница рядом с пушкой, она выстреливает в воду к чужому миссионеру
        var game = Start(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.Cannon(DirectionType.Left),
        });
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(0, 2), type: PirateType.Missioner);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = PirateOf(game, OwnTeamId, PirateType.Friday);
        var missioner = PirateOf(game, EnemyTeamId, PirateType.Missioner);

        var moves = game.GetAvailableMoves();
        var move = MoveTo(moves, friday.Position, 2, 2);

        // Assert - шаг на пушку гибельный: герой прилетает к миссионеру
        Assert.True(IsDeath(game.Board, OwnTeamId, move, friday));

        // Act
        game.Turn(moves.IndexOf(move), friday.Id);

        // Assert - погибли оба
        Assert.False(IsAlive(game, friday));
        Assert.False(IsAlive(game, missioner));
    }

    [Fact]
    public void PirateFiredByCannonToEnemy_IsNotDeathMoveAndEnemyDies()
    {
        // Arrange - пират рядом с открытой пушкой, она выстреливает в воду к пловцу противника
        var game = Start(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.Cannon(DirectionType.Right),
        });
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(4, 2));
        var pirate = PirateOf(game, OwnTeamId, PirateType.Usual);
        var enemy = PirateOf(game, EnemyTeamId, PirateType.Usual);

        var moves = game.GetAvailableMoves();
        var move = MoveTo(moves, pirate.Position, 2, 2);

        // Assert - выстрел к обычному пирату - обычная атака, не гибель
        Assert.False(IsDeath(game.Board, OwnTeamId, move, pirate));

        // Act
        game.Turn(moves.IndexOf(move), pirate.Id);

        // Assert - пловец противника погиб, наш пират жив в клетке приводнения
        Assert.Equal([enemy], game.Board.DeadPirates);
        Assert.True(IsAlive(game, pirate));
        Assert.Equal(new TilePosition(4, 2), pirate.Position);
    }

    [Fact]
    public void MissionerForcedByCannonToEnemy_IsDeathMoveAndDies()
    {
        // Arrange - за закрытой стрелкой миссионера открытая пушка,
        // в воде в месте приводнения пушки плывёт соперник
        var game = Start(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.OneArrowUp(),
            [new Position(2, 3)] = TileParams.Cannon(DirectionType.Left),
        });
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);
        var missioner = PirateOf(game, OwnTeamId, PirateType.Missioner);
        game.Board.OpenTile(new Position(2, 3));
        game.AddEnemyTeamAndPirate(new TilePosition(1, 3));

        // Act - миссионер открывает стрелку, которая ведёт только на пушку
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);

        // Assert - ход на пушку единственный доступный и гибельный:
        // миссионер не умеет атаковать, другого хода у него нет
        var forcedMove = Assert.Single(game.GetAvailableMoves());
        Assert.Equal(new TilePosition(2, 3), forcedMove.To);
        Assert.True(IsDeath(game.Board, OwnTeamId, forcedMove, missioner));

        // Act - вынужденный выстрел
        game.Turn(0, missioner.Id);

        // Assert - миссионер погиб
        Assert.False(IsAlive(game, missioner));
    }

    [Fact]
    public void PirateOnSpinningNearTwoFridaysOnCannibal_ReturnsRumExitAndRumOnEachFriday()
    {
        // Arrange - пират с бутылкой на вершине горы, рядом людоед,
        // на нём Пятница своей команды и Пятница чужой
        var game = Start(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.SpinningMount(),
            [new Position(2, 3)] = TileParams.Cannibal(),
        });
        var pirate = PirateOf(game, OwnTeamId, PirateType.Usual);
        game.Board.Teams[OwnTeamId].RumBottles = 1;
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2));
        game.Board.OpenTile(new Position(2, 3));
        game.AddOwnTeamPirate(new TilePosition(2, 3), PirateType.Friday);
        game.AddEnemyTeamAndPirate(new TilePosition(2, 3), type: PirateType.Friday);
        var ownFriday = PirateOf(game, OwnTeamId, PirateType.Friday);
        var enemyFriday = PirateOf(game, EnemyTeamId, PirateType.Friday);

        var moves = game.GetAvailableMoves();

        // Assert - на клетку людоеда ведут три хода за бутылку:
        // выход шагом (гибнет пират) и ром на каждой Пятнице
        var cannibalMoves = moves.Where(m => m.To == new TilePosition(2, 3)).ToList();
        Assert.Equal(3, cannibalMoves.Count);
        var rumExit = Assert.Single(cannibalMoves, m => m.WithRumBottle);
        var rumMoves = cannibalMoves.Where(m => m.WithRumOnFriday).ToList();
        Assert.Equal(2, rumMoves.Count);
        Assert.Equivalent(new[] { ownFriday.Id, enemyFriday.Id }, rumMoves.Select(m => m.TargetPirateId));

        // выход шагом гибелен для пирата, ром на герое его не перемещает
        Assert.True(IsDeath(game.Board, OwnTeamId, rumExit, pirate));
        Assert.All(rumMoves, m => Assert.False(IsDeath(game.Board, OwnTeamId, m, pirate)));

        // Act - выходим за бутылку шагом на людоеда
        game.Turn(moves.IndexOf(rumExit), pirate.Id);

        // Assert - пират погиб, оба Пятницы живы
        Assert.False(IsAlive(game, pirate));
        Assert.True(IsAlive(game, ownFriday));
        Assert.True(IsAlive(game, enemyFriday));
    }

    [Fact]
    public void RumOnEnemyFridayOnCannibal_OnlyThatFridayDies()
    {
        // Arrange - пират с бутылкой на вершине горы, рядом людоед с двумя Пятницами
        var game = Start(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.SpinningMount(),
            [new Position(2, 3)] = TileParams.Cannibal(),
        });
        var pirate = PirateOf(game, OwnTeamId, PirateType.Usual);
        game.Board.Teams[OwnTeamId].RumBottles = 1;
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2));
        game.Board.OpenTile(new Position(2, 3));
        game.AddOwnTeamPirate(new TilePosition(2, 3), PirateType.Friday);
        game.AddEnemyTeamAndPirate(new TilePosition(2, 3), type: PirateType.Friday);
        var ownFriday = PirateOf(game, OwnTeamId, PirateType.Friday);
        var enemyFriday = PirateOf(game, EnemyTeamId, PirateType.Friday);

        var moves = game.GetAvailableMoves();
        var rumOnEnemyFriday = moves.Single(m => m.WithRumOnFriday && m.TargetPirateId == enemyFriday.Id);

        // Act - тратим ром на чужой Пятнице
        game.Turn(moves.IndexOf(rumOnEnemyFriday), pirate.Id);

        // Assert - погиб только выбранный Пятница, пират остался на горе
        Assert.False(IsAlive(game, enemyFriday));
        Assert.True(IsAlive(game, ownFriday));
        Assert.True(IsAlive(game, pirate));
        Assert.Equal(new TilePosition(2, 2, 4), pirate.Position);
    }
}
