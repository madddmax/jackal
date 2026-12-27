import { pirateIdentities } from '../logic/components/pirateIdentities';
import { girlsMap, hasFreeMoney } from '../logic/gameLogic';
import { GameState, TeamState } from '../types';
import { GameMapResponse, GameStartResponse, GameTeamResponse, GameTurnResponse } from '../types/gameSaga';
import reducer, {
    applyChanges,
    applyPirateChanges,
    applyStat,
    applyTurnChanges,
    changeTeamImageGroup,
    chooseHumanPirate,
    getCurrentPlayerPirates,
    getTeamScores,
    highlightHumanMoves,
    initGame,
    initMap,
    initMySettings,
    initPhotos,
    initPiratePositions,
    initSizes,
    initTeams,
    refreshMap,
    refreshTeamColors,
    removeHumanMoves,
    setBuyTileForCoin,
    setCurrentHumanTeam,
    setIncludeMovesWithRum,
    setPirateAutoChange,
    takeOrPutCoin,
} from './gameSlice';
import { getMapData } from './mapDataForTests';
import { Constants, ImageGroupsIds, ImagesPacksIds } from '/app/constants';
import { PlayerTypes } from '/common/constants';

const testTeamId = 12;

const twoTeamsData: GameTeamResponse[] = [
    {
        id: 5,
        name: 'girls',
        coins: 0,
        userId: 0,
        isHuman: false,
        ship: {
            x: 5,
            y: 0,
        },
    },
    {
        id: testTeamId,
        isCurrentUser: true,
        name: 'boys',
        userId: 2,
        isHuman: true,
        coins: 0,
        ship: {
            x: 5,
            y: 10,
        },
    },
];

const fourTeamsData: GameTeamResponse[] = [
    {
        id: 5,
        name: 'girls',
        userId: 0,
        isHuman: false,
        coins: 0,
        ship: {
            x: 5,
            y: 0,
        },
    },
    {
        id: testTeamId,
        name: 'boys',
        userId: 2,
        isHuman: true,
        coins: 0,
        ship: {
            x: 0,
            y: 5,
        },
    },
    {
        id: 7,
        name: 'cats',
        userId: 0,
        isHuman: false,
        coins: 0,
        ship: {
            x: 5,
            y: 10,
        },
    },
    {
        id: 8,
        name: 'dogs',
        userId: 0,
        isHuman: false,
        coins: 0,
        ship: {
            x: 10,
            y: 5,
        },
    },
];

const getPirates = (data: GamePiratePosition[]): GamePirate[] => {
    return data.map(
        (it) =>
            ({
                id: it.id,
                teamId: it.teamId,
                position: it.position,
                photo: '',
                photoId: 0,
                withCoin: false,
                type: Constants.pirateTypes.Usual,
            }) as GamePirate,
    );
};

const testPirates: GamePirate[] = [
    {
        id: '100',
        teamId: 5,
        position: {
            level: 0,
            x: 2,
            y: 0,
        },
        photo: '',
        photoId: 0,
        type: Constants.pirateTypes.Usual,
    },
    {
        id: '200',
        teamId: testTeamId,
        position: {
            level: 0,
            x: 2,
            y: 4,
        },
        photo: '',
        photoId: 0,
        type: Constants.pirateTypes.Usual,
    },
];

const getState = (pirates: GamePirate[]): GameState => ({
    fields: [[]],
    lastMoves: [],
    gameSettings: {
        mapSize: 5,
        cellSize: 50,
        pirateSize: 15,
        tilesPackNames: [],
    },
    userSettings: {
        groups: [ImageGroupsIds.girls, ImageGroupsIds.redalert, ImageGroupsIds.orcs, ImageGroupsIds.skulls],
        mapSize: 11,
        hasChessBar: false,
        players: [PlayerTypes.Human, PlayerTypes.Robot2, PlayerTypes.Robot, PlayerTypes.Robot2],
        playersMode: 4,
        gameSpeed: 0,
        imagesPackName: ImagesPacksIds.classic,
        classicTeamColors: false,
        showInitialCoinCells: false,
    },
    stat: {
        turnNumber: 1,
        currentTeamId: testTeamId,
        currentUserId: 2,
        isCurrentUsersMove: true,
        isGameOver: false,
        gameMessage: '',
    },
    teams: [],
    pirates: pirates,
    currentHumanTeamId: 0,
    highlight_x: 0,
    highlight_y: 0,
    hasPirateAutoChange: true,
    includeMovesWithRum: false,
    buyTileForCoin: false,
});

describe('redux init tests', () => {
    let defaultState: GameState;

    afterEach(() => jest.restoreAllMocks());

    beforeAll(() => {
        defaultState = getState(testPirates);
    });

    test('Инициализируем карту', () => {
        const result: GameState = reducer(defaultState, initMap(getMapData));
        expect(result).toHaveProperty('fields');
        expect(result.fields).toHaveLength(5);
        result.fields.forEach((it) => {
            expect(it).toHaveLength(5);
        });
    });

    test('При инициализации карты запоминаем исходные монеты клеток', () => {
        // сервер передаёт исходные монеты каждой клетки, в том числе нулевые; клетка без них - ответ старого сервера
        const mapData: GameMapResponse = {
            ...getMapData,
            changes: getMapData.changes.map((it, idx) =>
                idx === 12 ? { ...it, tileType: 'chest', initialCoins: 3, initialBigCoins: 0 } : it,
            ),
        };
        const result = reducer(defaultState, initMap(mapData));

        expect(result.fields[2][2].initialCoins).toEqual(3);
        expect(result.fields[2][2].initialBigCoins).toEqual(0);
        expect(result.fields[0][0].initialCoins).toBeUndefined();
    });

    test('Инициализируем команды для игры 1х1', () => {
        const result = reducer(defaultState, initTeams(twoTeamsData));
        expect(result.teams).toHaveLength(2);
        expect(result.teams[0].imageGroupId).toEqual(ImageGroupsIds.girls);
        expect(result.teams[1].imageGroupId).toEqual(ImageGroupsIds.orcs);
    });

    test('Инициализируем команды для игры 2х2', () => {
        const result = reducer(defaultState, initTeams(fourTeamsData));
        expect(result.teams).toHaveLength(4);
        expect(result.teams[0].imageGroupId).toEqual(ImageGroupsIds.girls);
        expect(result.teams[1].imageGroupId).toEqual(ImageGroupsIds.redalert);
    });

    test('Определяем фотки пираток', () => {
        const currentState = reducer(defaultState, initTeams(twoTeamsData));
        const result = reducer(currentState, initPhotos());
        expect(result.pirates).not.toBeUndefined();
        expect(result.pirates).not.toBeNull();
        expect(result.pirates).toHaveLength(2);
        result.pirates!.forEach((it) => {
            expect(it.photoId).toBeGreaterThan(0);
        });
        expect(result.pirates![0].photo).toContain(ImageGroupsIds.girls + '/pirate_');
        expect(result.pirates![0].backgroundColor).toEqual('DarkRed');
        expect(result.pirates![1].photo).toContain(ImageGroupsIds.orcs + '/pirate_');
        expect(result.pirates![1].backgroundColor).toEqual('DarkBlue');
    });

    test('Спившийся миссионер при загрузке игры сразу получает имя и фото жёлудя с бутылкой рома', () => {
        // выпадает первый рисунок героя
        jest.spyOn(Math, 'random').mockReturnValue(0.1);
        // при перезагрузке игры миссионер приходит спившимся, фото пиратов ещё не определены
        const missioner: GamePirate = {
            id: '600',
            teamId: testTeamId,
            position: { level: 0, x: 2, y: 3 },
            photo: '',
            photoId: 0,
            type: Constants.pirateTypes.Missioner,
            isFallen: true,
        };
        let result = reducer(getState([...testPirates, missioner]), initTeams(twoTeamsData));
        result = reducer(result, initPhotos());

        expect(result.pirates?.find((it) => it.id == '600')?.photo).toEqual('common_missioners/missioner_1_fallen.jpg');
        expect(result.pirates?.find((it) => it.id == '600')?.name).toEqual(Constants.missionerFallenPhotos[0].name);

        // смена набора картинок команды фото спившегося миссионера не сбрасывает
        result = reducer(result, changeTeamImageGroup({ teamId: testTeamId, imageGroupId: ImageGroupsIds.anime }));
        expect(result.pirates?.find((it) => it.id == '600')?.photo).toEqual('common_missioners/missioner_1_fallen.jpg');
    });

    test('Перекрашиваем команды в классические цвета', () => {
        const stateWithTeams = reducer(reducer(defaultState, initTeams(twoTeamsData)), initPhotos());
        const classicOn = reducer(
            stateWithTeams,
            initMySettings({ ...stateWithTeams.userSettings, classicTeamColors: true }),
        );
        const result = reducer(classicOn, refreshTeamColors());

        expect(result.teams[0].backColor).toEqual(Constants.classicTeamColors[0]);
        expect(result.teams[1].backColor).toEqual(Constants.classicTeamColors[1]);
        expect(result.pirates![0].backgroundColor).toEqual(Constants.classicTeamColors[0]);
        expect(result.pirates![1].backgroundColor).toEqual(Constants.classicTeamColors[1]);
    });

    test('Определяем размеры объектов на карте', () => {
        let result = reducer(
            defaultState,
            initSizes({
                width: 1000,
                height: 500,
            }),
        );
        expect(result.gameSettings.cellSize).toEqual(50);
        expect(result.gameSettings.pirateSize).toBeGreaterThanOrEqual(25);
        expect(result.gameSettings.pirateSize).toBeLessThanOrEqual(30);
        result = reducer(
            defaultState,
            initSizes({
                width: 720,
                height: 680,
            }),
        );
        expect(result.gameSettings.cellSize).toEqual(120);
        expect(result.gameSettings.pirateSize).toBeGreaterThanOrEqual(60);
        expect(result.gameSettings.pirateSize).toBeLessThanOrEqual(70);
    });

    test('Инициализируем словарик с позициями пираток', () => {
        reducer(defaultState, initPiratePositions());
        expect(girlsMap.Map).toEqual(
            expect.objectContaining({
                '20': { girls: [{ id: '100', teamId: 5, order: 0 }], level: 0, levelsCountInCell: 1 },
                '4020': { girls: [{ id: '200', teamId: testTeamId, order: 0 }], level: 0, levelsCountInCell: 1 },
            }),
        );
    });

    test('Инициализируем пираток на карте и словарик с позициями пираток', () => {
        let currentState = reducer(defaultState, initMap(getMapData));
        currentState = reducer(currentState, initTeams(twoTeamsData));
        const result = reducer(
            currentState,
            applyPirateChanges({
                changes: testPirates.map((it) => ({ ...it })),
                moves: [],
            }),
        );
        expect(result.pirates).toHaveLength(2);
        expect(girlsMap.Map).toEqual(
            expect.objectContaining({
                '20': { girls: [{ id: '100', teamId: 5, order: 0 }], level: 0, levelsCountInCell: 1 },
                '4020': { girls: [{ id: '200', teamId: testTeamId, order: 0 }], level: 0, levelsCountInCell: 1 },
            }),
        );
    });

    test('Устанавливаем текущую команду', () => {
        const result = reducer(defaultState, initTeams(twoTeamsData));
        expect(reducer(result, setCurrentHumanTeam())).toEqual(
            expect.objectContaining({
                currentHumanTeamId: testTeamId,
            }),
        );
    });
});

