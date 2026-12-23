using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jackal.Core;
using Jackal.Core.MapGenerator;
using Jackal.Core.MapGenerator.TilesPack;
using Jackal.Core.Players;

namespace Jackal.BotArena;

/// <summary>
/// Консольное приложение для оценки силы игроков ботов.
/// Аргументы командной строки:
///   [бот1] [бот2] [число игр] [число потоков]                 - игра один на один (по умолчанию);
///   [бот1] [бот2] [бот3] [бот4] [число игр] [число потоков] [режим] - игра на четыре игрока.
/// Боты: easy, medium, hard, oldhard. Без аргументов играют easy и medium.
/// Число ботов: 2 или 4. Режим: ffa - каждый сам за себя (по умолчанию), 2x2 - пары 1+3 и 2+4
/// (для пары против пары указывайте боты чересчур: 1-й и 3-й - одна пара, 2-й и 4-й - другая).
/// Примеры:
///   dotnet run --project Jackal.BotArena -- medium easy 500 4
///   dotnet run --project Jackal.BotArena -- hard hard medium medium 200 8 2x2
///   dotnet run --project Jackal.BotArena -- hard medium medium medium 100 8 ffa
/// Каждая карта играется дважды - боты меняются местами (для игры на четверых карта одна).
/// </summary>
internal static class Program
{
    /// <summary>
    /// Количество запускаемых игр по умолчанию
    /// </summary>
    private const int DefaultGamesCount = 500;

    /// <summary>
    /// Размер карты
    /// </summary>
    private const int MapSize = 11;

    /// <summary>
    /// Число потоков по умолчанию: при большем числе время хода искажается спором за процессор
    /// </summary>
    private const int DefaultThreads = 2;

    /// <summary>
    /// Игроки боты, доступные для арены: имя в командной строке - маленькими буквами.
    /// У ботов с замером времени свои имена: имя игрока команда берёт у типа,
    /// и по несовпадению имён бот узнаёт, что ходит за соперника (хи-хи трава)
    /// </summary>
    private static readonly Dictionary<string, Func<IPlayer>> Bots = new(StringComparer.OrdinalIgnoreCase)
    {
        ["easy"] = () => new TimedEasyPlayer(new EasyPlayer()),
        ["medium"] = () => new TimedMediumPlayer(new MediumPlayer()),
        ["hard"] = () => new TimedHardPlayer(new HardPlayer()),
        // сильный бот со старой моделью разлома - для прямого сравнения моделей
        ["oldhard"] = () => new TimedOldHardPlayer(HardPlayer.CreateLegacyQuakeModel()),
    };

    /// <summary>
    /// Статистика по каждому игроку боту
    /// </summary>
    private static readonly ConcurrentDictionary<string, GamePlayerStat> BotStat = new();

    /// <summary>
    /// Время выбора хода по каждому игроку боту
    /// </summary>
    private static readonly ConcurrentDictionary<string, MoveTiming> BotTiming = new();

    /// <summary>
    /// Общее количество игр
    /// </summary>
    private static int _games;

    /// <summary>
    /// Общее количество ходов
    /// </summary>
    private static long _totalTurns;

    /// <summary>
    /// Диагностика разницы монет: близкие игры (разница до 2) и разгромы, по каждому боту.
    /// Item1 - близкие победы, Item2 - близкие поражения, Item3 - разгромы в победы,
    /// Item4 - разгромы в поражения, Item5 - сумма разниц в монетах
    /// </summary>
    private static readonly Dictionary<string, (int CloseWins, int CloseLosses, int BigWins, int BigLosses, int Margin)> MarginStat = new();

    /// <summary>
    /// Телеметрия особых решений сильного бота: разломы и покупки за все матчи
    /// </summary>
    private static readonly ConcurrentDictionary<string, List<HardDecision>> HardTelemetry = new();

    private static readonly object MarginLock = new();

