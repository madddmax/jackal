# Jackal — notes for coding agents

Online version of the board game "Jackal" (Шакал): a .NET 11 rules engine with an ASP.NET Core / SignalR host, and a React + TypeScript client. Production: https://jackal.team (also a Telegram web app). Comments, UI strings and many commit messages are Russian; identifiers are English. The README is three lines and there is no other design doc, so the code is the reference.

**No CI**: `.github/workflows` is empty, so nothing checks a change unless you run the commands below.

## Layout

`Jackal.sln` holds four projects; `Front/` is a separate npm package.

| Path | Role |
| --- | --- |
| `Jackal.Core/` | Game engine: rules, board, tiles, map generators, bot players. Its sole dependency is Newtonsoft.Json. |
| `JackalWebHost2/` | ASP.NET Core 11 host: REST controllers, SignalR `GameHub`, services, EF Core/PostgreSQL, auth. |
| `Jackal.Tests2/` | xUnit tests for `Jackal.Core` only. Nothing tests the host. |
| `Jackal.BotArena/` | Console app that runs many bot-vs-bot games and prints win rates. |
| `Front/` | React 18 + Vite + Redux Toolkit/redux-saga + react-bootstrap client. |
| `configs/` | Production nginx: serves `Front/dist`, proxies `/api` and `/gamehub` to `localhost:5130`. |
| `scripts/gpt_test_bot_v1.py` | Standalone MCTS bot that plays through the public API. **It targets production by default** (`SERVER_URL = "https://jackal.team"`, login `gpt_test_1`); point it at a local server before running it. |

Host, tests and arena all reference `Jackal.Core`; `Jackal.Core` references none of them.

`Jackal/`, `JackalHost/`, `JackalNetwork*/`, `JackalBattlefield/`, `JackalWebHost/`, `Jackal.Tests/`, `Jackal.RolloPlayer*/`, `packages/`, `TestResults/` and `Jackal.v12.suo` are git-ignored leftovers of an older version and are not in the solution. Ignore them and don't add files there.

## Commands

Backend, from the repo root:

- `dotnet build Jackal.sln`
- `dotnet test Jackal.Tests2/Jackal.Tests2.csproj` — baseline: 428 passed, 0 skipped
- `dotnet test Jackal.Tests2/Jackal.Tests2.csproj --filter "FullyQualifiedName~CannonTests"` — one test class
- `dotnet run --project JackalWebHost2` — API on http://localhost:5130 with Swagger at `/swagger`; add `--launch-profile WebApiTest` to use local PostgreSQL instead of in-memory storage
- `dotnet run --project Jackal.BotArena` — bot benchmark. Optional arguments `[bot1] [bot2] [games] [threads]`, e.g. `dotnet run --project Jackal.BotArena -- medium easy 500 4`; without them `veryeasy` plays `easy`. Known bot names: `veryeasy`, `easy`, `medium`. Every map is played twice with the bots swapping places; the output includes each bot's average and maximum move time
- `docker build -f JackalWebHost2/Dockerfile .` — the build context must be the repo root

Frontend, from `Front/`:

- `npm start` — dev server on http://localhost:5173, calling the API on port 5130 cross-origin (there is no dev proxy)
- `npm run build` — `tsc && vite build` into `Front/dist`, which is what nginx serves; `npm run build-dev` outputs `Front/dev`. In both, the generated JS/CSS sits in a nested `dist/` or `dev/` folder (`assetsDir` in `vite.config.ts`).
- `npm run preview` — serves the existing `Front/dist` on http://localhost:4173 (needs a build first)
- `npx tsc --noEmit` — strict mode, and unused locals/parameters are errors
- `npm run lint` — **fails on master** (2026-11-29: 17 errors, 9 warnings, `--max-warnings 0`). A red lint is therefore not proof that your change broke something; don't bulk-fix unrelated files.
- `npm test` — **broken**: Jest needs `ts-node` to load `jest.config.ts`, and it is missing from `package.json` and the lockfile. The fix is `npm i -D ts-node`. Until that is done, pass the same config inline (2026-12-06: 5 suites, 139 tests):

```
npx jest --config '{"roots":["<rootDir>/src"],"testMatch":["<rootDir>/src/**/*.test.ts"],"preset":"ts-jest","modulePaths":["<rootDir>/src"],"moduleNameMapper":{"/app/(.*)":["<rootDir>/src/app/$1"],"/common/(.*)":["<rootDir>/src/common/$1"],"/game/(.*)":["<rootDir>/src/game/$1"]}}'
```