describe('redux basic tests', () => {
    let previousState: GameState;

    beforeAll(() => {
        const pirates = getPirates([
            { id: '100', teamId: 5, position: { level: 0, x: 2, y: 0 } },
            { id: '200', teamId: testTeamId, position: { level: 0, x: 2, y: 4 } },
            { id: '300', teamId: testTeamId, position: { level: 0, x: 2, y: 4 } },
        ]);

        previousState = getState(pirates);
        previousState = reducer(previousState, initMap(getMapData));
        previousState = reducer(previousState, initTeams(twoTeamsData));
        previousState = reducer(
            previousState,
            applyPirateChanges({
                changes: pirates,
                moves: [],
            }),
        );
        previousState = reducer(previousState, setCurrentHumanTeam());
    });

    test('Автовыбор персонажа, для которого возможны ходы, и подсвечивание его ходов', () => {
        expect(previousState.fields[2][2].availableMoves).toHaveLength(0);
        expect(previousState.highlight_x).toEqual(0);
        expect(previousState.highlight_y).toEqual(0);

        const result = reducer(
            previousState,
            highlightHumanMoves({
                moves: [
                    {
                        moveNum: 1,
                        from: { pirateIds: ['200'], level: 0, x: 2, y: 4 },
                        to: { pirateIds: ['200'], level: 0, x: 2, y: 2 },
                        withCoin: true,
                        withBigCoin: false,
                        withRumBottle: false,
                        withRumOnMissioner: false,
                        withRumOnFriday: false,
                        withRespawn: false,
                        withLighthouse: false,
                        withQuakeFirst: false,
                        withQuakeLast: false,
                        withCannabis: false,
                        withBuyTile: false,
                        withAirplaneStay: false,
                        isShipMoving: false,
                    },
                ],
            }),
        );

        expect(result.fields[2][2].availableMoves).toHaveLength(1);
        expect(result.teams.find((it) => it.id === testTeamId)?.activePirate).toEqual('200');
        expect(result.highlight_x).toEqual(2);
        expect(result.highlight_y).toEqual(4);
        const girl = result.pirates?.find((it) => it.id == '200');
        expect(girl).not.toBeUndefined();
        expect(girl).not.toBeNull();
        expect(girl?.isActive).toBeTruthy();
    });

    test('Убираем подсветку ходов', () => {
        const currentState = reducer(
            previousState,
            highlightHumanMoves({
                moves: [
                    {
                        moveNum: 1,
                        from: { pirateIds: ['200'], level: 0, x: 2, y: 4 },
                        to: { pirateIds: ['200'], level: 0, x: 2, y: 2 },
                        withCoin: true,
                        withBigCoin: false,
                        withRumBottle: false,
                        withRumOnMissioner: false,
                        withRumOnFriday: false,
                        withRespawn: false,
                        withLighthouse: false,
                        withQuakeFirst: false,
                        withQuakeLast: false,
                        withCannabis: false,
                        withBuyTile: false,
                        withAirplaneStay: false,
                        isShipMoving: false,
                    },
                ],
            }),
        );

        expect(currentState.fields[2][2].availableMoves).toHaveLength(1);

        const result = reducer(currentState, removeHumanMoves());

        expect(result.fields[2][2].availableMoves).toHaveLength(0);
    });

    test('Выбираем активного пирата', () => {
        const result = reducer(previousState, chooseHumanPirate({ pirate: '200' }));
        expect(result.teams.find((it) => it.id === testTeamId)?.activePirate).toEqual('200');
        expect(result.highlight_x).toEqual(2);
        expect(result.highlight_y).toEqual(4);
        const boy = result.pirates?.find((it) => it.id == '200');
        expect(boy).not.toBeUndefined();
        expect(boy).not.toBeNull();
        expect(boy?.isActive).toBeTruthy();
    });

    test('Меняем активного пирата', () => {
        const currentState = reducer(previousState, chooseHumanPirate({ pirate: '200' }));
        const result = reducer(currentState, chooseHumanPirate({ pirate: '300' }));
        expect(result.teams).toContainEqual({
            activePirate: '300',
            backColor: 'DarkBlue',
            imageGroupId: ImageGroupsIds.orcs,
            name: 'boys',
            id: testTeamId,
            isHuman: true,
            isCurrentUser: true,
        } as TeamState);
        expect(result.highlight_x).toEqual(2);
        expect(result.highlight_y).toEqual(4);
        const pboy = result.pirates?.find((it) => it.id == '200');
        expect(pboy?.isActive).toBeFalsy();
        const sboy = result.pirates?.find((it) => it.id == '300');
        expect(sboy?.isActive).toBeTruthy();
    });

    test('Уходим с клетки, на клетке - никого', () => {
        const currentState = reducer(previousState, chooseHumanPirate({ pirate: '300' }));
        const result = reducer(
            currentState,
            applyPirateChanges({
                changes: [
                    {
                        id: '300',
                        type: Constants.pirateTypes.Usual,
                        teamId: testTeamId,
                        position: { level: 0, x: 2, y: 2 },
                    },
                ],
                moves: [],
            }),
        );
        expect(result.highlight_x).toEqual(2);
        expect(result.highlight_y).toEqual(2);
        const boy = result.pirates?.find((it) => it.id == '300');
        expect(boy?.position).toEqual({ level: 0, x: 2, y: 2 });
        expect(girlsMap.Map).toEqual(
            expect.objectContaining({
                '20': { girls: [{ id: '100', teamId: 5, order: 0 }], level: 0, levelsCountInCell: 1 },
                '2020': { girls: [{ id: '300', teamId: testTeamId, order: 0 }], level: 0, levelsCountInCell: 1 },
                '4020': { girls: [{ id: '200', teamId: testTeamId, order: 0 }], level: 0, levelsCountInCell: 1 },
            }),
        );
    });
});

