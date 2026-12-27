import { PayloadAction, createSelector, createSlice, current } from '@reduxjs/toolkit';
import { memoize } from 'proxy-memoize';
import { shallowEqual } from 'react-redux';

import { InitPirate } from '../logic/components/initPirate';
import { pirateIdentities } from '../logic/components/pirateIdentities';
import { constructGameLevel, girlsMap } from '../logic/gameLogic';
import {
    BrowserStorage,
    ChangeTeamImageGroupActionProps,
    ChooseHumanPirateActionProps,
    FieldState,
    GamePlace,
    GameState,
    GameStateSettings,
    HighlightHumanMovesActionProps,
    TakeOrPutCoinActionProps,
    TeamState,
} from '../types';
import { GameLevel, GameLevelFeature } from '../types/gameContent';
import {
    CellDiffResponse,
    GameMapResponse,
    GamePirateChangesResponse,
    GameStartResponse,
    GameStatisticsResponse,
    GameTeamResponse,
    GameTurnQueueItem,
} from '../types/gameSaga';
import { ScreenSizes, TeamScores } from './gameSlice.types';
import { Constants, ImageGroupsIds, ImagesPacksIds } from '/app/constants';
import { debugLog, getTileImage } from '/app/global';
import { PlayerTypes } from '/common/constants';

const getTeamColors = (userSettings: BrowserStorage) =>
    userSettings.classicTeamColors ? Constants.classicTeamColors : Constants.teamColors;