    private static void Main(string[] args)
    {
        // имена ботов - первые аргументы, распознаваемые как имена ботов (2 или 4 имени)
        var botNames = new List<string>();
        int argIndex = 0;
        while (argIndex < args.Length && Bots.ContainsKey(args[argIndex]))
        {
            botNames.Add(args[argIndex]);
            argIndex++;
        }

        if (botNames.Count is not (2 or 4))
        {
            Console.WriteLine("Usage: Jackal.BotArena [бот1] [бот2] [игр] [потоков] [режим]");
            Console.WriteLine("       или четыре имени бота - игра на четверых (режим: ffa или 2x2)");
            Console.WriteLine($"       боты: {string.Join(", ", Bots.Keys)}");
            Console.WriteLine("Пример: Jackal.BotArena hard hard medium medium 200 8 2x2");
            return;
        }

        int gamesCount = args.Length > argIndex && int.TryParse(args[argIndex], out int games) && games > 0
            ? games
            : DefaultGamesCount;
        argIndex++;

        int threads = args.Length > argIndex && int.TryParse(args[argIndex], out int count) && count > 0
            ? count
            : DefaultThreads;
        argIndex++;

        // режим игры: ffa - каждый сам за себя (по умолчанию), 2x2 - пары 1+3 и 2+4
        var gameMode = GameModeType.FreeForAll;
        if (args.Length > argIndex)
        {
            gameMode = args[argIndex].Equals("2x2", StringComparison.OrdinalIgnoreCase)
                ? GameModeType.TwoPlayersInTeam
                : gameMode;
        }

        Console.WriteLine(
            $"Players: {string.Join(", ", botNames)} | Mode = {gameMode} | " +
            $"Games = {gamesCount} | Threads = {threads}");

        var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = threads };
        var timeElapsed = StopwatchMeter.GetElapsed(() =>
        {
            if (botNames.Count == 2)
            {
                // каждая карта играется дважды: боты меняются местами
                Parallel.For(0, gamesCount / 2, parallelOptions, mapIndex =>
                {
                    PlayGame(mapIndex + 1, gameMode, botNames[0], botNames[1]);
                    PlayGame(mapIndex + 1, gameMode, botNames[1], botNames[0]);
                    Interlocked.Add(ref _games, 2);
                });
            }
            else
            {
                Parallel.For(0, gamesCount, parallelOptions, mapIndex =>
                {
                    PlayGame(mapIndex + 1, gameMode, botNames.ToArray());
                    Interlocked.Increment(ref _games);
                });
            }
        });