describe('redux money actions tests', () => {
    let previousState: GameState;

    beforeAll(() => {
        const pirates = getPirates([
            { id: '100', teamId: 5, position: { level: 0, x: 2, y: 0 } },
            { id: '200', teamId: testTeamId, position: { level: 0, x: 2, y: 4 } },
            { id: '300', teamId: testTeamId, position: { level: 0, x: 2, y: 4 } },
        ]);

        previousState = getState(pirates);
        previousState = reducer(previousState, initMap(getMapData));
        previousState = reducer(previousState, initTeams(twoTeamsData));
        previousState = reducer(
            previousState,
            applyPirateChanges({
                changes: pirates,
                moves: [
                    {
                        moveNum: 1,
                        from: { pirateIds: ['200'], level: 0, x: 2, y: 4 },
                        to: { pirateIds: ['200'], level: 0, x: 2, y: 2 },
                        withCoin: true,
                        withBigCoin: false,
                        withRumBottle: false,
                        withRumOnMissioner: false,
                        withRumOnFriday: false,
                        withRespawn: false,
                        withLighthouse: false,
                        withQuakeFirst: false,
                        withQuakeLast: false,
                        withCannabis: false,
                        withBuyTile: false,
                        withAirplaneStay: false,
                        isShipMoving: false,
                    },
                    {
                        moveNum: 2,
                        from: { pirateIds: ['200'], level: 0, x: 2, y: 4 },
                        to: { pirateIds: ['200'], level: 0, x: 2, y: 2 },
                        withCoin: false,
                        withBigCoin: false,
                        withRumBottle: false,
                        withRumOnMissioner: false,
                        withRumOnFriday: false,
                        withRespawn: false,
                        withLighthouse: false,
                        withQuakeFirst: false,
                        withQuakeLast: false,
                        withCannabis: false,
                        withBuyTile: false,
                        withAirplaneStay: false,
                        isShipMoving: false,
                    },
                ],
            }),
        );
    });

    test('Автоподнятие монеты по возможному действию', () => {
        expect(previousState.pirates?.find((it) => it.id == '200')?.withCoin).toBeTruthy();
        const level = previousState.fields[4][2].levels[0];
        expect(level.info).toEqual({
            level: 0,
            coins: 2,
            bigCoins: 0,
        });
        expect(level.pirates).toEqual({
            coins: 1,
            bigCoins: 0,
        });
        expect(hasFreeMoney(level)).toEqual(true);
    });

    test('Отказ от полета передается в ходы и виден даже с монетой у пирата', () => {
        // пират 200 держит монету - видны только ходы с монетой
        expect(previousState.pirates?.find((it) => it.id == '200')?.withCoin).toBeTruthy();

        const getMove = (moveNum: number, to: { x: number; y: number }, flags: Partial<GameMove> = {}): GameMove => ({
            moveNum,
            from: { pirateIds: ['200'], level: 0, x: 2, y: 4 },
            to: { pirateIds: [], level: 0, x: to.x, y: to.y },
            withCoin: false,
            withBigCoin: false,
            withRumBottle: false,
            withRumOnMissioner: false,
            withRumOnFriday: false,
            withRespawn: false,
            withLighthouse: false,
            withQuakeFirst: false,
            withQuakeLast: false,
            withCannabis: false,
            withBuyTile: false,
            withAirplaneStay: false,
            isShipMoving: false,
            ...flags,
        });

        const result = reducer(
            previousState,
            highlightHumanMoves({
                moves: [
                    getMove(1, { x: 2, y: 4 }, { withAirplaneStay: true }),
                    getMove(2, { x: 2, y: 2 }),
                    getMove(3, { x: 2, y: 3 }, { withCoin: true }),
                ],
            }),
        );

        // отказ от полета показываем всегда
        expect(result.fields[4][2].availableMoves).toEqual([expect.objectContaining({ isAirplaneStay: true })]);

        // обычный ход без монеты скрыт, ход с монетой виден
        expect(result.fields[2][2].availableMoves).toHaveLength(0);
        expect(result.fields[3][2].availableMoves).toEqual([expect.objectContaining({ isAirplaneStay: false })]);
    });

    test('Кладём монету', () => {
        let currentState = reducer(previousState, setCurrentHumanTeam());
        currentState = reducer(currentState, chooseHumanPirate({ pirate: '200' }));
        expect(currentState.highlight_x).toEqual(2);
        expect(currentState.highlight_y).toEqual(4);
        const preLevel = currentState.fields[4][2].levels[0];
        expect(preLevel.info).toEqual({
            level: 0,
            coins: 2,
            bigCoins: 0,
        });
        expect(preLevel.pirates).toEqual({
            coins: 1,
            bigCoins: 0,
        });
        expect(hasFreeMoney(preLevel)).toEqual(true);

        const result = reducer(currentState, takeOrPutCoin({ pirate: '200' }));

        const boy = result.pirates?.find((it) => it.id == '200');
        expect(boy?.withCoin).toBeFalsy();
        expect(boy?.isActive).toBeTruthy();
        const postLevel = result.fields[4][2].levels[0];
        expect(postLevel.info).toEqual({
            level: 0,
            coins: 2,
            bigCoins: 0,
        });
        expect(postLevel.pirates).toEqual({
            coins: 0,
            bigCoins: 0,
        });
        expect(hasFreeMoney(postLevel)).toEqual(true);
    });
});

describe('redux logic tests', () => {
    let previousState: GameState;

    afterEach(() => jest.restoreAllMocks());

    beforeAll(() => {
        const pirates = getPirates([
            { id: '100', teamId: 5, position: { level: 0, x: 2, y: 0 } },
            { id: '200', teamId: testTeamId, position: { level: 0, x: 2, y: 4 } },
            { id: '300', teamId: testTeamId, position: { level: 0, x: 2, y: 4 } },
        ]);

        previousState = getState(pirates);
        previousState = reducer(previousState, initMap(getMapData));
        previousState = reducer(previousState, initTeams(twoTeamsData));
        previousState = reducer(
            previousState,
            applyPirateChanges({
                changes: pirates,
                moves: [],
            }),
        );
        previousState = reducer(previousState, setCurrentHumanTeam());
        previousState = reducer(previousState, chooseHumanPirate({ pirate: '200' }));
    });

    test('Производим изменения на карте', () => {
        const result = reducer(
            previousState,
            applyChanges([
                {
                    tileType: 'forest',
                    rotate: 2,
                    levels: [
                        { level: 0, coins: 0, bigCoins: 0 },
                        { level: 1, coins: 0, bigCoins: 0 },
                        { level: 2, coins: 0, bigCoins: 0 },
                    ],
                    x: 2,
                    y: 4,
                },
            ]),
        );

        const level = result.fields[4][2].levels[0];
        expect(level.info).toEqual({
            level: 0,
            coins: 0,
            bigCoins: 0,
        });
        expect(level.pirates).toEqual({
            coins: 0,
            bigCoins: 0,
        });
        expect(hasFreeMoney(level)).toEqual(false);

        // вместе с картинкой обновляются тип и поворот клетки
        expect(result.fields[4][2].tileType).toEqual('forest');
        expect(result.fields[4][2].rotate).toEqual(2);
    });

    test('Открываем клетку с монетами - запоминаем её исходные монеты', () => {
        const result = reducer(
            previousState,
            applyChanges([
                {
                    tileType: 'chest',
                    rotate: 0,
                    initialCoins: 2,
                    initialBigCoins: 0,
                    levels: [{ level: 0, coins: 1, bigCoins: 0 }],
                    x: 2,
                    y: 3,
                },
            ]),
        );

        expect(result.fields[3][2].tileType).toEqual('chest');
        expect(result.fields[3][2].initialCoins).toEqual(2);
        expect(result.fields[3][2].initialBigCoins).toEqual(0);
        // текущие монеты клетки приходят как есть
        expect(result.fields[3][2].levels[0].info.coins).toEqual(1);
    });

    test('Открываем Бен Ганна', () => {
        expect(previousState.pirates).toHaveLength(3);
        expect(previousState.highlight_x).toEqual(2);
        expect(previousState.highlight_y).toEqual(4);

        const result = reducer(
            previousState,
            applyPirateChanges({
                changes: [
                    {
                        id: '200',
                        type: Constants.pirateTypes.Usual,
                        teamId: testTeamId,
                        position: {
                            level: 0,
                            x: 2,
                            y: 3,
                        },
                    },
                    {
                        id: '400',
                        type: Constants.pirateTypes.BenGunn,
                        teamId: testTeamId,
                        position: {
                            level: 0,
                            x: 2,
                            y: 3,
                        },
                        isAlive: true,
                    },
                ],
                moves: [],
            }),
        );

        expect(result.pirates).toHaveLength(4);
        const boy = result.pirates?.find((it) => it.id == '200');
        expect(boy?.position).toEqual({ level: 0, x: 2, y: 3 });
        expect(boy?.isActive).toBeTruthy();
        const ben = result.pirates?.find((it) => it.id == '400');
        expect(ben?.position).toEqual({ level: 0, x: 2, y: 3 });
        expect(ben?.isActive).toBeFalsy();
        expect(ben?.backgroundColor).toEqual('DarkBlue');
        expect(result.highlight_x).toEqual(2);
        expect(result.highlight_y).toEqual(3);
        const level = result.fields[3][2].levels[0];
        expect(level.info).toEqual({
            level: 0,
            coins: 0,
            bigCoins: 0,
        });
        expect(level.pirates).toEqual({
            coins: 0,
            bigCoins: 0,
        });
        expect(hasFreeMoney(level)).toEqual(false);

        expect(girlsMap.Map).toEqual(
            expect.objectContaining({
                '20': { girls: [{ id: '100', teamId: 5, order: 0 }], level: 0, levelsCountInCell: 1 },
                '3020': {
                    girls: [
                        { id: '200', teamId: testTeamId, order: 0 },
                        { id: '400', teamId: testTeamId, order: 1 },
                    ],
                    level: 0,
                    levelsCountInCell: 1,
                },
                '4020': { girls: [{ id: '300', teamId: testTeamId, order: 1 }], level: 0, levelsCountInCell: 1 },
            }),
        );
    });

    test('Находим Пятницу', () => {
        // выпадает первый рисунок героя
        jest.spyOn(Math, 'random').mockReturnValue(0.1);
        const result = reducer(
            previousState,
            applyPirateChanges({
                changes: [
                    {
                        id: '200',
                        type: Constants.pirateTypes.Usual,
                        teamId: testTeamId,
                        position: {
                            level: 0,
                            x: 2,
                            y: 3,
                        },
                    },
                    {
                        id: '500',
                        type: Constants.pirateTypes.Friday,
                        teamId: testTeamId,
                        position: {
                            level: 0,
                            x: 2,
                            y: 3,
                        },
                        isAlive: true,
                    },
                ],
                moves: [],
            }),
        );

        expect(result.pirates).toHaveLength(4);
        const friday = result.pirates?.find((it) => it.id == '500');
        expect(friday?.type).toEqual(Constants.pirateTypes.Friday);
        expect(friday?.photo).toEqual('commonfridays/friday_1.jpg');
        expect(friday?.name).toEqual('Пятница Белка');
        expect(friday?.backgroundColor).toEqual('DarkBlue');
        expect(friday?.position).toEqual({ level: 0, x: 2, y: 3 });
    });

    test('Находим миссионера', () => {
        // выпадает первый рисунок героя
        jest.spyOn(Math, 'random').mockReturnValue(0.1);
        const result = reducer(
            previousState,
            applyPirateChanges({
                changes: [
                    {
                        id: '200',
                        type: Constants.pirateTypes.Usual,
                        teamId: testTeamId,
                        position: {
                            level: 0,
                            x: 2,
                            y: 3,
                        },
                    },
                    {
                        id: '600',
                        type: Constants.pirateTypes.Missioner,
                        teamId: testTeamId,
                        position: {
                            level: 0,
                            x: 2,
                            y: 3,
                        },
                        isAlive: true,
                    },
                ],
                moves: [],
            }),
        );

        expect(result.pirates).toHaveLength(4);
        const missioner = result.pirates?.find((it) => it.id == '600');
        expect(missioner?.type).toEqual(Constants.pirateTypes.Missioner);
        expect(missioner?.photo).toEqual('common_missioners/missioner_1.jpg');
        expect(missioner?.name).toEqual('Миссионер Жёлудь');
        expect(missioner?.backgroundColor).toEqual('DarkBlue');
        expect(missioner?.position).toEqual({ level: 0, x: 2, y: 3 });
    });

    test('Миссионер спивается - фото меняется на жёлудь с бутылкой рома', () => {
        // выпадает первый рисунок героя
        jest.spyOn(Math, 'random').mockReturnValue(0.1);
        // миссионер найден в обычном состоянии
        const withMissioner = reducer(
            previousState,
            applyPirateChanges({
                changes: [
                    {
                        id: '600',
                        type: Constants.pirateTypes.Missioner,
                        teamId: testTeamId,
                        position: { level: 0, x: 2, y: 3 },
                        isAlive: true,
                    },
                ],
                moves: [],
            }),
        );
        expect(withMissioner.pirates?.find((it) => it.id == '600')?.photo).toEqual('common_missioners/missioner_1.jpg');

        // на миссионера потратили ром - приходит только изменение состояния
        const fallen = reducer(
            withMissioner,
            applyPirateChanges({
                changes: [
                    {
                        id: '600',
                        type: Constants.pirateTypes.Missioner,
                        teamId: testTeamId,
                        position: { level: 0, x: 2, y: 3 },
                        isFallen: true,
                    },
                ],
                moves: [],
            }),
        );
        expect(fallen.pirates?.find((it) => it.id == '600')?.isFallen).toEqual(true);
        expect(fallen.pirates?.find((it) => it.id == '600')?.photo).toEqual('common_missioners/missioner_1_fallen.jpg');
        // имя и описание меняются на имя и описание спившегося миссионера
        expect(fallen.pirates?.find((it) => it.id == '600')?.name).toEqual(Constants.missionerFallenPhotos[0].name);
        expect(fallen.pirates?.find((it) => it.id == '600')?.description).toEqual(
            Constants.missionerFallenPhotos[0].description,
        );

        // спившийся миссионер ходит как обычный пират - фото и имя остаются
        const moved = reducer(
            fallen,
            applyPirateChanges({
                changes: [
                    {
                        id: '600',
                        type: Constants.pirateTypes.Missioner,
                        teamId: testTeamId,
                        position: { level: 0, x: 2, y: 2 },
                    },
                ],
                moves: [],
            }),
        );
        expect(moved.pirates?.find((it) => it.id == '600')?.position).toEqual({ level: 0, x: 2, y: 2 });
        expect(moved.pirates?.find((it) => it.id == '600')?.photo).toEqual('common_missioners/missioner_1_fallen.jpg');
        expect(moved.pirates?.find((it) => it.id == '600')?.name).toEqual(Constants.missionerFallenPhotos[0].name);
    });

    test('Пятница переходит на сторону врага', () => {
        const withFriday = reducer(
            previousState,
            applyPirateChanges({
                changes: [
                    {
                        id: '500',
                        type: Constants.pirateTypes.Friday,
                        teamId: testTeamId,
                        position: {
                            level: 0,
                            x: 2,
                            y: 4,
                        },
                        isAlive: true,
                    },
                ],
                moves: [],
            }),
        );

        const result = reducer(
            withFriday,
            applyPirateChanges({
                changes: [
                    {
                        id: '500',
                        type: Constants.pirateTypes.Friday,
                        teamId: 5,
                        position: {
                            level: 0,
                            x: 2,
                            y: 3,
                        },
                    },
                ],
                moves: [],
            }),
        );

        expect(result.pirates).toHaveLength(4);
        const friday = result.pirates?.find((it) => it.id == '500');
        expect(friday?.teamId).toEqual(5);
        expect(friday?.backgroundColor).toEqual('DarkRed');
        expect(friday?.position).toEqual({ level: 0, x: 2, y: 3 });

        expect(girlsMap.Map['3020'].girls).toEqual(
            expect.arrayContaining([expect.objectContaining({ id: '500', teamId: 5 })]),
        );
        expect(girlsMap.Map['4020'].girls).not.toEqual(
            expect.arrayContaining([expect.objectContaining({ id: '500', teamId: testTeamId })]),
        );
    });

    test('Открываем людоеда', () => {
        const result = reducer(
            previousState,
            applyPirateChanges({
                changes: [
                    {
                        id: '200',
                        type: Constants.pirateTypes.Usual,
                        teamId: 2,
                        position: {
                            level: 0,
                            x: 2,
                            y: 2,
                        },
                        isAlive: false,
                    },
                ],
                moves: [],
            }),
        );

        expect(result.pirates).toHaveLength(2);
        expect(result.highlight_x).toEqual(2);
        expect(result.highlight_y).toEqual(4);
        const level = result.fields[4][2].levels[0];
        expect(level.info).toEqual({
            level: 0,
            coins: 2,
            bigCoins: 0,
        });
        expect(level.pirates).toEqual({
            coins: 0,
            bigCoins: 0,
        });
        expect(hasFreeMoney(level)).toEqual(true);
        expect(level.features).toEqual([
            {
                photo: 'skull_light.png',
                backgroundColor: 'transparent',
            },
        ]);

        expect(girlsMap.Map).toEqual(
            expect.objectContaining({
                '20': { girls: [{ id: '100', teamId: 5, order: 0 }], level: 0, levelsCountInCell: 1 },
                '4020': { girls: [{ id: '300', teamId: testTeamId, order: 1 }], level: 0, levelsCountInCell: 1 },
            }),
        );
    });
});