Local environment (this machine):

- `dotnet` may prints Russian ("Сборка успешно завершена", "Пройден!"), so check exit codes rather than English output strings.
- The build warns `NU1510` that the explicit `Microsoft.AspNetCore.SignalR.Common` reference in `JackalWebHost2.csproj` is redundant, plus many pre-existing `CS8618`/`CS8602`/`CS8604` nullability warnings and a few `ASP0019`. They are pre-existing; a package upgrade is a deliberate change, not a side effect.
- `global.json` rolls forward to the newest installed SDK (11.0.100); every project targets `net11.0`, and `LangVersion` is `latest`. Code that compiles here may fail in older-Docker images, so keep the Dockerfile base tags (`aspnet:11.0`, `sdk:11.0`) in sync with the target framework.
- The project pins Vite 5.4.21 and TypeScript 5.9.3 in `Front/node_modules`. A bare `vite build` or `tsc` uses the global ones and produces different bundles — use the `npm run …` scripts.

## Backend (`JackalWebHost2`)

Flow: `Controllers/V1/*` (REST under `/api/v1/…`, mostly POST with `[FromBody]` request/response pairs in `Controllers/Models/`) and `Controllers/Hubs/GameHub.cs` (SignalR at `/gamehub`) → `Services/*` → `Jackal.Core` and `Data/Repositories`.

- **JSON**: Newtonsoft for REST and SignalR alike — camelCase, enums as strings, nulls omitted, dates as `dd.MM.yyyy`.
- **Auth**: `[FastAuth]` is a JWT bearer policy. `POST /api/v1/auth/register` is anonymous and logs in or creates a user by login; there are no passwords. The signing key is hard-coded in `Infrastructure/Auth/AuthDefaults.cs` and tokens last 365 days, so changing the key signs out every client. `appsettings.Production.json` is git-ignored, so production settings are not in the repo.
- **Errors**: throw a `BusinessException` subclass (`Exceptions/`, codes in `ErrorCodes.cs`) to get HTTP 400 with `{errorCode, errorMessage}`. Request validation is FluentValidation (`Controllers/Validators/`) and also returns HTTP 400. The client's `errorsWrapper` turns both into toasts.
- **Storage switch**: when `ConnectionStrings:DefaultConnection` is empty the host registers in-memory stubs and needs no database. That is the Development setup; a non-empty value switches to the PostgreSQL repositories.
- **Live games live in process memory** (`StateRepositoryInMemory<Game>`, singleton, one-hour sliding expiry). PostgreSQL stores users, game metadata and scores but not boards, so games do not survive a restart and the host is single-instance.
- **Two multiplayer paths coexist**: lobbies over REST (`LobbyController`, in-memory `ILobbyRepository`) and "public games" over the hub (`netStart`/`netUpdate`/`netSecret`/`netJoin`/`netLeave`, `NetGameSettings` state).
- **Secret maps**: `netSecret` makes a public game use a server-generated map number (`NetGameSettings.SecretMapNumber`, in memory only). Clients get the code `secret-<netGameId>-<version>` in `settings.secretMapId` instead of `mapId`; the code is accepted only in its own public game and in `check-landing`. `LoadGameData` and `GetMoveChanges` carry the real number only once the game is over (`ISecretMapsService`).
- **Automatic turns**: when the player to move has no moves to offer — a bot, or a human with zero available moves — the response carries `moves: []` and `GameHub.PlayAutoTurns` makes the next turn itself with only `gameId`, repeating until a human has moves or the game is over. `MakeGameTurn` checks who is calling only when the current player has moves, so a turn without moves is skipped whoever asks for it. A failure inside these turns is logged and does not fail the client's `move`/`load`/`start` invocation, whose own result was already applied and sent.
- Allowed CORS origins are hard-coded in `Program.cs`; add new frontend origins there.
- EF migrations are in `Migrations/`. The design-time factory `Data/JackalDbContextFactory.cs` hard-codes the local PostgreSQL connection.

## Engine (`Jackal.Core`)

