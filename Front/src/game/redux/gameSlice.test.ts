import { girlsMap, hasFreeMoney } from '../logic/gameLogic';
import { GameState, TeamState } from '../types';
import { GameTeamResponse } from '../types/gameSaga';
import reducer, {
    applyChanges,
    applyPirateChanges,
    chooseHumanPirate,
    highlightHumanMoves,
    initMap,
    initMySettings,
    initPhotos,
    initPiratePositions,
    initSizes,
    initTeams,
    refreshTeamColors,
    removeHumanMoves,
    setCurrentHumanTeam,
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
                        withRespawn: false,
                        withLighthouse: false,
                        withQuakeFirst: false,
                        withQuakeLast: false,
                        withCannabis: false,
                        withBuyTile: false,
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
                        withRespawn: false,
                        withLighthouse: false,
                        withQuakeFirst: false,
                        withQuakeLast: false,
                        withCannabis: false,
                        withBuyTile: false,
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
                        withRespawn: false,
                        withLighthouse: false,
                        withQuakeFirst: false,
                        withQuakeLast: false,
                        withCannabis: false,
                        withBuyTile: false,
                    },
                    {
                        moveNum: 2,
                        from: { pirateIds: ['200'], level: 0, x: 2, y: 4 },
                        to: { pirateIds: ['200'], level: 0, x: 2, y: 2 },
                        withCoin: false,
                        withBigCoin: false,
                        withRumBottle: false,
                        withRumOnMissioner: false,
                        withRespawn: false,
                        withLighthouse: false,
                        withQuakeFirst: false,
                        withQuakeLast: false,
                        withCannabis: false,
                        withBuyTile: false,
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
        expect(friday?.name).toEqual('Крысобелка');
        expect(friday?.backgroundColor).toEqual('DarkBlue');
        expect(friday?.position).toEqual({ level: 0, x: 2, y: 3 });
    });

    test('Находим миссионера', () => {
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
        expect(missioner?.name).toEqual('Жёлудь защитник');
        expect(missioner?.backgroundColor).toEqual('DarkBlue');
        expect(missioner?.position).toEqual({ level: 0, x: 2, y: 3 });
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