describe('переключатель рома', () => {
    // пираты 200 и 400 на клетке земли, пират 300 на корабле
    const getInitialState = (includeMovesWithRum = false): GameState => {
        const pirates = getPirates([
            { id: '200', teamId: testTeamId, position: { level: 0, x: 2, y: 2 } },
            { id: '300', teamId: testTeamId, position: { level: 0, x: 2, y: 4 } },
            { id: '400', teamId: testTeamId, position: { level: 0, x: 2, y: 2 } },
        ]);
        let state = getState(pirates);
        state.includeMovesWithRum = includeMovesWithRum;
        state = reducer(state, initMap(getMapData));
        state = reducer(state, initTeams(twoTeamsData));
        state = reducer(
            state,
            applyPirateChanges({
                changes: pirates,
                moves: [],
            }),
        );
        return reducer(state, setCurrentHumanTeam());
    };

    const getMove = (
        moveNum: number,
        pirateId: string,
        to: { x: number; y: number; level?: number },
        flags: Partial<GameMove> = {},
    ): GameMove => ({
        moveNum,
        from: { pirateIds: [pirateId], level: 0, x: 2, y: 2 },
        to: { pirateIds: [], level: to.level ?? 0, x: to.x, y: to.y },
        withCoin: false,
        withBigCoin: false,
        withRumBottle: false,
        withRumOnMissioner: false,
        withRumOnFriday: false,
        withRespawn: false,
        withLighthouse: false,
        withQuakeFirst: false,
        withQuakeLast: false,
        withCannabis: false,
        withBuyTile: false,
        withAirplaneStay: false,
        isShipMoving: false,
        ...flags,
    });

    const getActivePirateId = (state: GameState): string | undefined =>
        state.teams.find((it) => it.id === testTeamId)?.activePirate;

    test('У активного пирата есть ходы без рома - переключатель выключен, видны только ходы без рома', () => {
        const result = reducer(
            getInitialState(),
            highlightHumanMoves({
                moves: [
                    getMove(1, '200', { x: 2, y: 3 }),
                    getMove(2, '200', { x: 1, y: 2 }, { withRumBottle: true }),
                    getMove(3, '200', { x: 3, y: 3 }, { withBuyTile: true }),
                ],
            }),
        );

        expect(getActivePirateId(result)).toEqual('200');
        expect(result.includeMovesWithRum).toBeFalsy();
        expect(result.fields[3][2].availableMoves).toHaveLength(1);
        expect(result.fields[2][1].availableMoves).toHaveLength(0);
        expect(result.fields[3][3].availableMoves).toHaveLength(0);
    });

    test('У активного пирата только ходы за бутылку - переключатель включён, видны только они', () => {
        const result = reducer(
            getInitialState(),
            highlightHumanMoves({
                moves: [
                    getMove(1, '200', { x: 1, y: 2 }, { withRumBottle: true }),
                    getMove(2, '200', { x: 2, y: 3 }, { withRumOnMissioner: true }),
                ],
            }),
        );

        expect(getActivePirateId(result)).toEqual('200');
        expect(result.includeMovesWithRum).toBeTruthy();
        expect(result.fields[2][1].availableMoves).toEqual([expect.objectContaining({ isRumBottle: true })]);
        expect(result.fields[3][2].availableMoves).toEqual([expect.objectContaining({ isRumOnMissioner: true })]);
    });

    test('Ром на Пятнице считается ходом за бутылку - виден только при включённом переключателе', () => {
        // в начале хода у активного пирата 200 есть ход без рома
        const initialState = reducer(
            getInitialState(),
            highlightHumanMoves({
                moves: [
                    getMove(1, '200', { x: 2, y: 3 }),
                    getMove(2, '200', { x: 3, y: 3 }, { withRumOnFriday: true }),
                ],
            }),
        );

        // переключатель выключен - виден только ход без рома
        expect(initialState.includeMovesWithRum).toBeFalsy();
        expect(initialState.fields[3][2].availableMoves).toEqual([expect.objectContaining({ isRumOnFriday: false })]);
        expect(initialState.fields[3][3].availableMoves).toHaveLength(0);

        // включаем режим рома вручную - виден только ход за бутылку
        const withRum = reducer(initialState, setIncludeMovesWithRum(true));

        expect(withRum.fields[3][2].availableMoves).toHaveLength(0);
        expect(withRum.fields[3][3].availableMoves).toEqual([expect.objectContaining({ isRumOnFriday: true })]);
    });

    test('У активного пирата только ром на Пятницу - переключатель включён, видны только они', () => {
        const result = reducer(
            getInitialState(),
            highlightHumanMoves({
                moves: [getMove(1, '200', { x: 2, y: 3 }, { withRumOnFriday: true })],
            }),
        );

        expect(result.includeMovesWithRum).toBeTruthy();
        expect(result.fields[3][2].availableMoves).toEqual([expect.objectContaining({ isRumOnFriday: true })]);
    });

    test('Ром на двух Пятницах на одной клетке - в подсказке два варианта, каждый со своей целью', () => {
        const result = reducer(
            getInitialState(),
            highlightHumanMoves({
                moves: [
                    getMove(1, '200', { x: 2, y: 3 }, { withRumOnFriday: true, targetPirateId: '500' }),
                    getMove(2, '200', { x: 2, y: 3 }, { withRumOnFriday: true, targetPirateId: '501' }),
                ],
            }),
        );

        // оба варианта попадают в подсказку на клетке целей, каждый ведёт на свой ход
        expect(result.includeMovesWithRum).toBeTruthy();
        expect(result.fields[3][2].availableMoves).toEqual([
            expect.objectContaining({ num: 1, isRumOnFriday: true, targetPirateId: '500', pirateId: '200' }),
            expect.objectContaining({ num: 2, isRumOnFriday: true, targetPirateId: '501', pirateId: '200' }),
        ]);
    });

    test('Признак гибели хода сервер даёт списком героев - клиент берёт его для активного пирата', () => {
        const result = reducer(
            getInitialState(),
            highlightHumanMoves({
                moves: [
                    getMove(1, '200', { x: 2, y: 3 }, { deathPirateIds: ['200', '300'] }),
                    getMove(2, '200', { x: 1, y: 2 }, { deathPirateIds: ['300'] }),
                    getMove(3, '200', { x: 0, y: 0 }),
                ],
            }),
        );

        // гибельный для активного пирата 200
        expect(result.fields[3][2].availableMoves).toEqual([expect.objectContaining({ num: 1, isDeath: true })]);
        // гибельный только для другого пирата и ход без признака
        expect(result.fields[2][1].availableMoves).toEqual([expect.objectContaining({ num: 2, isDeath: false })]);
        expect(result.fields[0][0].availableMoves).toEqual([expect.objectContaining({ num: 3, isDeath: false })]);
    });

    test('Покупка клетки за монету не считается ходом без рома', () => {
        const result = reducer(
            getInitialState(),
            highlightHumanMoves({
                moves: [
                    getMove(1, '200', { x: 1, y: 2 }, { withRumBottle: true }),
                    getMove(2, '200', { x: 3, y: 3 }, { withBuyTile: true }),
                ],
            }),
        );

        expect(result.includeMovesWithRum).toBeTruthy();
    });

    test('У активного пирата нет ходов - активным становится пират с ходами, переключатель по его ходам', () => {
        // активный пират 200, ходы есть только у пирата 300
        const initialState = reducer(getInitialState(), chooseHumanPirate({ pirate: '200' }));

        const withoutRum = reducer(initialState, highlightHumanMoves({ moves: [getMove(1, '300', { x: 2, y: 3 })] }));

        expect(getActivePirateId(withoutRum)).toEqual('300');
        expect(withoutRum.includeMovesWithRum).toBeFalsy();
        expect(withoutRum.fields[3][2].availableMoves).toHaveLength(1);

        const withRumOnly = reducer(
            initialState,
            highlightHumanMoves({ moves: [getMove(1, '300', { x: 2, y: 3 }, { withRumBottle: true })] }),
        );

        expect(getActivePirateId(withRumOnly)).toEqual('300');
        expect(withRumOnly.includeMovesWithRum).toBeTruthy();
        expect(withRumOnly.fields[3][2].availableMoves).toHaveLength(1);
    });

    test('У активного пирата только ходы за бутылку, у другого есть обычный ход - выбирается другой пират', () => {
        // активный пират 200, включён режим рома
        const withRumPirate = reducer(getInitialState(true), chooseHumanPirate({ pirate: '200' }));

        const result = reducer(
            withRumPirate,
            highlightHumanMoves({
                moves: [getMove(1, '200', { x: 1, y: 2 }, { withRumBottle: true }), getMove(2, '300', { x: 2, y: 3 })],
            }),
        );

        // обычные ходы остальных пиратов выбираются раньше ходов за бутылку активного
        expect(getActivePirateId(result)).toEqual('300');
        expect(result.includeMovesWithRum).toBeFalsy();
        expect(result.buyTileForCoin).toBeFalsy();
        expect(result.fields[3][2].availableMoves).toHaveLength(1);
        expect(result.fields[2][1].availableMoves).toHaveLength(0);
    });

    test('У активного пирата нет ходов - выбирается пират с обычным ходом, а не с ходом за бутылку', () => {
        // активный пират 200; в порядке сервера первым идёт ход за бутылку пирата 300, затем обычный ход пирата 400
        const initialState = reducer(getInitialState(), chooseHumanPirate({ pirate: '200' }));

        const result = reducer(
            initialState,
            highlightHumanMoves({
                moves: [getMove(1, '300', { x: 2, y: 3 }, { withRumBottle: true }), getMove(2, '400', { x: 1, y: 2 })],
            }),
        );

        expect(getActivePirateId(result)).toEqual('400');
        expect(result.includeMovesWithRum).toBeFalsy();
        expect(result.fields[3][2].availableMoves).toHaveLength(0);
        expect(result.fields[2][1].availableMoves).toHaveLength(1);
    });

    test('Обычные ходы в начале хода снимают переключатели рома и покупки клетки', () => {
        const moves = [getMove(1, '200', { x: 2, y: 3 })];

        // был включён режим рома
        const withRumPirate = reducer(getInitialState(true), chooseHumanPirate({ pirate: '200' }));
        const withRum = reducer(withRumPirate, highlightHumanMoves({ moves }));

        expect(withRum.includeMovesWithRum).toBeFalsy();
        expect(withRum.buyTileForCoin).toBeFalsy();
        expect(withRum.fields[3][2].availableMoves).toHaveLength(1);

        // был включён режим покупки клетки
        const withBuyMode = reducer(getInitialState(), setBuyTileForCoin(true));
        const withBuy = reducer(withBuyMode, chooseHumanPirate({ pirate: '200' }));

        const result = reducer(withBuy, highlightHumanMoves({ moves }));

        expect(result.includeMovesWithRum).toBeFalsy();
        expect(result.buyTileForCoin).toBeFalsy();
        expect(result.fields[3][2].availableMoves).toHaveLength(1);
    });

    test('Ходы за бутылку в начале хода включают переключатель рома и снимают переключатель покупки клетки', () => {
        // активный пират 200, включён режим покупки клетки
        const withPirate = reducer(getInitialState(), chooseHumanPirate({ pirate: '200' }));
        const initialState = reducer(withPirate, setBuyTileForCoin(true));

        const result = reducer(
            initialState,
            highlightHumanMoves({
                moves: [getMove(1, '200', { x: 1, y: 2 }, { withRumBottle: true })],
            }),
        );

        expect(result.includeMovesWithRum).toBeTruthy();
        expect(result.buyTileForCoin).toBeFalsy();
        expect(result.fields[2][1].availableMoves).toEqual([expect.objectContaining({ isRumBottle: true })]);
    });

    test('После начала хода переключатель и активный пират меняются только пользователем', () => {
        // в начале хода у активного пирата 200 есть ходы без рома
        const initialState = reducer(
            getInitialState(),
            highlightHumanMoves({
                moves: [getMove(1, '200', { x: 2, y: 3 }), getMove(2, '300', { x: 1, y: 2 }, { withRumBottle: true })],
            }),
        );

        expect(initialState.includeMovesWithRum).toBeFalsy();

        // выбираем пирата, у которого только ходы за бутылку: переключатель не пересчитывается
        const withRumPirate = reducer(initialState, chooseHumanPirate({ pirate: '300' }));

        expect(getActivePirateId(withRumPirate)).toEqual('300');
        expect(withRumPirate.includeMovesWithRum).toBeFalsy();
        expect(withRumPirate.fields[2][1].availableMoves).toHaveLength(0);

        // включаем режим рома вручную
        const withRum = reducer(withRumPirate, setIncludeMovesWithRum(true));

        expect(withRum.fields[2][1].availableMoves).toHaveLength(1);

        // повторная подсветка без нового списка ходов переключатель не пересчитывает
        const rehighlighted = reducer(withRum, highlightHumanMoves({}));

        expect(rehighlighted.includeMovesWithRum).toBeTruthy();
        expect(rehighlighted.fields[2][1].availableMoves).toHaveLength(1);

        // пират без ходов остаётся активным
        const withIdlePirate = reducer(initialState, chooseHumanPirate({ pirate: '400' }));

        expect(getActivePirateId(withIdlePirate)).toEqual('400');
        expect(withIdlePirate.fields[3][2].availableMoves).toHaveLength(0);
    });

    test('При выключенном автовыборе персонажа активный пират не переключается', () => {
        // у активного пирата 200 нет ходов, ходы есть только у пирата 300
        const initialState = reducer(getInitialState(), setPirateAutoChange(false));
        const idleState = reducer(initialState, chooseHumanPirate({ pirate: '200' }));

        const result = reducer(idleState, highlightHumanMoves({ moves: [getMove(1, '300', { x: 2, y: 3 })] }));

        expect(getActivePirateId(result)).toEqual('200');
        expect(result.fields[3][2].availableMoves).toHaveLength(0);
    });

    test('При выключенном автовыборе персонажа ходы остальных пиратов не выбираются', () => {
        // у активного пирата 200 только ходы за бутылку, у пирата 300 есть обычный ход
        const withoutAutoChange = reducer(getInitialState(), setPirateAutoChange(false));
        const initialState = reducer(withoutAutoChange, chooseHumanPirate({ pirate: '200' }));

        const result = reducer(
            initialState,
            highlightHumanMoves({
                moves: [getMove(1, '200', { x: 1, y: 2 }, { withRumBottle: true }), getMove(2, '300', { x: 2, y: 3 })],
            }),
        );

        expect(getActivePirateId(result)).toEqual('200');
        expect(result.includeMovesWithRum).toBeTruthy();
        expect(result.fields[2][1].availableMoves).toHaveLength(1);
        expect(result.fields[3][2].availableMoves).toHaveLength(0);
    });

    test('Пустой список ходов не меняет переключатель', () => {
        const result = reducer(getInitialState(true), highlightHumanMoves({ moves: [] }));

        expect(result.includeMovesWithRum).toBeTruthy();
    });

    test('Доступна только покупка клетки - переключатели не меняются', () => {
        // включён режим покупки клетки
        const initialState = reducer(getInitialState(), setBuyTileForCoin(true));

        const result = reducer(
            initialState,
            highlightHumanMoves({
                moves: [getMove(1, '200', { x: 3, y: 3 }, { withBuyTile: true })],
            }),
        );

        expect(result.includeMovesWithRum).toBeFalsy();
        expect(result.buyTileForCoin).toBeTruthy();
    });

    test('В ходы передаются уровень клетки и признак сдвига корабля', () => {
        const result = reducer(
            getInitialState(),
            highlightHumanMoves({
                moves: [
                    getMove(1, '200', { x: 2, y: 3, level: 2 }),
                    getMove(2, '200', { x: 2, y: 4 }, { isShipMoving: true }),
                ],
            }),
        );

        expect(result.fields[3][2].availableMoves).toEqual([
            expect.objectContaining({ level: 2, isShipMoving: false }),
        ]);
        expect(result.fields[4][2].availableMoves).toEqual([expect.objectContaining({ level: 0, isShipMoving: true })]);
    });
});