export const gameSlice = createSlice({
    name: 'game',
    initialState: {
        fields: [[]],
        lastMoves: [],
        gameSettings: {
            cellSize: 50,
            pirateSize: 15,
            tilesPackNames: [],
        },
        userSettings: {
            groups: [ImageGroupsIds.girls, ImageGroupsIds.redalert, ImageGroupsIds.orcs, ImageGroupsIds.skulls],
            mapSize: 11,
            hasChessBar: true,
            players: [PlayerTypes.Human, PlayerTypes.Robot2, PlayerTypes.Robot, PlayerTypes.Robot2],
            playersMode: 4,
            gameSpeed: 1,
            imagesPackName: ImagesPacksIds.classic,
            classicTeamColors: false,
            showInitialCoinCells: false,
        },
        teams: [],
        currentHumanTeamId: 0,
        highlight_x: 0,
        highlight_y: 0,
        hasPirateAutoChange: true,
        includeMovesWithRum: false,
        buyTileForCoin: false,
    } satisfies GameState as GameState,
    reducers: {
        initMySettings: (state, action: PayloadAction<BrowserStorage>) => {
            Object.assign(state.userSettings, action.payload);
        },
        saveMySettings: (state, action: PayloadAction<BrowserStorage>) => {
            localStorage.state = JSON.stringify(action.payload, null, 2);
            Object.assign(state.userSettings, action.payload);
        },
        initGame: (state, action: PayloadAction<GameStartResponse>) => {
            state.gameSettings.gameId = action.payload.gameId;
            state.gameSettings.gameMode = action.payload.gameMode;
            state.gameSettings.tilesPackName = action.payload.tilesPackName;
            // номер секретной карты скрыт: в ответе вместо него код карты
            state.gameSettings.mapId = action.payload.mapId ?? action.payload.secretMapId;
            state.pirates = action.payload.pirates;
            state.lastMoves = [];
            state.includeMovesWithRum = false;
            // режим покупки клетки относится к прошлой позиции: после загрузки показываем обычные ходы
            state.buyTileForCoin = false;
            state.highlight_x = 0;
            state.highlight_y = 0;

            gameSlice.caseReducers.initMap(state, initMap(action.payload.map));
            gameSlice.caseReducers.initTeams(state, initTeams(action.payload.teams));
            // выбранные картинки пиратов помнятся по партии: при перезагрузке партии они останутся прежними
            pirateIdentities.init(action.payload.gameId);
            gameSlice.caseReducers.initPhotos(state);
            gameSlice.caseReducers.initSizes(
                state,
                initSizes({ width: window.innerWidth, height: window.innerHeight }),
            );
            gameSlice.caseReducers.initPiratePositions(state);
        },
        initMap: (state, action: PayloadAction<GameMapResponse>) => {
            const map = [];
            let j = 0;
            for (let i = 0; i < action.payload.height; i++) {
                const row: FieldState[] = [];
                for (let col = 0; col < action.payload.width; col++) {
                    const change = action.payload.changes[j];
                    row.push({
                        tileType: change.tileType,
                        image: getTileImage(
                            state.userSettings.imagesPackName,
                            change.tileType,
                            col,
                            i,
                            state.gameSettings.gameId,
                        ),
                        rotate: change.rotate,
                        initialCoins: change.initialCoins,
                        initialBigCoins: change.initialBigCoins,
                        levels: change.levels.map(constructGameLevel),
                        availableMoves: [],
                    });
                    j++;
                }
                map.push(row);
            }
            state.gameSettings.mapSize = action.payload.width;
            state.fields = map;
        },
        refreshMap: (state) => {
            state.fields.forEach((row, y) => {
                row.forEach((it, x) => {
                    it.image = getTileImage(
                        state.userSettings.imagesPackName,
                        it.tileType,
                        x,
                        y,
                        state.gameSettings.gameId,
                    );
                });
            });
        },
        initTeams: (state, action: PayloadAction<GameTeamResponse[]>) => {
            state.teams = action.payload.map((it, idx, arr) => {
                const grId = arr.length == 2 && idx == 1 ? 2 : idx;
                return {
                    id: it.id,
                    isCurrentUser: it.isCurrentUser,
                    activePirate: '',
                    backColor: getTeamColors(state.userSettings)[idx] ?? '',
                    name: it.name,
                    isHuman: it.isHuman,
                    imageGroupId: state.userSettings.groups[grId] || ImageGroupsIds.girls,
                } as TeamState;
            });
            // по умолчанию это команда пользователя - для её пиратов в сайдбаре;
            // в свой ход текущей становится команда, за которую ходит пользователь
            state.currentHumanTeamId = action.payload.find((it) => it.isCurrentUser)?.id ?? 0;
        },
        initPhotos: (state) => {
            // выбранные раньше в этой партии картинки возвращаем до выбора новых:
            // иначе новый пират мог бы занять картинку пирата, до которого очередь ещё не дошла
            state.pirates?.forEach((it) => {
                const team = state.teams.find((tm) => tm.id == it.teamId);
                const known = team && pirateIdentities.get(it.id, team.imageGroupId);
                if (known) it.photoId = known.type;
            });

            state.teams.forEach((team) => {
                gameSlice.caseReducers.initTeamPhotos(state, initTeamPhotos(team.id));
            });
        },
        changeTeamImageGroup: (state, action: PayloadAction<ChangeTeamImageGroupActionProps>) => {
            const team = state.teams.find((it) => it.id == action.payload.teamId);
            if (team) {
                state.pirates?.filter((it) => it.teamId === team.id).forEach((it) => (it.photoId = 0));
                team.imageGroupId = action.payload.imageGroupId;
                gameSlice.caseReducers.initTeamPhotos(state, initTeamPhotos(team.id));
            }
        },
        initTeamPhotos: (state, action: PayloadAction<number>) => {
            const team = state.teams.find((it) => it.id == action.payload);
            if (team) {
                state.pirates
                    ?.filter((it) => it.teamId == team.id)
                    .forEach((it) => {
                        const newGirl = InitPirate({
                            girlType: it.type,
                            pirateId: it.id,
                            allGirls: state.pirates,
                            teamId: it.teamId,
                            imageGroupId: team.imageGroupId,
                            teamGroup: Constants.imageGroups[team.imageGroupId],
                            isFallen: it.isFallen,
                        });

                        it.photo = newGirl.photo;
                        it.photoId = newGirl.photoId;
                        it.name = newGirl.name;
                        it.sized = newGirl.sized;
                        it.description = newGirl.description;
                        it.backgroundColor = team.backColor;
                    });
            }
        },
        refreshTeamColors: (state) => {
            const colors = getTeamColors(state.userSettings);
            state.teams.forEach((team, idx) => {
                team.backColor = colors[idx] ?? '';
                state.pirates
                    ?.filter((it) => it.teamId == team.id)
                    .forEach((it) => (it.backgroundColor = team.backColor));
            });
        },
        initSizes: (state, action: PayloadAction<ScreenSizes>) => {
            const width = action.payload.width;
            const height = action.payload.height - 56;
            const mSize = width > height ? height : width;

            if (mSize > 560) {
                state.gameSettings.cellSize = Math.floor(mSize / state.gameSettings.mapSize! / 10) * 10;
            }
            state.gameSettings.pirateSize = state.gameSettings.cellSize * 0.55;
        },
        initPiratePositions: (state) => {
            girlsMap.Map = {};
            state.pirates!.forEach((it: GamePirate) => {
                girlsMap.AddPosition(it, 1);
            });
        },
        setCurrentHumanTeam: (state) => {
            if (state.stat?.isCurrentUsersMove && state.stat.currentTeamId !== state.currentHumanTeamId) {
                state.currentHumanTeamId = state.stat.currentTeamId;
            }
        },
        setPirateAutoChange: (state, action: PayloadAction<boolean>) => {
            state.hasPirateAutoChange = action.payload;
        },
        setIncludeMovesWithRum: (state, action: PayloadAction<boolean>) => {
            state.includeMovesWithRum = action.payload;
            // переключатели рома и покупки клетки взаимоисключающие
            if (action.payload) state.buyTileForCoin = false;
            gameSlice.caseReducers.highlightHumanMoves(state, highlightHumanMoves({}));
        },
        setBuyTileForCoin: (state, action: PayloadAction<boolean>) => {
            state.buyTileForCoin = action.payload;
            // переключатели покупки клетки и рома взаимоисключающие
            if (action.payload) state.includeMovesWithRum = false;
            gameSlice.caseReducers.highlightHumanMoves(state, highlightHumanMoves({}));
        },
        chooseHumanPirate: (state, action: PayloadAction<ChooseHumanPirateActionProps>) => {
            const selectors = gameSlice.getSelectors();
            const pirate = selectors.getPirateById(state, action.payload.pirate)!;

            const currentPlayerTeam = selectors.getCurrentPlayerTeam(state)!;
            const hasPirateChanging = currentPlayerTeam.activePirate !== pirate.id;
            if (hasPirateChanging) {
                const prevPirate = selectors.getPirateById(state, currentPlayerTeam.activePirate);
                if (prevPirate) prevPirate.isActive = false;
                const nextPirate = selectors.getPirateById(state, pirate.id);
                if (nextPirate) nextPirate.isActive = true;

                currentPlayerTeam.activePirate = pirate.id;
                gameSlice.caseReducers.highlightHumanMoves(state, highlightHumanMoves({}));
                return;
            }
        },
        takeOrPutCoin: (state, action: PayloadAction<TakeOrPutCoinActionProps>) => {
            const selectors = gameSlice.getSelectors();
            const pirate = selectors.getPirateById(state, action.payload.pirate)!;

            const hasCoinChanging = pirate.withCoin !== undefined || pirate.withBigCoin !== undefined;
            if (hasCoinChanging) {
                const level = state.fields[pirate.position.y][pirate.position.x].levels[pirate.position.level];
                if (pirate.withBigCoin) {
                    pirate.withBigCoin = false;
                    if (level.pirates.coins < level.info.coins) {
                        pirate.withCoin = true;
                    }
                } else if (pirate.withCoin) {
                    pirate.withCoin = false;
                } else if (level.info.bigCoins > 0) {
                    if (level.pirates.bigCoins < level.info.bigCoins) {
                        // поднимаем лежачую большую монету
                        pirate.withBigCoin = true;
                    } else {
                        // нет лежачих - отнимаем у товарища
                        const cell = girlsMap.GetPosition(pirate);
                        const girls = selectors.getPiratesByIds(
                            state,
                            cell!.girls!.map((x) => x.id),
                        );
                        const bcGirl = girls?.find((it) => it.withBigCoin);
                        if (bcGirl) {
                            bcGirl.withBigCoin = false;
                            pirate.withBigCoin = true;
                        }
                    }
                } else if (level.info.coins > 0) {
                    if (level.pirates.coins < level.info.coins) {
                        // поднимаем лежачую монету
                        pirate.withCoin = true;
                    } else {
                        // нет лежачих - отнимаем у товарища
                        const cell = girlsMap.GetPosition(pirate);
                        const girls = selectors.getPiratesByIds(
                            state,
                            cell!.girls!.map((x) => x.id),
                        );
                        const bcGirl = girls?.find((it) => it.withCoin);
                        if (bcGirl) {
                            bcGirl.withCoin = false;
                            pirate.withCoin = true;
                        }
                    }
                }
                gameSlice.caseReducers.updateLevelCoinsData(state, updateLevelCoinsData(pirate));
                gameSlice.caseReducers.highlightHumanMoves(state, highlightHumanMoves({}));
            }
        },
        // Начало хода: активного пирата и режим хода определяет первый подходящий ход в порядке приоритета:
        // обычные ходы активного пирата, обычные ходы остальных пиратов,
        // ходы за бутылку активного пирата, ходы за бутылку остальных пиратов;
        // для обычных ходов переключатели рома и покупки клетки сняты,
        // для ходов за бутылку включён переключатель рома
        // (покупка клетки за монету не в счёт - такой ход делает любой пират команды)
        selectActivePirateByMoves: (state) => {
            const selectors = gameSlice.getSelectors();
            const currentTeam = state.teams.find((it) => it.id == state.stat?.currentTeamId);
            if (!currentTeam) return;

            const isRumMove = (move: GameMove) => move.withRumBottle || move.withRumOnMissioner || move.withRumOnFriday;
            // первый подходящий ход в порядке сервера: за бутылку или обычный, любого пирата или только заданного
            const findMove = (withRum: boolean, pirateId?: string) =>
                state.lastMoves.find(
                    (move) =>
                        !move.withBuyTile &&
                        isRumMove(move) === withRum &&
                        (pirateId === undefined || move.from.pirateIds.includes(pirateId)),
                );

            // после загрузки партии ни один пират не выбран - выбираем первого с ходами
            // независимо от автовыбора: настройка о смене выбранного пирата, а не о первом выборе
            const hasActivePirate = !!selectors.getPirateById(state, currentTeam.activePirate);
            // ходы остальных пиратов показываем, только когда активного пирата можно сменить
            const canChangePirate = state.hasPirateAutoChange || !hasActivePirate;

            const activePirateId = currentTeam.activePirate;
            const nextMove =
                findMove(false, activePirateId) ??
                (canChangePirate ? findMove(false) : undefined) ??
                findMove(true, activePirateId) ??
                (canChangePirate ? findMove(true) : undefined);

            // подходящих ходов нет - активного пирата и переключатели не меняем
            if (!nextMove) return;

            // своим ходом пират остаётся активным, иначе активным становится первый пират найденного хода;
            // на одной клетке могут стоять несколько пиратов, и ход доступен каждому из них
            const isOwnMove = nextMove.from.pirateIds.includes(activePirateId);
            const nextPirateId = isOwnMove ? activePirateId : nextMove.from.pirateIds[0];
            const nextPirate = selectors.getPirateById(state, nextPirateId);
            if (!nextPirate) return;

            if (currentTeam.activePirate !== nextPirateId) {
                const prevPirate = selectors.getPirateById(state, currentTeam.activePirate);
                if (prevPirate) prevPirate.isActive = false;

                currentTeam.activePirate = nextPirateId;
            }

            state.includeMovesWithRum = isRumMove(nextMove);
            state.buyTileForCoin = false;
        },
        highlightHumanMoves: (state, action: PayloadAction<HighlightHumanMovesActionProps>) => {
            const selectors = gameSlice.getSelectors();
            const currentTeam = state.teams.find((it) => it.id == state.stat?.currentTeamId)!;

            if (!state.stat?.isCurrentUsersMove) return;

            // undraw previous moves
            state.lastMoves.forEach((move) => {
                const cell = state.fields[move.to.y][move.to.x];
                cell.availableMoves = [];
            });

            if (action.payload.moves) {
                state.lastMoves = action.payload.moves;

                // начало хода: выбираем активного пирата и режим рома,
                // дальше их меняет только пользователь
                gameSlice.caseReducers.selectActivePirateByMoves(state);
            }

            const pirate = selectors.getPirateById(state, currentTeam.activePirate);
            if (!pirate) return;

            pirate.isActive = true;
            gameSlice.caseReducers.highlightPirate(state, highlightPirate(pirate));

            // собственно подсвечиваем ходы
            state.lastMoves
                .filter((move) => {
                    // ходы покупки клетки за монету показываются только при включенном переключателе,
                    // покупку выполняет любой пират команды - фильтры активного пирата и монеты их не касаются
                    if (move.withBuyTile) return state.buyTileForCoin;

                    // при включенном режиме покупки клетки обычные ходы по движению не показываем
                    if (state.buyTileForCoin) return false;

                    if (!move.from.pirateIds.includes(currentTeam.activePirate)) return false;

                    // в режиме рома показываем только ходы за бутылку, вне режима - только ходы без рома
                    const isRumMove = move.withRumBottle || move.withRumOnMissioner || move.withRumOnFriday;
                    if (isRumMove !== state.includeMovesWithRum) return false;

                    // отказ от полета показываем всегда - монету он не переносит
                    if (move.withAirplaneStay) return true;

                    return (
                        (pirate?.withCoin && move.withCoin) ||
                        (pirate?.withBigCoin && move.withBigCoin) ||
                        (pirate?.withCoin === undefined && pirate?.withBigCoin === undefined) ||
                        (!pirate?.withCoin && !pirate?.withBigCoin && !move.withCoin && !move.withBigCoin)
                    );
                })
                .forEach((move) => {
                    const cell = state.fields[move.to.y][move.to.x];
                    cell.availableMoves.push({
                        num: move.moveNum,
                        isRespawn: move.withRespawn,
                        isQuakeBegin: move.withQuakeFirst,
                        isQuakeEnd: move.withQuakeLast,
                        isLighthouse: move.withLighthouse,
                        isRumBottle: move.withRumBottle,
                        isRumOnMissioner: move.withRumOnMissioner,
                        isRumOnFriday: move.withRumOnFriday,
                        isBuyTile: move.withBuyTile,
                        isAirplaneStay: move.withAirplaneStay,
                        isDeath: move.deathPirateIds?.includes(pirate.id) ?? false,
                        targetPirateId: move.targetPirateId,
                        pirateId: move.withBuyTile ? move.from.pirateIds[0] : pirate.id,
                        prev: move.prev,
                        level: move.to.level,
                        isShipMoving: move.isShipMoving,
                    });
                });
        },
        removeHumanMoves: (state) => {
            // undraw previous moves
            state.lastMoves.forEach((move) => {
                const cell = state.fields[move.to.y][move.to.x];
                cell.availableMoves = [];
            });
        },
        highlightPirate: (state, action: PayloadAction<GamePirate>) => {
            const pirate = action.payload;
            if (!pirate) return;

            if (pirate?.position.x != state.highlight_x || pirate?.position.y != state.highlight_y) {
                const prevCell = state.fields[state.highlight_y][state.highlight_x];
                prevCell.highlight = false;
            }

            state.highlight_x = pirate?.position.x || 0;
            state.highlight_y = pirate?.position.y || 0;
            const curCell = state.fields[state.highlight_y][state.highlight_x];
            curCell.highlight = true;
        },
        applyPirateChanges: (state, action: PayloadAction<GamePirateChangesResponse>) => {
            const cached = {} as { [id: number]: GameLevel };
            const selectors = gameSlice.getSelectors();

            action.payload.changes.forEach((it) => {
                const team = state.teams.find((tm) => tm.id == it.teamId)!;
                if (it.isAlive === false) {
                    const place = selectors.getPirateCell(state, it.id);
                    if (place) {
                        const skull: GameLevelFeature = {
                            photo: place.cell.image?.includes('arrow') ? 'skull.png' : 'skull_light.png',
                            backgroundColor: 'transparent',
                        };
                        if (place.level.features === undefined) place.level.features = [skull];
                        else place.level.features.push(skull);
                    }
                    const pirate = state.pirates!.find((pr) => pr.id === it.id)!;
                    state.pirates = state.pirates?.filter((pr) => pr.id !== it.id);

                    debugLog('dead pirate', current(pirate));
                    girlsMap.RemovePosition(pirate);
                    gameSlice.caseReducers.updateLevelCoinsData(state, updateLevelCoinsData(pirate));
                } else if (it.isAlive === true) {
                    const newGirl = InitPirate({
                        girlType: it.type,
                        pirateId: it.id,
                        allGirls: state.pirates,
                        teamId: it.teamId,
                        imageGroupId: team.imageGroupId,
                        teamGroup: Constants.imageGroups[team.imageGroupId],
                        isFallen: it.isFallen,
                    });

                    state.pirates?.push({
                        id: it.id,
                        teamId: it.teamId,
                        position: it.position,
                        photo: newGirl.photo,
                        photoId: newGirl.photoId,
                        name: newGirl.name,
                        sized: newGirl.sized,
                        description: newGirl.description,
                        type: it.type,
                        isFallen: it.isFallen,
                        isActive: it.id === team.activePirate,
                        backgroundColor: team.backColor,
                    });
                    girlsMap.AddPosition(it, state.fields[it.position.y][it.position.x].levels.length);
                } else {
                    const pirate = state.pirates!.find((pr) => pr.id === it.id)!;

                    const cachedId = pirate.position.y * 1000 + pirate.position.x * 10 + pirate.position.level;
                    if (!Object.prototype.hasOwnProperty.call(cached, cachedId)) {
                        cached[cachedId] =
                            state.fields[pirate.position.y][pirate.position.x].levels[pirate.position.level];
                    }

                    girlsMap.RemovePosition(pirate);
                    gameSlice.caseReducers.updateLevelCoinsData(state, updateLevelCoinsData(pirate));

                    pirate.position = it.position;
                    pirate.isDrunk = it.isDrunk;
                    pirate.isInTrap = it.isInTrap;
                    pirate.isInHole = it.isInHole;
                    pirate.isActive = it.id === team.activePirate;

                    // миссионер спился - меняем фото на жёлудь с бутылкой рома, имя и описание;
                    // приходит только в момент изменения, поэтому храним состояние в пирате
                    if (it.isFallen && pirate.isFallen !== true) {
                        pirate.isFallen = true;
                        const fallenGirl = InitPirate({
                            girlType: pirate.type,
                            pirateId: pirate.id,
                            allGirls: state.pirates,
                            teamId: it.teamId,
                            imageGroupId: team.imageGroupId,
                            teamGroup: Constants.imageGroups[team.imageGroupId],
                            isFallen: true,
                        });
                        pirate.photo = fallenGirl.photo;
                        pirate.name = fallenGirl.name;
                        pirate.description = fallenGirl.description;
                    }

                    // Пятница может перейти на сторону врага - меняем команду и цвет рамки
                    if (pirate.teamId !== it.teamId) {
                        pirate.teamId = it.teamId;
                        pirate.backgroundColor = team.backColor;
                    }

                    girlsMap.AddPosition(pirate, state.fields[it.position.y][it.position.x].levels.length);
                    gameSlice.caseReducers.updateLevelCoinsData(state, updateLevelCoinsData(pirate));

                    debugLog('move pirate', current(pirate).position.x, current(pirate).position.y, current(pirate).id);
                    if (it.id === team.activePirate) {
                        gameSlice.caseReducers.highlightPirate(state, highlightPirate(pirate));
                    }
                }
            });

            debugLog(current(state.teams));
            // поднятие/опускание и автоподнятие монет
            if (selectors.getGameStatistics(state)!.isCurrentUsersMove) {
                const girlIds = new Set();
                action.payload.moves
                    .filter((move) => move.withCoin || move.withBigCoin)
                    .forEach((move) => {
                        move.from.pirateIds.forEach((it) => girlIds.add(it));
                    });
                state.pirates?.forEach((it) => {
                    const changeCoin = girlIds.has(it.id) ? true : undefined;
                    if (changeCoin != it.withCoin || changeCoin != it.withBigCoin) {
                        const cachedId = it.position.y * 1000 + it.position.x * 10 + it.position.level;
                        if (!Object.prototype.hasOwnProperty.call(cached, cachedId)) {
                            cached[cachedId] = state.fields[it.position.y][it.position.x].levels[it.position.level];
                        }

                        const cell = girlsMap.GetPosition(it);
                        const level = cached[cachedId];
                        const levelPirates = state.pirates?.filter((it) => cell?.girls?.some((x) => x.id == it.id));

                        let changeSmallCoin = changeCoin;
                        let changeBigCoin = changeCoin;

                        if (changeCoin !== undefined) {
                            changeBigCoin =
                                levelPirates!.filter((pr) => pr.id != it.id && pr.withBigCoin).length <
                                level.info.bigCoins;
                            changeSmallCoin = changeBigCoin
                                ? false
                                : levelPirates!.filter((pr) => pr.id != it.id && pr.withCoin).length < level.info.coins;
                        }
                        it.withCoin = changeSmallCoin;
                        it.withBigCoin = changeBigCoin;
                        const prt = levelPirates?.find((pr) => pr.id == it.id);
                        if (prt) {
                            prt.withCoin = changeSmallCoin;
                            prt.withBigCoin = changeBigCoin;
                        }

                        gameSlice.caseReducers.updateLevelCoinsData(state, updateLevelCoinsData(it));
                    }
                });
            }
        },
        applyChanges: (state, action: PayloadAction<CellDiffResponse[]>) => {
            action.payload.forEach((it) => {
                const cell = state.fields[it.y][it.x];
                // тип клетки меняется при открытии и разломе - запоминаем,
                // иначе открытая по ходу игры клетка навсегда останется закрытой
                cell.tileType = it.tileType;
                cell.initialCoins = it.initialCoins;
                cell.initialBigCoins = it.initialBigCoins;
                const backgroundImageSrc = getTileImage(
                    state.userSettings.imagesPackName,
                    it.tileType,
                    it.x,
                    it.y,
                    state.gameSettings.gameId,
                );
                // поворот относится к клетке, а не к рисунку (рисунок пустой клетки зависит от координат):
                // при разломе меняются местами две клетки одного типа с одной картинкой - картинка та же, поворот другой
                cell.rotate = it.rotate;
                if (cell.image != backgroundImageSrc) {
                    cell.image = backgroundImageSrc;
                }
                if (state.stat?.isGameOver) {
                    cell.dark = true;
                }
                if (cell.levels.length !== it.levels.length) {
                    // открыли новую клетку или разлом
                    cell.levels = it.levels.map(constructGameLevel);
                } else {
                    cell.levels.forEach((lev) => {
                        lev.info = it.levels[lev.info.level];
                    });
                }
            });
        },
        updateLevelCoinsData: (state, action: PayloadAction<GamePiratePosition>) => {
            const field = state.fields[action.payload.position.y][action.payload.position.x];
            const level = field.levels[action.payload.position.level];
            const girlsLevel = girlsMap.GetPosition(action.payload);
            const levelPirates = state.pirates?.filter((it) => girlsLevel?.girls?.some((x) => x.id == it.id));
            level.pirates = {
                coins: levelPirates?.filter((it) => it.withCoin).length ?? 0,
                bigCoins: levelPirates?.filter((it) => it.withBigCoin).length ?? 0,
            };
            level.freeCoinGirlId = !field.image?.includes('ship')
                ? levelPirates?.find(
                      (it) =>
                          (!it.withBigCoin && level.pirates.bigCoins < level.info.bigCoins) ||
                          (!it.withCoin && level.pirates.coins < level.info.coins),
                  )?.id
                : undefined;
        },
        checkBottles: (state, action: PayloadAction<GameScore[] | undefined>) => {
            const curTeam = gameSlice.getSelectors().getCurrentPlayerTeam(state);
            const curScores = state.teamScores?.find((it) => it.teamId === curTeam?.id);
            const newScores = action.payload?.find((it) => it.teamId === curTeam?.id);

            // после покупки клетки за монету переключатель гасим сам
            // (режим рома определяется по новым ходам в highlightHumanMoves)
            if (curScores && newScores && curScores.coins > newScores.coins) {
                state.buyTileForCoin = false;
            }
        },
        applyStat: (state, action: PayloadAction<GameStatisticsResponse>) => {
            state.stat = action.payload.stats;
            state.teamScores = action.payload.teamScores;

            // вызываем после присваивания stat, т.к. именно от туда приходит stat.currentTeamId
            gameSlice.caseReducers.setCurrentHumanTeam(state);
        },
        applyTurnChanges: (state, action: PayloadAction<GameTurnQueueItem>) => {
            // событие хода ждёт своей очереди в анимации, и за это время пользователь мог начать
            // или открыть другую партию: ход чужой партии пропускаем - его пиратов нет в текущем состоянии
            const gameId = state.gameSettings.gameId;
            if (gameId === undefined || action.payload.gameId !== gameId) return;

            // все изменения одного хода применяем одним действием, чтобы партия не могла смениться
            // между его частями; порядок важен: checkBottles сравнивает старые очки с новыми,
            // остальные читают уже новый stat
            const { data } = action.payload;
            gameSlice.caseReducers.removeHumanMoves(state);
            gameSlice.caseReducers.checkBottles(state, checkBottles(data.teamScores));
            gameSlice.caseReducers.applyStat(state, applyStat(data));
            gameSlice.caseReducers.applyChanges(state, applyChanges(data.changes));
            gameSlice.caseReducers.applyPirateChanges(
                state,
                applyPirateChanges({ moves: data.moves, changes: data.pirateChanges }),
            );
            gameSlice.caseReducers.highlightHumanMoves(state, highlightHumanMoves({ moves: data.moves }));

            if (data.stats.isGameOver) {
                gameSlice.caseReducers.removeHumanMoves(state);
                // номер секретной карты сервер присылает с последним ходом
                if (data.mapId !== undefined) {
                    state.gameSettings.mapId = data.mapId;
                }
            }
        },
        setTilesPackNames: (state, action: PayloadAction<string[]>) => {
            state.gameSettings.tilesPackNames = action.payload;
        },
        setMapForecasts: (state, action: PayloadAction<GameForecast[] | undefined>) => {
            state.mapForecasts = action.payload;
        },
    },
    selectors: {
        getTeamById: (state, teamId: number): TeamState | undefined => state.teams.find((it) => it.id == teamId),
        getCurrentPlayerTeam: (state): TeamState | undefined =>
            state.teams.find((it) => it.id == state.currentHumanTeamId),
        // возвращает объекты пиратов целиком, поэтому memoize из proxy-memoize не годится:
        // он следит только за прочитанным teamId и не заметил бы изменений остальных полей
        getCurrentPlayerPirates: createSelector(
            (state: GameState) => state.pirates,
            (state: GameState) => state.currentHumanTeamId,
            (pirates, teamId) => pirates?.filter((it) => it.teamId == teamId),
            // наши пираты не менялись (например, ходил соперник) - возвращаем прежний массив
            { memoizeOptions: { resultEqualityCheck: shallowEqual } },
        ),
        getPiratesIds: memoize((state): string[] | undefined => state.pirates?.map((it) => it.id)),
        getPirateById: (state, pirateId: string): GamePirate | undefined =>
            state.pirates?.find((it) => it.id === pirateId),
        getPiratesByIds: (state, pirateIds: string[]): GamePirate[] | undefined =>
            state.pirates?.filter((it) => pirateIds.indexOf(it.id) >= 0),
        getPirateCell: (state, pirateId: string): GamePlace | undefined => {
            const gamePirate = gameSlice.getSelectors().getPirateById(state, pirateId);
            if (!gamePirate) return undefined;
            const cell = state.fields[gamePirate.position.y][gamePirate.position.x];
            const level = cell.levels[gamePirate.position.level];
            return {
                cell,
                level,
            };
        },
        getUserSettings: (state): BrowserStorage => state.userSettings,
        getGameSettings: (state): GameStateSettings => state.gameSettings,
        getGameField: (state, row: number, col: number): FieldState => state.fields[row][col],
        getMapForecasts: (state): GameForecast[] | undefined => state.mapForecasts,
        getPirateAutoChange: (state): boolean => state.hasPirateAutoChange,
        getIncludeMovesWithRum: (state): boolean => state.includeMovesWithRum,
        getGameStatistics: (state): GameStat | undefined => state.stat,
        getTeamScores: createSelector(
            (state: GameState) => state.teamScores,
            (state: GameState) => state.teams,
            (teamScores, teams): TeamScores[] | undefined =>
                teamScores?.map((it) => {
                    const team = teams.find((t) => t.id == it.teamId);
                    return {
                        teamId: team?.id,
                        name: team?.name,
                        backColor: team?.backColor,
                        imageGroupId: team?.imageGroupId,
                        coins: it.coins,
                        bottles: it.rumBottles,
                        wasteTime: it.wasteTime,
                    } as TeamScores;
                }),
        ),
        getRumBottles: (state): number => {
            const curTeam = gameSlice.getSelectors().getCurrentPlayerTeam(state);
            const curScores = state.teamScores?.find((it) => it.teamId === curTeam?.id);
            return curScores?.rumBottles ?? 0;
        },
        getBuyTileForCoin: (state): boolean => state.buyTileForCoin,
        getBuyTileMovesAvailable: (): boolean => true,
        getTeamCoins: (state): number => {
            const curTeam = gameSlice.getSelectors().getCurrentPlayerTeam(state);
            const curScores = state.teamScores?.find((it) => it.teamId === curTeam?.id);
            return curScores?.coins ?? 0;
        },
    },
});