- Create `new Game(new GameRequest(mapSize, mapGenerator, players, gameMode, piratesPerPlayer))` and call `Turn()`. Each turn asks `IPlayer.OnMove(gameState)` for `(moveNum, pirateId)`, where `moveNum` indexes `gameState.AvailableMoves`. A human implements `IHumanPlayer.SetMove`, which the host calls before `Turn()`.
- Maps are deterministic per `mapId` (`RandomMapGenerator(mapId, mapSize, tilesPackName)`); `OneTileMapGenerator` and `ThreeTileMapGenerator` give fixed layouts for tests, and `TestMapGenerator` (in `Jackal.Tests2`) wraps a random map with tiles pinned via `SetTile`. `PullOut` deals the land tiles uniformly out of the whole pack (its first tile always goes on the map) and leaves the exact remainder as the deck, shuffled after every layout draw so that buying a tile yields a random remaining tile, so the deck is empty — and tiles cannot be bought — when the pack is no larger than the land, as with the 117-tile packs on 13×13; any change to what `PullOut` draws re-deals every existing `mapId`. Tile packs are `extended` (the default), `basic`, `basic+expansion`, `treasury-island`, `fast`, `imbalance`, `all-gold` and `testing` (`all-gold` is never returned by `TilesPackFactory.GetAll`, although the server accepts its name, and `testing` only with `testingTilesPack: true`).
- **Tile rotation is decided in the map generator**: `RandomMapGenerator.CreateTile` gives every tile type except `Spinning`, `Coin`, `BigCoin` and `Ice` a random `Direction` (`0`–`3`, the number of quarter-turns), which `DrawService` sends to the client as `rotate`. Only the cannon rules and the arrow generation read `Direction`, so for every other tile it is display-only. The rotation draws come from the same `_rand` as the rest of the map: adding a tile type to the rotation shifts the sequence and turns every arrow and cannon on existing `mapId`s (the tile layout stays, because `PullOut` and `Shuffle` draw first). Fixed-layout generators never rotate.
- **A step onto an open `Cannon` ends in the water cell on the far side** (`Board.GetCannonFly`), so the hero restrictions (`CanFridayEnter`, `CanMissionerEnterByCannon`), the attack ban (`IsAttackBlocked`) and the death hint (`IsDeathMove`) are all checked on that landing cell (`Board.GetLandingPosition`), never on the cannon tile itself — nobody ever stands on a cannon. The move's `To` stays the cannon tile; `MovingAction` relocates the pirate when the move executes.
- **Moves a hero never chooses are kept on the `AvailableMovesTask`**, not in the result of `GetAllAvailableMoves`. Water dives (`ForcedWaterDives`) and the normal Missioner's landings on rum or on a cannon aimed at an enemy (`ForcedMissionerMoves`) are added to the move list only when nothing else is available, so the client shows them as the single move to click. Пятница's landing on rum from a just-opened arrow or ice (`ForcedFridayRumMoves`) is never listed: when the pass-through leaves him no move, `MovingAction` plays that move out at once and he dies without a click. Both heroes end in the same rum block of `MovingAction`: whoever found the bottles drinks a single bottle (Пятница dies, the normal Missioner falls), the rest go to his team and its ally and the tile is marked used, so nobody can pick up the rest later. A rum tile is `RumBarrel` or `RumBottle` with `Used == false` (`Board.IsRumTile`), so a bottle tile opened from the lighthouse counts until somebody takes it.
- **A flight from an unused `Airplane` onto an already open `Ice` tile does not slide.** Per the rules a pirate brought to ice by plane may fly again, and every other island cell is already a direct target, so `Board.GetAllAvailableMoves` adds only the return onto the plane's own cell (`From == To`, `MoveType.Usual`, not `WithAirplaneStay`): it spends the plane and leaves the pirate in place. The client confirms it with the hourglass icon like any other same-cell move. An `Ice` tile that the flight itself opens is a sub-turn with `SubTurn.AirplaneFlying`: the pirate stands on the ice and gets flights to every other island cell, the spent plane's cell included.
- **Coordinates are Cartesian, not screen coordinates.** `Position(X, Y)` (`Domain/Position.cs`; `Map[x, y]`) has its origin `(0, 0)` in the **bottom-left** corner of the map as the browser draws it: `X` grows to the right, `Y` grows upwards, so `DirectionType.Up` is `+Y` (`ArrowsCodesHelper.GetExitDeltas`, `Board.GetCannonFly`). The board is not rotated per player: the 1st team's ship `((mapSize - 1) / 2, 0)` is at the bottom; with two players the 2nd team's is at the top, with four the 2nd, 3rd and 4th are on the left, top and right (`Domain/TeamsFactory.cs`).
- Tile rules are spread over `Board.cs` (which moves are available), `Actions/*.cs` (what a move does) and `Domain/`. A new tile type usually touches the `TileType` enum, `TileParams`, the packs that should contain it, those rule files, the `TileType` → name `switch` in `DrawService.DrawTileBackground` (`JackalWebHost2/Services/DrawService.cs`), a `TileTests/<Type>Tests.cs` file and one image per image pack in `Front/public/fields*/`. The name from that `switch` is the image file name.
- Only the spinning tile has several `Tile.Levels`. `Tile.Coins`, `Tile.BigCoins` and `Tile.Pirates` read level 0 only, so a check for "anything on this tile" has to go through `Levels`: coins with `Tile.HasCoinsOnAnyLevel`, pirates with `x.Levels.SelectMany(l => l.Pirates)`, as the buy-tile and quake filters do. A coin ends up on an upper level whenever a pirate carries it onto a spinner and leaves without it.
- On every turn `GameService` serializes the whole `Board` to typed JSON (`JsonHelper.SerializeWithType`, `$type` names) and deserializes it to diff against. New domain state has to survive that round-trip; `JsonHelperTests` covers the existing types.
- Bots live here: `VeryEasyPlayer` is `robot`, `EasyPlayer` is `robot2`, `MediumPlayer` is not wired into the host yet. Use `Jackal.BotArena` to rate a new bot against them.
- `MediumPlayer` scores every offered move by how it changes a per-pirate "potential" (best coin or unexplored cell, discounted by real path length) plus one-off gains and risks, and picks the best. Its helpers are in `Players/Medium/`: `TurnAnalysis` (one per move: threat cells, route graphs, coin and exploration fields), `RouteGraph` (reverse-edge Dijkstra over open tiles, built once for walking and once for carrying a coin), `MoveScorer` and the `ScoreWeights` constants. It never reads hidden tiles, only `TileType.Unknown`, and nothing in it mutates the game. When the tile rules change, the graph in `RouteGraph.AddStepEdges`/`AddLandingEdges` has to be kept in step with `Board.GetAllAvailableMoves`; `MediumPlayerTests` in `Jackal.Tests2` covers the behaviours that were fixed by hand (big coins, holes, cannon landing, respawn, rum).
- Rule tests are built on the `TestGame` wrapper: one human team takes every turn, enemies are static pieces added with `AddEnemyTeamAndPirate`, and moves are made with `SetMoveAndTurn`.