describe('применение хода из очереди анимации', () => {
    const gameId = 77;

    const getMove = (
        moveNum: number,
        pirateId: string,
        from: { x: number; y: number },
        to: { x: number; y: number },
    ): GameMove => ({
        moveNum,
        from: { pirateIds: [pirateId], level: 0, x: from.x, y: from.y },
        to: { pirateIds: [], level: 0, x: to.x, y: to.y },
        withCoin: false,
        withBigCoin: false,
        withRumBottle: false,
        withRumOnMissioner: false,
        withRumOnFriday: false,
        withRespawn: false,
        withLighthouse: false,
        withQuakeFirst: false,
        withQuakeLast: false,
        withCannabis: false,
        withBuyTile: false,
        withAirplaneStay: false,
        isShipMoving: false,
    });

    // ход моей команды: пират 200 переходит на клетку ниже, открывает её и получает ход дальше;
    // монеты команды после хода тратятся
    const getTurn = (stats: Partial<GameStat> = {}): GameTurnResponse => ({
        pirateChanges: [
            {
                id: '200',
                type: Constants.pirateTypes.Usual,
                teamId: testTeamId,
                position: { level: 0, x: 2, y: 3 },
            },
        ],
        changes: [
            {
                tileType: 'forest',
                rotate: 1,
                levels: [{ level: 0, coins: 0, bigCoins: 0 }],
                x: 2,
                y: 3,
            },
        ],
        moves: [getMove(1, '200', { x: 2, y: 3 }, { x: 2, y: 2 })],
        stats: {
            turnNumber: 2,
            currentTeamId: testTeamId,
            currentUserId: 2,
            isCurrentUsersMove: true,
            isGameOver: false,
            gameMessage: '',
            ...stats,
        },
        pirates: [],
        teamScores: [
            { teamId: 5, coins: 0, rumBottles: 0, wasteTime: 0 },
            { teamId: testTeamId, coins: 0, rumBottles: 0, wasteTime: 0 },
        ],
    });

    // загруженная партия gameId: пират 200 выбран активным, его ход на клетку ниже подсвечен,
    // у команды есть монета
    const getInitialState = (loaded = true): GameState => {
        const pirates = getPirates([
            { id: '100', teamId: 5, position: { level: 0, x: 2, y: 0 } },
            { id: '200', teamId: testTeamId, position: { level: 0, x: 2, y: 4 } },
            { id: '300', teamId: testTeamId, position: { level: 0, x: 2, y: 4 } },
        ]);

        let state = getState(pirates);
        state.gameSettings.gameId = loaded ? gameId : undefined;
        state.teamScores = [
            { teamId: 5, coins: 0, rumBottles: 0, wasteTime: 0 },
            { teamId: testTeamId, coins: 1, rumBottles: 0, wasteTime: 0 },
        ];
        state = reducer(state, initMap(getMapData));
        state = reducer(state, initTeams(twoTeamsData));
        state = reducer(
            state,
            applyPirateChanges({
                changes: pirates,
                moves: [],
            }),
        );
        state = reducer(state, setCurrentHumanTeam());
        return reducer(state, highlightHumanMoves({ moves: [getMove(0, '200', { x: 2, y: 4 }, { x: 2, y: 3 })] }));
    };

    test('Ход другой партии не меняет состояние', () => {
        const initialState = getInitialState();
        // пиратов чужой партии в текущем состоянии нет - на таком событии приложение падало
        const foreignTurn = getTurn({ turnNumber: 30, isCurrentUsersMove: false });
        foreignTurn.pirateChanges[0] = {
            id: '999',
            type: Constants.pirateTypes.Usual,
            teamId: 5,
            position: { level: 0, x: 2, y: 3 },
        };

        const result = reducer(initialState, applyTurnChanges({ gameId: gameId + 1, data: foreignTurn }));

        expect(result).toBe(initialState);
    });

    test('Ход текущей партии применяется целиком одним действием', () => {
        // включён режим покупки клетки за монету
        const initialState = reducer(getInitialState(), setBuyTileForCoin(true));

        const result = reducer(initialState, applyTurnChanges({ gameId, data: getTurn() }));

        // пират перешёл и остался активным
        const pirate = result.pirates?.find((it) => it.id == '200');
        expect(pirate?.position).toEqual({ level: 0, x: 2, y: 3 });
        expect(result.teams.find((it) => it.id == testTeamId)?.activePirate).toEqual('200');
        // статистика и очки
        expect(result.stat?.turnNumber).toEqual(2);
        expect(result.teamScores?.find((it) => it.teamId == testTeamId)?.coins).toEqual(0);
        // монет стало меньше - режим покупки выключился до подсветки, поэтому ход виден
        expect(result.buyTileForCoin).toBeFalsy();
        // клетка открыта
        expect(result.fields[3][2].tileType).toEqual('forest');
        expect(result.fields[3][2].rotate).toEqual(1);
        // прежняя подсветка снята, новый ход подсвечен
        expect(result.fields[3][2].availableMoves).toHaveLength(0);
        expect(result.fields[2][2].availableMoves).toEqual([expect.objectContaining({ num: 1 })]);
    });

    test('Конец игры: изменения применяются и подсветка снимается', () => {
        const result = reducer(getInitialState(), applyTurnChanges({ gameId, data: getTurn({ isGameOver: true }) }));

        // статистика применена до изменений на карте - открытая клетка затемнена
        expect(result.stat?.isGameOver).toBeTruthy();
        expect(result.fields[3][2].dark).toBeTruthy();
        expect(result.fields[3][2].availableMoves).toHaveLength(0);
        expect(result.fields[2][2].availableMoves).toHaveLength(0);
    });

    // состояние после редьюсера заморожено: код секретной карты задаём в его копии
    const getSecretMapState = (): GameState => {
        const state = getInitialState();
        return { ...state, gameSettings: { ...state.gameSettings, mapId: 'secret-77-1' } };
    };

    test('Конец игры: номер секретной карты заменяет её код', () => {
        const result = reducer(
            getSecretMapState(),
            applyTurnChanges({ gameId, data: { ...getTurn({ isGameOver: true }), mapId: 1731500548 } }),
        );

        expect(result.gameSettings.mapId).toBe(1731500548);
    });

    test('Пока партия не окончена, код секретной карты не меняется', () => {
        const result = reducer(getSecretMapState(), applyTurnChanges({ gameId, data: getTurn() }));

        expect(result.gameSettings.mapId).toBe('secret-77-1');
    });

    test('Пока партия не загружена, ход не применяется', () => {
        const initialState = getInitialState(false);

        const result = reducer(initialState, applyTurnChanges({ gameId, data: getTurn() }));

        expect(result).toBe(initialState);
    });
});