export const {
    initMySettings,
    saveMySettings,
    initMap,
    refreshMap,
    initGame,
    initTeams,
    initPhotos,
    changeTeamImageGroup,
    initTeamPhotos,
    refreshTeamColors,
    initSizes,
    initPiratePositions,
    setCurrentHumanTeam,
    setPirateAutoChange,
    setIncludeMovesWithRum,
    setBuyTileForCoin,
    chooseHumanPirate,
    takeOrPutCoin,
    highlightPirate,
    highlightHumanMoves,
    removeHumanMoves,
    applyPirateChanges,
    applyChanges,
    updateLevelCoinsData,
    checkBottles,
    applyStat,
    applyTurnChanges,
    setTilesPackNames,
    setMapForecasts,
} = gameSlice.actions;

export const {
    getCurrentPlayerTeam,
    getCurrentPlayerPirates,
    getPiratesIds,
    getPirateById,
    getPiratesByIds,
    getGameField,
    getGameSettings,
    getUserSettings,
    getMapForecasts,
    getPirateAutoChange,
    getIncludeMovesWithRum,
    getBuyTileForCoin,
    getBuyTileMovesAvailable,
    getGameStatistics,
    getTeamScores,
    getRumBottles,
    getTeamCoins,
} = gameSlice.selectors;

export default gameSlice.reducer;