## Frontend (`Front/`)

Features live in `src/<feature>/` (`app`, `auth`, `common`, `docs`, `game`, `lobby`, `rating`), usually split into `content/` (components), `redux/` (slice), `sagas/`, `types/` and `logic/`.

- **Data flow**: a SignalR callback → `useClientMethods` dispatches a string action from `sagaActions` (`common/sagas.ts`) → the feature saga, wrapped in `errorsWrapper` → slice reducers → components. Thunks are disabled in the store, and `game/redux/gameThunks.ts` is unused — don't copy it.
- **Board orientation**: row `y = 0` is drawn at the bottom, so the engine origin `(0, 0)` is the bottom-left cell and the top-left cell is `(0, mapSize - 1)`. `initMap` in `game/redux/gameSlice.ts` fills `state.fields[y][x]` row by row from the flat `changes` list that `DrawService.Map` emits with `y` as the outer loop — note `[y][x]`, the reverse of the engine's `Map[x, y]`. `Map` (`game/content/components/map/index.tsx`) renders the rows in reverse (`row={mapSize - 1 - rIndex}`; a cell gets `id="cell_<x>_<y>"`), and `girlsMap` (`game/logic/components/girlsMap.ts`) puts a pirate in the cell at `top = (mapSize - 1 - y) * (cellSize + 1)`, `left = x * (cellSize + 1)`.
- **Tile pictures**: a cell's picture is `Constants.imagesPacks[pack] + <tileType>.png`, served from `Front/public/fields*/`. A tile type can have picture variants: `Constants.imagesPackTiles[pack]` maps the type to `{ variantsCount }` (now `empty` and `ship`, 4 each), the files are `<type>_1.png`, `<type>_2.png`… `<type>_<N>.png` where `N` is `variantsCount` (there is no file without a number), and `getTileImage` (`app/global.ts`) picks one from the cell's `x`, `y` and the game id, so the picture is the same for every player and survives a reload. The docs map renderer lists every variant via `docsLogic.GetTileVariants`. To add variants, add the files to every pack and raise `variantsCount`.
- **Tile rotation**: the server sends `rotate` (`0`–`3`, quarter-turns clockwise) for every tile, but whether a picture may be turned is the client's call: `getCellRotate` (`game/logic/gameLogic.ts`) is used by the cell background and by the move hints that show a cell "as on the map". The hole always renders with `3` so its entrance stays in the top-right corner, the only slot pirates never occupy, and the rum barrel is not turned in the `space` pack, where it is drawn as an upright hourglass. Caramba is turned by `rotate % 2`, so its lettering is never upside down. Add picture exceptions there, not to the engine.
- **Hero pictures**: Ben Gunn, Пятница and the Missioner are drawn from `Constants.gannPhotos`, `fridayPhotos` and `missionerPhotos` by `InitPirate` (`game/logic/components/initPirate.ts`). Every entry is one island resident with its own name, description and picture: `commonganns/gann_<N>.png`, `commonfridays/friday_<N>.jpg` or `common_missioners/missioner_<N>.jpg`, where `N` is the entry number, and the Missioner also has a `missioner_<N>_fallen.jpg` for the drunk state. The entry is picked at random once per game and remembered by `pirateIdentities`, independently of the team's image set (team pirates and Ben Gunn are picked anew when it changes). The "Жители острова" tab shows one card per entry. To add or remove a picture, add or remove the files and the entry together.
- **REST**: use `axiosInstance` from `common/sagas.ts`. Its `baseURL` ends in `/api/`, so URLs look like `'v1/auth/check'`.
- **Token**: the JWT is kept in `localStorage.auth` and sent as `Authorization: Bearer …`, or as `?access_token=` for the hub.
- **Imports**: cross-feature imports use `/`-rooted aliases such as `/app/global` or `/common/sagas`; imports inside a feature are relative. TypeScript maps any `/x` to `src/x`, but Vite resolves only the aliases listed in `vite.config.ts`, so a new top-level folder needs an alias there — otherwise `tsc` passes and the Vite build fails.
- **Environment**: `process.env` is replaced at build time with only `NODE_ENV`, `BASE_API` and `HUB_API` (`define` in `vite.config.ts`); any other variable is `undefined`. Nothing sets the two URLs in dev, so the default is `http://localhost:5130`; production uses same-origin URLs.
- **Tests**: Jest picks up `*.test.ts` only (not `.tsx`) and maps only the `/app`, `/common` and `/game` aliases, so tests must import through those or relatively.
- **Wire types** are hand-written mirrors of the C# DTOs (`game/types/gameSaga.d.ts`, `game/types/hubContracts.d.ts`, `lobby/types/lobbySaga.d.ts`, `auth/types/authSaga.d.ts`). Change the C# model and its interface together.
- **Logging**: `debugLog` from `app/global`, which is silent in production. It is the only `console` call in `src`.