describe('загрузка партии', () => {
    // jest работает в node, а initGame подбирает размер клетки по размеру окна
    (global as unknown as { window: object }).window = { innerWidth: 800, innerHeight: 600 };

    const gameId = 77;

    // выбор картинок помнится по партии - каждая проверка начинает с чистого выбора
    beforeEach(() => pirateIdentities.init(undefined));
    afterEach(() => {
        jest.restoreAllMocks();
        delete (globalThis as unknown as { sessionStorage?: unknown }).sessionStorage;
        delete (globalThis as unknown as { localStorage?: unknown }).localStorage;
    });

    const getMove = (moveNum: number, to: { x: number; y: number }, flags: Partial<GameMove> = {}): GameMove => ({
        moveNum,
        from: { pirateIds: ['200'], level: 0, x: 2, y: 4 },
        to: { pirateIds: [], level: 0, x: to.x, y: to.y },
        withCoin: false,
        withBigCoin: false,
        withRumBottle: false,
        withRumOnMissioner: false,
        withRumOnFriday: false,
        withRespawn: false,
        withLighthouse: false,
        withQuakeFirst: false,
        withQuakeLast: false,
        withCannabis: false,
        withBuyTile: false,
        withAirplaneStay: false,
        isShipMoving: false,
        ...flags,
    });

    // загружаем партию как сага: initGame, статистика, пираты, подсветка ходов
    const loadGame = (previous: GameState, data: GameStartResponse): GameState => {
        let state = reducer(previous, initGame(data));
        state = reducer(state, applyStat(data));
        state = reducer(
            state,
            applyPirateChanges({
                moves: data.moves,
                changes: data.pirates,
            }),
        );
        return reducer(state, highlightHumanMoves({ moves: data.moves }));
    };

    // пользователь за командой testTeamId, его пират 200 может сходить на клетку ниже или купить клетку
    const getLoadData = (stats: Partial<GameStat> = {}): GameStartResponse => ({
        gameId,
        tilesPackName: 'extended',
        mapId: 1,
        map: getMapData,
        teams: twoTeamsData,
        pirates: getPirates([
            { id: '100', teamId: 5, position: { level: 0, x: 2, y: 0 } },
            { id: '200', teamId: testTeamId, position: { level: 0, x: 2, y: 4 } },
        ]),
        moves: [getMove(0, { x: 2, y: 3 }), getMove(1, { x: 1, y: 2 }, { withBuyTile: true })],
        stats: {
            turnNumber: 1,
            currentTeamId: testTeamId,
            currentUserId: 2,
            isCurrentUsersMove: true,
            isGameOver: false,
            gameMessage: '',
            ...stats,
        },
        teamScores: [
            { teamId: 5, coins: 0, rumBottles: 0, wasteTime: 0 },
            { teamId: testTeamId, coins: 1, rumBottles: 0, wasteTime: 0 },
        ],
    });

    test('Режим покупки клетки за монету не переносится из прошлой позиции', () => {
        const previous = getState(getPirates([{ id: '200', teamId: testTeamId, position: { level: 0, x: 2, y: 4 } }]));
        previous.buyTileForCoin = true;

        const result = loadGame(previous, getLoadData());

        expect(result.buyTileForCoin).toBeFalsy();
        // виден обычный ход, а не ход покупки
        expect(result.fields[3][2].availableMoves).toEqual([expect.objectContaining({ num: 0 })]);
        expect(result.fields[2][1].availableMoves).toHaveLength(0);
    });

    test('Текущей командой становится команда пользователя, даже если сейчас не его ход', () => {
        const previous = getState([]);
        // в прошлой партии пользователь был за другую команду
        previous.currentHumanTeamId = 5;

        const result = loadGame(
            previous,
            getLoadData({ currentTeamId: 5, currentUserId: 0, isCurrentUsersMove: false }),
        );

        expect(result.stat?.isCurrentUsersMove).toBeFalsy();
        expect(result.currentHumanTeamId).toEqual(testTeamId);
    });

    test('Код секретной карты показывается вместо номера до конца партии', () => {
        const previous = getState([]);
        previous.gameSettings.mapId = 'secret-77-1';

        const running = loadGame(previous, { ...getLoadData(), mapId: undefined, secretMapId: 'secret-77-2' });
        expect(running.gameSettings.mapId).toBe('secret-77-2');

        // оконченная партия загружается с номером карты
        const finished = loadGame(running, getLoadData({ isGameOver: true }));
        expect(finished.gameSettings.mapId).toBe(1);
    });

    test('При выключенном автовыборе персонажа после загрузки выбирается пират с ходами', () => {
        const previous = getState([]);
        previous.hasPirateAutoChange = false;

        const result = loadGame(previous, getLoadData());

        expect(result.teams.find((it) => it.id === testTeamId)?.activePirate).toEqual('200');
        expect(result.fields[3][2].availableMoves).toEqual([expect.objectContaining({ num: 0 })]);
    });

    // выбранные картинки: идентификатор пирата - картинка, имя и описание
    const identities = (state: GameState) =>
        state.pirates!.map((it) => ({ id: it.id, photo: it.photo, name: it.name, description: it.description }));

    // у пользователя два пирата: первый всегда получает первую картинку, второй - случайную
    const getTwoPiratesLoadData = (): GameStartResponse => ({
        ...getLoadData(),
        pirates: getPirates([
            { id: '200', teamId: testTeamId, position: { level: 0, x: 2, y: 4 } },
            { id: '201', teamId: testTeamId, position: { level: 0, x: 1, y: 4 } },
        ]),
    });

    // jest работает в node без sessionStorage - подставляем хранилище в памяти
    const fakeSessionStorage = () => {
        const items = new Map<string, string>();
        Object.defineProperty(globalThis, 'sessionStorage', {
            configurable: true,
            value: {
                getItem: (key: string) => items.get(key) ?? null,
                setItem: (key: string, value: string) => items.set(key, value),
            },
        });
    };

    test('При повторной загрузке той же партии картинки и имена пиратов остаются прежними', () => {
        const random = jest.spyOn(Math, 'random').mockReturnValue(0.5);
        const first = loadGame(getState([]), getTwoPiratesLoadData());
        // другой случайный выбор дал бы второму пирату другую картинку
        expect(first.pirates!.find((it) => it.id == '201')?.photoId).toEqual(4);
        random.mockReturnValue(0.99);

        const second = loadGame(getState([]), getTwoPiratesLoadData());

        expect(identities(second)).toEqual(identities(first));
    });

    test('Выбор картинок переживает обновление страницы', () => {
        fakeSessionStorage();
        const random = jest.spyOn(Math, 'random').mockReturnValue(0.5);
        const first = loadGame(getState([]), getTwoPiratesLoadData());
        // страница обновилась: память страницы пуста, выбор берётся из sessionStorage
        pirateIdentities.init(undefined);
        random.mockReturnValue(0.99);

        const second = loadGame(getState([]), getTwoPiratesLoadData());

        expect(identities(second)).toEqual(identities(first));
    });

    test('Старая запись из localStorage удаляется при записи в sessionStorage', () => {
        fakeSessionStorage();
        // от версии с localStorage осталась запись этой партии: второму пирату досталась шестая картинка
        const old = new Map<string, string>();
        old.set(
            'pirateIdentities',
            JSON.stringify({
                [gameId]: {
                    updatedAt: 1,
                    items: { '201': { type: 6, subtype: 0, origin: 0, imageGroupId: ImageGroupsIds.orcs } },
                },
            }),
        );
        const removeItem = jest.fn((key: string) => old.delete(key));
        Object.defineProperty(globalThis, 'localStorage', {
            configurable: true,
            value: { getItem: (key: string) => old.get(key) ?? null, removeItem },
        });
        jest.spyOn(Math, 'random').mockReturnValue(0.5);

        const loaded = loadGame(getState([]), getTwoPiratesLoadData());

        // старая запись не читается и не переносится: картинка выбирается заново
        expect(loaded.pirates!.find((it) => it.id == '201')?.photoId).toEqual(4);
        expect(removeItem).toHaveBeenCalledWith('pirateIdentities');
    });

    test('В другой партии картинки выбираются заново', () => {
        const random = jest.spyOn(Math, 'random').mockReturnValue(0.5);
        loadGame(getState([]), getTwoPiratesLoadData());
        random.mockReturnValue(0.99);

        const other = loadGame(getState([]), { ...getTwoPiratesLoadData(), gameId: gameId + 1 });

        expect(other.pirates!.find((it) => it.id == '201')?.photoId).toEqual(6);
    });

    test('Новый пират не занимает картинку, выбранную раньше другому пирату', () => {
        const random = jest.spyOn(Math, 'random').mockReturnValue(0.5);
        loadGame(getState([]), getLoadData());
        // в перезагруженной партии перед старым пиратом команды появился новый
        const data = getLoadData();
        data.pirates = getPirates([
            { id: '100', teamId: 5, position: { level: 0, x: 2, y: 0 } },
            { id: '201', teamId: testTeamId, position: { level: 0, x: 1, y: 4 } },
            { id: '200', teamId: testTeamId, position: { level: 0, x: 2, y: 4 } },
        ]);
        // без учёта занятых новый пират получил бы первую картинку
        random.mockReturnValue(0.99);

        const reloaded = loadGame(getState([]), data);

        // старому пирату остаётся его первая картинка, новый получает свободную
        expect(reloaded.pirates!.find((it) => it.id == '200')?.photoId).toEqual(1);
        expect(reloaded.pirates!.find((it) => it.id == '201')?.photoId).toEqual(6);
    });

    // герой в партии: картинку для него ещё не выбирали
    const getHero = (id: string, type: string, teamId: number): GamePirate => ({
        id,
        teamId,
        position: { level: 0, x: 2, y: 2 },
        photo: '',
        photoId: 0,
        type,
    });

    // у пользователя Пятница и найденный миссионер
    const getHeroesLoadData = (fridayTeamId = testTeamId): GameStartResponse => ({
        ...getLoadData(),
        pirates: [
            ...getLoadData().pirates,
            getHero('500', Constants.pirateTypes.Friday, fridayTeamId),
            getHero('600', Constants.pirateTypes.Missioner, testTeamId),
        ],
    });

    const photoOf = (state: GameState, id: string) => state.pirates?.find((it) => it.id == id)?.photo;

    // у героев два рисунка: случайное число от 0.5 выбирает второй, ниже - первый
    const secondPicture = () => jest.spyOn(Math, 'random').mockReturnValue(0.9);

    test('Рисунки героев те же после перезагрузки партии', () => {
        const random = secondPicture();
        const first = loadGame(getState([]), getHeroesLoadData());
        expect(photoOf(first, '500')).toEqual('commonfridays/friday_2.jpg');
        expect(photoOf(first, '600')).toEqual('common_missioners/missioner_2.jpg');
        random.mockReturnValue(0.1);

        const second = loadGame(getState([]), getHeroesLoadData());

        expect(identities(second)).toEqual(identities(first));
    });

    test('Смена набора картинок команды не меняет рисунок героя', () => {
        const random = secondPicture();
        const loaded = loadGame(getState([]), getHeroesLoadData());
        expect(photoOf(loaded, '600')).toEqual('common_missioners/missioner_2.jpg');
        random.mockReturnValue(0.1);

        const result = reducer(
            loaded,
            changeTeamImageGroup({ teamId: testTeamId, imageGroupId: ImageGroupsIds.anime }),
        );

        expect(photoOf(result, '500')).toEqual('commonfridays/friday_2.jpg');
        expect(photoOf(result, '600')).toEqual('common_missioners/missioner_2.jpg');
    });

    test('Пятница, перешедшая на сторону врага, после перезагрузки партии с прежним рисунком', () => {
        const random = secondPicture();
        loadGame(getState([]), getHeroesLoadData());
        // у новой команды Пятницы другой набор картинок, теперь выпал бы первый рисунок
        random.mockReturnValue(0.1);

        const reloaded = loadGame(getState([]), getHeroesLoadData(5));

        expect(photoOf(reloaded, '500')).toEqual('commonfridays/friday_2.jpg');
    });

    test('Спившийся миссионер получает тот же рисунок с бутылкой рома', () => {
        const random = secondPicture();
        const loaded = loadGame(getState([]), getHeroesLoadData());
        expect(photoOf(loaded, '600')).toEqual('common_missioners/missioner_2.jpg');
        // на миссионера потратили ром - приходит только изменение состояния; теперь выпал бы первый рисунок
        random.mockReturnValue(0.1);

        const fallen = reducer(
            loaded,
            applyPirateChanges({
                changes: [
                    {
                        id: '600',
                        type: Constants.pirateTypes.Missioner,
                        teamId: testTeamId,
                        position: { level: 0, x: 2, y: 2 },
                        isFallen: true,
                    },
                ],
                moves: [],
            }),
        );

        expect(photoOf(fallen, '600')).toEqual('common_missioners/missioner_2_fallen.jpg');
        expect(fallen.pirates?.find((it) => it.id == '600')?.name).toEqual(Constants.missionerFallenPhotos[1].name);
    });
});