        ShowStat(_games, timeElapsed);
    }

    private static void PlayGame(int mapId, GameModeType gameMode, params string[] botNames)
    {
        // на каждую игру свои боты: один и тот же бот не приспособлен ходить в нескольких играх сразу
        IPlayer[] players = botNames.Select(name => Bots[name]()).ToArray();
        var randomMap = new RandomMapGenerator(mapId, MapSize, TilesPackFactory.Extended);
        var gameRequest = new GameRequest(MapSize, randomMap, players, gameMode);
        var game = new Game(gameRequest);

        while (game.IsGameOver == false)
        {
            game.Turn();
            Interlocked.Increment(ref _totalTurns);
        }

        CalcStat(game, players);
        CollectHardTelemetry(players);
    }

    /// <summary>
    /// Собрать особые решения сильного бота за партию: разломы и покупки
    /// </summary>
    private static void CollectHardTelemetry(IPlayer[] players)
    {
        foreach (var player in players)
        {
            if (player is TimedPlayer { Inner: HardPlayer hardPlayer })
            {
                string botName = player.GetType().Name;
                var decisions = HardTelemetry.GetOrAdd(botName, _ => []);
                lock (decisions)
                {
                    decisions.AddRange(hardPlayer.Decisions);
                }
            }
        }
    }

    private static void CalcStat(Game game, IPlayer[] players)
    {
        var maxCoins = game.Board.Teams.Max(x => x.Coins);
        foreach (var team in game.Board.Teams)
        {
            string botName = players[team.Id].GetType().Name;
            if (!BotStat.TryGetValue(botName, out var stat))
            {
                stat = new GamePlayerStat { PlayerName = botName };
                BotStat.TryAdd(botName, stat);
            }
            stat.TotalWin += team.Coins == maxCoins ? 1 : 0;
            stat.TotalLose += team.Coins != maxCoins ? 1 : 0;
            stat.TotalCoins += team.Coins;

            // диагностика разницы монет
            int otherCoins = game.Board.Teams.Where(x => x.Id != team.Id).Max(x => x.Coins);
            int margin = team.Coins - otherCoins;
            lock (MarginLock)
            {
                (int closeWins, int closeLosses, int bigWins, int bigLosses, int totalMargin) =
                    MarginStat.GetValueOrDefault(botName);
                if (margin > 0)
                {
                    closeWins += margin <= 2 ? 1 : 0;
                    bigWins += margin > 2 ? 1 : 0;
                }
                else
                {
                    closeLosses += margin >= -2 ? 1 : 0;
                    bigLosses += margin < -2 ? 1 : 0;
                }
                MarginStat[botName] = (closeWins, closeLosses, bigWins, bigLosses, totalMargin + margin);
            }
        }
    }

    private static void ShowStat(int gamesCount, TimeSpan timeElapsed)
    {
        Console.WriteLine($"Arena games count = {gamesCount} | Total turns {_totalTurns} | Time elapsed {timeElapsed}");
        var orderedBotStat = BotStat.OrderByDescending(p => p.Value.WinPercent);
        foreach (var (botName, gamePlayerStat) in orderedBotStat)
        {
            var timing = BotTiming.TryGetValue(botName, out var moveTiming) ? moveTiming : new MoveTiming();
            Console.WriteLine(
                $"Player name = {gamePlayerStat.PlayerName} | " +
                $"Win percent = {gamePlayerStat.WinPercent:F}% | " +
                $"Total win = {gamePlayerStat.TotalWin} | " +
                $"Total lose = {gamePlayerStat.TotalLose} | " +
                $"Average coins = {gamePlayerStat.AverageCoins:F} | " +
                $"Total coins = {gamePlayerStat.TotalCoins} | " +
                $"Average move time = {timing.AverageMs:F} ms | " +
                $"Max move time = {timing.MaxMs:F} ms"
            );

            // диагностика разницы монет
            lock (MarginLock)
            {
                (int closeWins, int closeLosses, int bigWins, int bigLosses, int totalMargin) =
                    MarginStat.GetValueOrDefault(botName);
                int games = closeWins + closeLosses + bigWins + bigLosses;
                Console.WriteLine(
                    $"    margins: close wins {closeWins} | close losses {closeLosses} | " +
                    $"big wins {bigWins} | big losses {bigLosses} | " +
                    $"average margin = {(games == 0 ? 0 : (double)totalMargin / games):F2}");
            }

            // телеметрия особых решений сильного бота: разломы и покупки
            if (HardTelemetry.TryGetValue(botName, out var decisions))
            {
                int hardGames = gamePlayerStat.TotalWin + gamePlayerStat.TotalLose;
                var swaps = decisions.Where(d => d.Kind == HardDecisionKind.QuakeSwap).ToList();
                var buys = decisions.Where(d => d.Kind == HardDecisionKind.Buy).ToList();
                double avgSwapGain = swaps.Count > 0 ? swaps.Average(d => d.Score) : 0;
                int doctrineSwaps = swaps.Count(d => d.Score > 0);
                double doctrineShare = swaps.Count > 0 ? (double)doctrineSwaps / swaps.Count : 0;
                double avgBuyScore = buys.Count > 0 ? buys.Average(d => d.Score) : 0;
                Console.WriteLine(
                    $"    telemetry: quakes/game = {(hardGames > 0 ? (double)swaps.Count / hardGames : 0):F2} | " +
                    $"avg swap gain = {avgSwapGain:F2} | doctrine swaps = {doctrineShare:P0} | " +
                    $"buys/game = {(hardGames > 0 ? (double)buys.Count / hardGames : 0):F2} | " +
                    $"avg buy score = {avgBuyScore:F2}");
            }
        }
    }

    private sealed class TimedOldHardPlayer(IPlayer player) : TimedPlayer(player);

    /// <summary>
    /// Игрок бот с замером времени выбора хода
    /// </summary>
    private class TimedPlayer(IPlayer player) : IPlayer
    {
        /// <summary>
        /// Обёрнутый игрок - для телеметрии особых решений
        /// </summary>
        public IPlayer Inner => player;

        public void OnNewGame()
        {
            player.OnNewGame();
        }

        public (int moveNum, Guid? pirateId) OnMove(GameState gameState)
        {
            long started = Stopwatch.GetTimestamp();
            var move = player.OnMove(gameState);
            var timing = BotTiming.GetOrAdd(GetType().Name, _ => new MoveTiming());
            timing.Add(Stopwatch.GetTimestamp() - started);
            return move;
        }
    }

    private sealed class TimedEasyPlayer(IPlayer player) : TimedPlayer(player);

    private sealed class TimedMediumPlayer(IPlayer player) : TimedPlayer(player);
    
    private sealed class TimedHardPlayer(IPlayer player) : TimedPlayer(player);

    /// <summary>
    /// Суммарное и максимальное время выбора хода
    /// </summary>
    private sealed class MoveTiming
    {
        private long _totalTicks;
        private long _maxTicks;
        private int _moves;

        public double AverageMs => _moves == 0 ? 0 : (double)_totalTicks / _moves / Stopwatch.Frequency * 1000;

        public double MaxMs => (double)_maxTicks / Stopwatch.Frequency * 1000;

        public void Add(long ticks)
        {
            Interlocked.Add(ref _totalTicks, ticks);
            Interlocked.Increment(ref _moves);

            // максимум обновляем без блокировки: сравнения и обмена достаточно
            long maxTicks;
            do
            {
                maxTicks = Interlocked.Read(ref _maxTicks);
            } while (ticks > maxTicks && Interlocked.CompareExchange(ref _maxTicks, ticks, maxTicks) != maxTicks);
        }
    }
}