**SignalR contract.** Client → server names are matched case-insensitively (the client invokes `'start'`, `'load'`, `'move'`, …). Server → client callback names are exact strings that exist twice: as constants in `GameHub.cs` and in `game/hub/gameHub.ts` (`getEventHandlers`; `'Notify'` is in `app/content/layout/index.tsx`). A name changed on one side only makes the client silently ignore the event.

## Conventions

- C#: nullable enabled; file-scoped namespaces; `_camelCase` private fields; XML `<summary>` comments in Russian on public members of the engine, hub and controllers. Newer code uses collection expressions (`[]`) and primary constructors.
- `.cs` files are CRLF in the working tree, and many start with a UTF-8 BOM while others don't. Keep whatever the file already has when rewriting it.
- The hero Пятница (`PirateType.Friday`) is the man from *Robinson Crusoe*: `fridayPhotos` has two pictures of him, "Крысобелка" the squirrel (`friday_1.jpg`) and the man himself, "Пятница" (`friday_2.jpg`). In Russian comments, UI strings and test names refer to him in the masculine gender (он, жив, погиб, свой Пятница), even though the name looks feminine. Missioner and Бен Ганн are masculine too. Some comments still say "Пятницы" in the plural; that form stays.
- TypeScript: Prettier with 4 spaces, single quotes, trailing commas, semicolons and 120 columns; ESLint `sort-imports` wants import members alphabetical. Styling is Less modules plus react-bootstrap. User-facing text is Russian.
- Git: work reaches `master` through PRs from short-lived `feature_*` branches. Commit messages are a short single line, in Russian or English.