describe('рисунки клеток', () => {
    const gameId = 77;

    // карта 5x5, где все клетки пустые
    const emptyMap: GameMapResponse = {
        ...getMapData,
        changes: getMapData.changes.map((it) => ({ ...it, tileType: 'empty' })),
    };

    const imagesOf = (state: GameState): (string | undefined)[][] =>
        state.fields.map((row) => row.map((it) => it.image));

    // состояние партии с заданным номером
    const getGameState = (id: number): GameState => {
        const state = getState([]);
        state.gameSettings.gameId = id;
        return state;
    };

    test('При повторной загрузке той же партии рисунки пустых клеток те же', () => {
        const random = jest.spyOn(Math, 'random');

        const first = reducer(getGameState(gameId), initMap(emptyMap));
        const second = reducer(getGameState(gameId), initMap(emptyMap));

        expect(imagesOf(second)).toEqual(imagesOf(first));
        expect(random).not.toHaveBeenCalled();

        random.mockRestore();
    });

    test('В другой партии рисунки другие', () => {
        const first = reducer(getGameState(gameId), initMap(emptyMap));

        const other = reducer(getGameState(gameId + 1), initMap(emptyMap));

        expect(imagesOf(other)).not.toEqual(imagesOf(first));
    });

    test('Клетка, открытая по ходу игры, получает тот же рисунок, что и при загрузке партии', () => {
        const previous = reducer(getGameState(gameId), initMap(getMapData));

        const opened = reducer(
            previous,
            applyChanges([{ tileType: 'empty', rotate: 0, levels: [{ level: 0, coins: 0, bigCoins: 0 }], x: 2, y: 3 }]),
        );
        const loaded = reducer(previous, initMap(emptyMap));

        expect(opened.fields[3][2].image).toEqual(loaded.fields[3][2].image);
    });

    test('При том же рисунке поворот клетки обновляется: разлом меняет местами две пустые клетки', () => {
        // карта, где клетка (2, 3) пустая и повёрнута на 90°
        const map: GameMapResponse = {
            ...emptyMap,
            changes: emptyMap.changes.map((it) => (it.x == 2 && it.y == 3 ? { ...it, rotate: 1 } : it)),
        };
        const previous = reducer(getGameState(gameId), initMap(map));

        // на месте клетки - другая пустая клетка: рисунок зависит от координат и тот же, поворот другой
        const swapped = reducer(
            previous,
            applyChanges([{ tileType: 'empty', rotate: 3, levels: [{ level: 0, coins: 0, bigCoins: 0 }], x: 2, y: 3 }]),
        );

        expect(swapped.fields[3][2].image).toEqual(previous.fields[3][2].image);
        expect(swapped.fields[3][2].rotate).toEqual(3);
    });

    test('При смене оформления вариант рисунка тот же, меняется только папка оформления', () => {
        const state = reducer(getGameState(gameId), initMap(emptyMap));

        const switched = reducer(
            { ...state, userSettings: { ...state.userSettings, imagesPackName: ImagesPacksIds.space } },
            refreshMap(),
        );

        expect(imagesOf(switched)).toEqual(
            imagesOf(state).map((row) =>
                row.map((it) => it!.replace('/fields/', '/fields_space/').replace('.jpg', '.png')),
            ),
        );
    });
});

describe('селекторы', () => {
    // селекторы слайса принимают корневой state и сами достают из него состояние слайса
    // пираты 200 и 300 - нашей команды, 100 - соперника
    const pirates = getPirates([
        { id: '100', teamId: 5, position: { level: 0, x: 2, y: 0 } },
        { id: '200', teamId: testTeamId, position: { level: 0, x: 2, y: 2 } },
        { id: '300', teamId: testTeamId, position: { level: 0, x: 2, y: 4 } },
    ]);

    // команды girls и boys, у команды boys есть очки
    const getRootState = (): { game: GameState } => ({
        game: {
            ...reducer(getState(pirates), initTeams(twoTeamsData)),
            teamScores: [
                { teamId: 5, coins: 1, rumBottles: 2, wasteTime: 3 },
                { teamId: testTeamId, coins: 4, rumBottles: 5, wasteTime: 6 },
            ],
        },
    });

    // то же состояние, но массив пиратов новый, и пират pirateId в нём заменён на изменённую копию
    const withChangedPirate = (
        rootState: { game: GameState },
        pirateId: string,
        changes: Partial<GamePirate>,
    ): { game: GameState } => ({
        game: {
            ...rootState.game,
            pirates: rootState.game.pirates?.map((it) => (it.id === pirateId ? { ...it, ...changes } : it)),
        },
    });

    describe('пираты текущей команды', () => {
        test('Возвращает пиратов команды пользователя', () => {
            expect(getCurrentPlayerPirates(getRootState())?.map((it) => it.id)).toEqual(['200', '300']);
        });

        test('Одному состоянию соответствует один и тот же массив', () => {
            const rootState = getRootState();

            expect(getCurrentPlayerPirates(rootState)).toBe(getCurrentPlayerPirates(rootState));
        });

        test('Изменение другой части состояния не меняет массив', () => {
            const rootState = getRootState();
            const selected = getCurrentPlayerPirates(rootState);

            const withOtherSetting = { game: { ...rootState.game, hasPirateAutoChange: false } };

            expect(getCurrentPlayerPirates(withOtherSetting)).toBe(selected);
        });

        test('После хода соперника массив тот же', () => {
            const rootState = getRootState();
            const selected = getCurrentPlayerPirates(rootState);

            const enemyMoved = withChangedPirate(rootState, '100', { position: { level: 0, x: 3, y: 0 } });

            expect(getCurrentPlayerPirates(enemyMoved)).toBe(selected);
        });

        test('Когда наш пират изменился, приходит новый массив с изменённым пиратом', () => {
            const rootState = getRootState();
            const before = getCurrentPlayerPirates(rootState);

            // наш пират взял монету
            const after = getCurrentPlayerPirates(withChangedPirate(rootState, '200', { withCoin: true }));

            expect(after).not.toBe(before);
            expect(after?.find((it) => it.id === '200')?.withCoin).toBe(true);
        });
    });

    describe('очки команд', () => {
        test('Очки дополняются данными команды', () => {
            expect(getTeamScores(getRootState())).toEqual([
                expect.objectContaining({ teamId: 5, name: 'girls', coins: 1, bottles: 2, wasteTime: 3 }),
                expect.objectContaining({ teamId: testTeamId, name: 'boys', coins: 4, bottles: 5, wasteTime: 6 }),
            ]);
        });

        test('Одному состоянию соответствует один и тот же массив', () => {
            const rootState = getRootState();

            expect(getTeamScores(rootState)).toBe(getTeamScores(rootState));
        });

        test('Новые очки дают новый массив', () => {
            const rootState = getRootState();
            const before = getTeamScores(rootState);

            const withNewScores = {
                game: {
                    ...rootState.game,
                    teamScores: [
                        { teamId: 5, coins: 1, rumBottles: 2, wasteTime: 3 },
                        { teamId: testTeamId, coins: 7, rumBottles: 5, wasteTime: 6 },
                    ],
                },
            };
            const after = getTeamScores(withNewScores);

            expect(after).not.toBe(before);
            expect(after?.[1]).toEqual(expect.objectContaining({ coins: 7 }));
        });
    });
});
