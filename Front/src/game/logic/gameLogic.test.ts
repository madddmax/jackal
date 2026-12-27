import { TooltipTypes } from '../constants';
import {
    constructGameLevel,
    getCellActions,
    getCellImage,
    getCellRotate,
    getLevelNumeral,
    getMoveVariantImage,
    getRumActionImage,
    getRumTarget,
    getRumTargetsCount,
    isReturnMove,
} from '../logic/gameLogic';
import reducer, {
    applyChanges,
    applyPirateChanges,
    chooseHumanPirate,
    highlightHumanMoves,
    initMap,
    initPiratePositions,
    initTeams,
    setCurrentHumanTeam,
} from '../redux/gameSlice';
import { getMapData } from '../redux/mapDataForTests';
import { AvailableMove, BrowserStorage, FieldState, GameState } from '../types';
import { GameTeamResponse } from '../types/gameSaga';
import { CalcTooltipType } from './components/calcTooltipType';
import { InitPirate, InitPirateDto } from './components/initPirate';
import { pirateIdentities } from './components/pirateIdentities';
import { Constants, ImageGroupsIds, ImagesPacksIds } from '/app/constants';
import { PlayerTypes } from '/common/constants';

const testTeamId = 12;

const twoTeamsData: GameTeamResponse[] = [
    {
        id: 1,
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
        name: 'boys',
        coins: 0,
        userId: 2,
        isHuman: true,
        isCurrentUser: true,
        ship: {
            x: 5,
            y: 10,
        },
    },
];

const testPirates: GamePirate[] = [
    {
        id: '100',
        teamId: testTeamId,
        position: {
            level: 0,
            x: 2,
            y: 0,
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

// ход активного пирата на клетку без промежуточных клеток
const getAvailableMove = (num: number, flags: Partial<AvailableMove> = {}): AvailableMove => ({
    num,
    isRespawn: false,
    isQuakeBegin: false,
    isQuakeEnd: false,
    isLighthouse: false,
    pirateId: '100',
    level: 0,
    isShipMoving: false,
    ...flags,
});

// копия карты с очищенными ходами
const getFieldsWithoutMoves = (state: GameState): FieldState[][] =>
    state.fields.map((row) => row.map((cell) => ({ ...cell, availableMoves: [] })));

// пират 100 на клетке-вертушке (2, 0) - гора с 5 уровнями - на заданном уровне, на его клетке - заданные ходы
const buildSpinningState = (state: GameState, level: number, moves: AvailableMove[]): GameState => {
    const withMount = reducer(
        state,
        applyChanges([
            {
                tileType: 'mount',
                rotate: 0,
                levels: [0, 1, 2, 3, 4].map((level) => ({ level, coins: 0, bigCoins: 0 })),
                x: 2,
                y: 0,
            },
        ]),
    );
    const withPirate = reducer(
        withMount,
        applyPirateChanges({
            changes: [{ id: '100', type: state.pirates![0].type, teamId: testTeamId, position: { level, x: 2, y: 0 } }],
            moves: [],
        }),
    );
    const fields = getFieldsWithoutMoves(withPirate);
    fields[0][2].availableMoves = moves;
    return { ...withPirate, fields };
};

describe('варианты хода в подсказке выбора', () => {
    test('Номер уровня вертушки обратный внутреннему: вход на гору - I, уровень перед выходом - V', () => {
        // гора - 5 уровней, внутренний уровень - сколько ходов осталось до выхода
        expect(getLevelNumeral(5, 4)).toEqual('I');
        expect(getLevelNumeral(5, 3)).toEqual('II');
        expect(getLevelNumeral(5, 0)).toEqual('V');

        // лес - 2 уровня
        expect(getLevelNumeral(2, 1)).toEqual('I');
        expect(getLevelNumeral(2, 0)).toEqual('II');
    });

    test('Возврат - ход на ту же клетку, кроме спуска на уровень ниже на вертушке', () => {
        const spinning: FieldState = {
            tileType: 'mount',
            levels: [0, 1, 2, 3, 4].map((level) => constructGameLevel({ level, coins: 0, bigCoins: 0 })),
            availableMoves: [],
        };
        const pirate: GamePirate = { ...testPirates[0], position: { level: 2, x: 2, y: 0 } };

        // спуск на уровень ниже - обычный ход
        expect(isReturnMove(spinning, pirate, getAvailableMove(1, { level: 1 }))).toBe(false);
        // выход по крокодилу или за бутылку - с возвратом на верхний уровень
        expect(isReturnMove(spinning, pirate, getAvailableMove(2, { level: 4 }))).toBe(true);

        // на нижнем уровне вертушки спуска нет - возврат на верхний уровень
        const atBottom: GamePirate = { ...pirate, position: { level: 0, x: 2, y: 0 } };
        expect(isReturnMove(spinning, atBottom, getAvailableMove(1, { level: 4 }))).toBe(true);

        // на одноуровневой клетке любой ход на ту же клетку - возврат
        const ground: FieldState = {
            tileType: 'ground',
            levels: [constructGameLevel({ level: 0, coins: 0, bigCoins: 0 })],
            availableMoves: [],
        };
        expect(isReturnMove(ground, atBottom, getAvailableMove(1))).toBe(true);
    });

    test('Значок прыжка - только для хода в воду, остальные ходы показываются клеткой, через которую проходят', () => {
        const getField = (tileType: string, image: string): FieldState => ({
            tileType,
            image,
            levels: [],
            availableMoves: [],
        });
        const spinning = getField('mount', 'mount.png');
        const crocodile = getField('croc', 'croc.png');
        const water = getField('water', 'water.png');
        const ship = getField('water', 'ship_1.png');

        // прямой ход Пятницы на вертушке - картинка самой вертушки
        expect(getMoveVariantImage(spinning, getAvailableMove(1, { level: 3 }), spinning)).toEqual('mount.png');

        // ход через промежуточную клетку - её картинка
        expect(getMoveVariantImage(spinning, getAvailableMove(2), crocodile)).toEqual('croc.png');

        // прыжок в воду без сдвига корабля - значок прыжка
        expect(getMoveVariantImage(water, getAvailableMove(3), spinning)).toBeUndefined();

        // сдвиг корабля - картинка корабля
        expect(getMoveVariantImage(water, getAvailableMove(4, { isShipMoving: true }), ship)).toEqual('ship_1.png');
    });

    test('Ром на Миссионере и на Пятнице - ром в подарок, выход за бутылку - клетка-цель, покупка клетки - договор, обычный ход - след', () => {
        const field: FieldState = { tileType: 'empty', image: 'empty.png', levels: [], availableMoves: [] };

        expect(getRumActionImage(field, getAvailableMove(1, { isRumOnMissioner: true }))).toEqual(
            '/pictures/rum_gift.png',
        );
        expect(getRumActionImage(field, getAvailableMove(2, { isRumOnFriday: true }))).toEqual(
            '/pictures/rum_gift.png',
        );
        expect(getRumActionImage(field, getAvailableMove(3, { isRumBottle: true }))).toEqual('empty.png');
        expect(getRumActionImage(field, getAvailableMove(4, { isBuyTile: true }))).toEqual('/pictures/land_sale.png');
        expect(getRumActionImage(field, getAvailableMove(5))).toBeUndefined();
    });

    test('Цель рома находится по идентификатору из хода, пока героя нет в состоянии - цель не найдена', () => {
        const friday: GamePirate = {
            id: '500',
            teamId: testTeamId,
            photo: 'commonfridays/friday_2.jpg',
            photoId: 2,
            name: 'Пятница Белка',
            type: Constants.pirateTypes.Friday,
            position: { level: 0, x: 2, y: 3 },
        };
        const state = getState([...testPirates, friday]);

        // цель находится по идентификатору из хода
        const rumMove = getAvailableMove(2, { isRumOnFriday: true, targetPirateId: '500' });
        expect(getRumTarget(state, rumMove)).toEqual(friday);

        // цель не найдена или ход без цели
        expect(
            getRumTarget(state, getAvailableMove(3, { isRumOnFriday: true, targetPirateId: '999' })),
        ).toBeUndefined();
        expect(getRumTarget(state, getAvailableMove(4, { isRumOnFriday: true }))).toBeUndefined();
    });

    test('Число целей рома на клетке - число разных героев, а не число ходов', () => {
        // целей рома нет
        expect(getRumTargetsCount([getAvailableMove(1), getAvailableMove(2, { isRumBottle: true })])).toEqual(0);

        // одна цель - на клетке нет выбора
        expect(getRumTargetsCount([getAvailableMove(1, { isRumOnMissioner: true, targetPirateId: '600' })])).toEqual(1);

        // несколько ходов на одну цель - по-прежнему одна цель
        expect(
            getRumTargetsCount([
                getAvailableMove(1, { isRumOnMissioner: true, targetPirateId: '600' }),
                getAvailableMove(2, { isRumOnMissioner: true, targetPirateId: '600' }),
            ]),
        ).toEqual(1);

        // миссионер и Пятница на одной клетке - нужно выбирать
        expect(
            getRumTargetsCount([
                getAvailableMove(1, { isRumOnMissioner: true, targetPirateId: '600' }),
                getAvailableMove(2, { isRumOnFriday: true, targetPirateId: '500' }),
                getAvailableMove(3, { isRumBottle: true }),
            ]),
        ).toEqual(2);
    });
});

describe('getCellImage tests', () => {
    // клетка с монетами: image - обычная картинка клетки, initial - исходные монеты (без них - ответ старого сервера)
    const getCoinField = (initial?: { coins: number; bigCoins: number }): FieldState => ({
        tileType: 'chest',
        image: '/fields/chest.png',
        ...(initial ? { initialCoins: initial.coins, initialBigCoins: initial.bigCoins } : {}),
        levels: [constructGameLevel({ level: 0, coins: 0, bigCoins: 0 })],
        availableMoves: [],
    });
    const getSettings = (
        showInitialCoinCells: boolean,
        imagesPackName: ImagesPacksIds = ImagesPacksIds.classic,
    ): BrowserStorage => ({
        ...getState([]).userSettings,
        showInitialCoinCells,
        imagesPackName,
    });

    test('Настройка выключена - обычная картинка клетки', () => {
        expect(getCellImage(getCoinField({ coins: 3, bigCoins: 0 }), getSettings(false))).toEqual('/fields/chest.png');
        expect(getCellImage(getCoinField({ coins: 0, bigCoins: 1 }), getSettings(false))).toEqual('/fields/chest.png');
    });

    test('Исходная клетка монет - сундук с числом лежавших монет, большая монета - сокровище', () => {
        const settings = getSettings(true);
        expect(getCellImage(getCoinField({ coins: 1, bigCoins: 0 }), settings)).toEqual('/fields/chest1.png');
        expect(getCellImage(getCoinField({ coins: 3, bigCoins: 0 }), settings)).toEqual('/fields/chest3.png');
        expect(getCellImage(getCoinField({ coins: 5, bigCoins: 0 }), settings)).toEqual('/fields/chest5.png');
        expect(getCellImage(getCoinField({ coins: 0, bigCoins: 1 }), settings)).toEqual('/fields/treasure.png');
    });

    test('Исходная клетка монет берётся из выбранного оформления карты', () => {
        expect(getCellImage(getCoinField({ coins: 3, bigCoins: 0 }), getSettings(true, ImagesPacksIds.space))).toEqual(
            '/fields_space/chest3.png',
        );
        expect(
            getCellImage(getCoinField({ coins: 0, bigCoins: 1 }), getSettings(true, ImagesPacksIds.black_and_white)),
        ).toEqual('/fields_black_and_white/treasure.png');
    });

    test('Клетка без исходных монет, закрытая клетка, ответ старого сервера и число вне сундуков - обычная картинка', () => {
        const settings = getSettings(true);
        const empty: FieldState = { tileType: 'empty', image: '/fields/empty_2.png', levels: [], availableMoves: [] };
        const closed: FieldState = { tileType: 'back', image: '/fields/back.png', levels: [], availableMoves: [] };

        // пустая и закрытая клетки - исходных монет нет
        expect(getCellImage(empty, settings)).toEqual('/fields/empty_2.png');
        expect(getCellImage(closed, settings)).toEqual('/fields/back.png');

        // исходные монеты не пришли
        expect(getCellImage(getCoinField(), settings)).toEqual('/fields/chest.png');

        // сундуки есть только на 1-5 монет
        expect(getCellImage(getCoinField({ coins: 6, bigCoins: 0 }), settings)).toEqual('/fields/chest.png');
    });
});

describe('CalcTooltipType tests', () => {
    let defaultState: GameState;

    beforeAll(() => {
        defaultState = getState(testPirates);
        defaultState = reducer(defaultState, initMap(getMapData));
        defaultState = reducer(defaultState, initTeams(twoTeamsData));
        defaultState = reducer(defaultState, initPiratePositions());
        defaultState = reducer(defaultState, setCurrentHumanTeam());
        defaultState = reducer(
            defaultState,
            highlightHumanMoves({
                moves: [
                    {
                        moveNum: 1,
                        from: { pirateIds: ['100'], level: 0, x: 2, y: 0 },
                        to: { pirateIds: ['100'], level: 0, x: 2, y: 0 },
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
                    {
                        moveNum: 2,
                        from: { pirateIds: ['100'], level: 0, x: 2, y: 0 },
                        to: { pirateIds: ['100'], level: 0, x: 2, y: 3 },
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
                    {
                        moveNum: 3,
                        from: { pirateIds: ['100'], level: 0, x: 2, y: 0 },
                        to: { pirateIds: ['100'], level: 0, x: 3, y: 3 },
                        withCoin: false,
                        withBigCoin: false,
                        withRumBottle: false,
                        withRumOnMissioner: false,
                        withRumOnFriday: false,
                        withRespawn: false,
                        withLighthouse: false,
                        withQuakeFirst: true,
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

    test('Пропускаем ход', () => {
        const row = 0;
        const col = 2;
        const result = CalcTooltipType({
            row,
            col,
            field: defaultState.fields[row][col],
            state: defaultState,
        });
        expect(result).toEqual(TooltipTypes.SkipMove);
    });

    test('Прыгаем в воду', () => {
        const newState = reducer(
            defaultState,
            applyPirateChanges({
                changes: [
                    {
                        id: '100',
                        type: Constants.pirateTypes.Usual,
                        teamId: testTeamId,
                        position: { level: 0, x: 2, y: 2 },
                    },
                ],
                moves: [],
            }),
        );

        let row = 4;
        let col = 2;
        const result = CalcTooltipType({
            row,
            col,
            field: newState.fields[row][col],
            state: newState,
        });
        expect(result).toEqual(TooltipTypes.Seajump);
    });

    test('Прыгаем на пушку', () => {
        let row = 3;
        let col = 2;
        const result = CalcTooltipType({
            row,
            col,
            field: defaultState.fields[row][col],
            state: defaultState,
        });
        expect(result).toEqual(TooltipTypes.Seajump);
    });

    test('Разыгрываем пушку при разломе', () => {
        let row = 3;
        let col = 3;
        const result = CalcTooltipType({
            row,
            col,
            field: defaultState.fields[row][col],
            state: defaultState,
        });
        expect(result).toEqual(TooltipTypes.NoTooltip);
    });

    test('Выбираем между сдвигом корабля и нырком в воду', () => {
        // на клетке воды рядом с кораблём два хода на одни и те же координаты
        const fields = getFieldsWithoutMoves(defaultState);
        fields[1][2].availableMoves = [getAvailableMove(1, { isShipMoving: true }), getAvailableMove(2)];
        const newState = { ...defaultState, fields };

        const result = CalcTooltipType({ row: 1, col: 2, field: newState.fields[1][2], state: newState });
        expect(result).toEqual(TooltipTypes.SomeFields);
    });

    // пират на клетке-вертушке (гора, 5 уровней) на заданном уровне, на его клетке - заданные ходы
    const getSpinningState = (level: number, moves: AvailableMove[]): GameState =>
        buildSpinningState(defaultState, level, moves);

    test('Выход за бутылку с вертушки через крокодила - возврат на ту же клетку подтверждается', () => {
        // пират с бутылкой рома на горе, рядом крокодил: единственный ход за бутылку
        // тратит ром и возвращает пирата на верхний уровень той же клетки
        const newState = getSpinningState(2, [getAvailableMove(1, { isRumBottle: true, level: 4 })]);

        const result = CalcTooltipType({ row: 0, col: 2, field: newState.fields[0][2], state: newState });
        expect(result).toEqual(TooltipTypes.SkipMove);

        // ход по уровням вертушки показываем её картинкой с номером уровня
        expect(getCellActions(newState, 0, 2, newState.fields[0][2], false)).toEqual([
            expect.objectContaining({
                move: expect.objectContaining({ num: 1 }),
                className: undefined,
                img: newState.fields[0][2].image,
                levelName: 'I',
            }),
        ]);
    });

    test('Спуск на уровень ниже на вертушке не подтверждается', () => {
        // обычный ход по вертушке - на уровень ниже
        const newState = getSpinningState(2, [getAvailableMove(1, { level: 1 })]);

        const result = CalcTooltipType({ row: 0, col: 2, field: newState.fields[0][2], state: newState });
        expect(result).toEqual(TooltipTypes.NoTooltip);
    });

    test('Спуск и возврат на вертушке - предлагаем выбор, оба хода - картинкой вертушки с уровнем', () => {
        // Пятница на вертушке у крокодила: два хода на ту же клетку -
        // на уровень ниже и с возвратом на верхний уровень
        const newState = getSpinningState(2, [getAvailableMove(1, { level: 1 }), getAvailableMove(2, { level: 4 })]);

        const result = CalcTooltipType({ row: 0, col: 2, field: newState.fields[0][2], state: newState });
        expect(result).toEqual(TooltipTypes.SkipMove);

        const actions = getCellActions(newState, 0, 2, newState.fields[0][2], false);
        expect(actions.map((it) => [it.move.num, it.className, it.img, it.levelName])).toEqual([
            [1, undefined, newState.fields[0][2].image, 'IV'],
            [2, undefined, newState.fields[0][2].image, 'I'],
        ]);
    });

    test('Одинаковые варианты хода не предлагают выбор', () => {
        const fields = getFieldsWithoutMoves(defaultState);
        fields[2][2].availableMoves = [getAvailableMove(1), getAvailableMove(2)];
        const newState = { ...defaultState, fields };

        const result = CalcTooltipType({ row: 2, col: 2, field: newState.fields[2][2], state: newState });
        expect(result).toEqual(TooltipTypes.NoTooltip);
    });

    test('Использование рома на миссионере всегда подтверждается выбором', () => {
        // на клетке-цели единственный ход - использование рома на миссионере
        const fields = getFieldsWithoutMoves(defaultState);
        fields[2][2].availableMoves = [getAvailableMove(1, { isRumOnMissioner: true })];
        const newState = { ...defaultState, fields };

        const targetResult = CalcTooltipType({ row: 2, col: 2, field: newState.fields[2][2], state: newState });
        expect(targetResult).toEqual(TooltipTypes.RumActions);

        // миссионер на одной клетке с пиратом
        fields[0][2].availableMoves = [getAvailableMove(2, { isRumOnMissioner: true })];

        const ownResult = CalcTooltipType({ row: 0, col: 2, field: newState.fields[0][2], state: newState });
        expect(ownResult).toEqual(TooltipTypes.RumActions);
    });

    test('Использование рома на Пятнице всегда подтверждается выбором', () => {
        // на клетке-цели единственный ход - использование рома на Пятнице
        const fields = getFieldsWithoutMoves(defaultState);
        fields[2][2].availableMoves = [getAvailableMove(1, { isRumOnFriday: true })];
        const newState = { ...defaultState, fields };

        const targetResult = CalcTooltipType({ row: 2, col: 2, field: newState.fields[2][2], state: newState });
        expect(targetResult).toEqual(TooltipTypes.RumActions);

        // Пятница на одной клетке с пиратом
        fields[0][2].availableMoves = [getAvailableMove(2, { isRumOnFriday: true })];

        const ownResult = CalcTooltipType({ row: 0, col: 2, field: newState.fields[0][2], state: newState });
        expect(ownResult).toEqual(TooltipTypes.RumActions);
    });

    test('Ром на миссионере и выход за бутылку на одну клетку - предлагаем выбор', () => {
        const fields = getFieldsWithoutMoves(defaultState);
        fields[2][2].availableMoves = [
            getAvailableMove(1, { isRumOnMissioner: true }),
            getAvailableMove(2, { isRumBottle: true }),
        ];
        const newState = { ...defaultState, fields };

        const result = CalcTooltipType({ row: 2, col: 2, field: newState.fields[2][2], state: newState });
        expect(result).toEqual(TooltipTypes.RumActions);
    });

    test('Единственный выход за бутылку выполняется без подтверждения', () => {
        const fields = getFieldsWithoutMoves(defaultState);
        fields[2][2].availableMoves = [getAvailableMove(1, { isRumBottle: true })];
        const newState = { ...defaultState, fields };

        const result = CalcTooltipType({ row: 2, col: 2, field: newState.fields[2][2], state: newState });
        expect(result).toEqual(TooltipTypes.NoTooltip);
    });

    test('Покупка клетки за монету всегда подтверждается выбором', () => {
        // в режиме покупки на клетке ровно один ход
        const fields = getFieldsWithoutMoves(defaultState);
        fields[2][2].availableMoves = [getAvailableMove(1, { isBuyTile: true })];
        const newState = { ...defaultState, fields };

        const result = CalcTooltipType({ row: 2, col: 2, field: newState.fields[2][2], state: newState });
        expect(result).toEqual(TooltipTypes.RumActions);
    });

    test('Остаться на самолете подтверждается крестиком', () => {
        // на клетке самолета единственный ход - отказ от полета
        const fields = getFieldsWithoutMoves(defaultState);
        fields[0][2].availableMoves = [getAvailableMove(1, { isAirplaneStay: true })];
        const newState = { ...defaultState, fields };

        const result = CalcTooltipType({ row: 0, col: 2, field: newState.fields[0][2], state: newState });
        expect(result).toEqual(TooltipTypes.AirplaneStay);
    });

    test('Остаться на самолете или улететь с возвратом на ту же клетку - предлагаем выбор', () => {
        // на клетке самолета отказ от полета и ход по крокодилу или стрелке назад
        const fields = getFieldsWithoutMoves(defaultState);
        fields[0][2].availableMoves = [getAvailableMove(1, { isAirplaneStay: true }), getAvailableMove(2)];
        const newState = { ...defaultState, fields };

        const result = CalcTooltipType({ row: 0, col: 2, field: newState.fields[0][2], state: newState });
        expect(result).toEqual(TooltipTypes.AirplaneActions);
    });

    test('Возврат на ту же клетку без отказа от полета - песочные часы', () => {
        const fields = getFieldsWithoutMoves(defaultState);
        fields[0][2].availableMoves = [getAvailableMove(1)];
        const newState = { ...defaultState, fields };

        const result = CalcTooltipType({ row: 0, col: 2, field: newState.fields[0][2], state: newState });
        expect(result).toEqual(TooltipTypes.SkipMove);
    });
});

describe('getCellRotate tests', () => {
    const settings = getState([]).userSettings;

    const getField = (tileType: string, rotate?: number): FieldState => ({
        tileType,
        rotate,
        levels: [],
        availableMoves: [],
    });

    test('Пещера всегда рисуется входом в правый верхний угол, каким бы ни был поворот с сервера', () => {
        [0, 1, 2, 3].forEach((rotate) => {
            expect(getCellRotate(getField('hole', rotate), settings)).toEqual(3);
        });
    });

    test('Бочка с ромом не поворачивается только в космическом оформлении', () => {
        // в остальных оформлениях - как прислал сервер
        expect(getCellRotate(getField('rumbar', 2), settings)).toEqual(2);
        expect(
            getCellRotate(getField('rumbar', 2), { ...settings, imagesPackName: ImagesPacksIds.dendy_8_bit }),
        ).toEqual(2);

        const space = { ...settings, imagesPackName: ImagesPacksIds.space };
        expect(getCellRotate(getField('rumbar', 2), space)).toEqual(0);
        expect(getCellRotate(getField('rumbar', 0), space)).toEqual(0);
    });

    test('Карамба поворачивается только на 90°, чтобы надпись читалась', () => {
        // 0° и 180° с сервера показываем без поворота, 90° и 270° - поворотом на 90°
        [0, 2].forEach((rotate) => {
            expect(getCellRotate(getField('caramba', rotate), settings)).toEqual(0);
        });
        [1, 3].forEach((rotate) => {
            expect(getCellRotate(getField('caramba', rotate), settings)).toEqual(1);
        });
        expect(getCellRotate(getField('caramba'), settings)).toBeUndefined();
    });

    test('Остальные клетки рисуются с поворотом с сервера', () => {
        expect(getCellRotate(getField('native', 1), settings)).toEqual(1);
        expect(getCellRotate(getField('missioner', 3), settings)).toEqual(3);
        expect(getCellRotate(getField('empty'), settings)).toBeUndefined();
    });
});

describe('getCellActions tests', () => {
    // пират 100 стоит на клетке (2, 0): клетка получает заданный тип и ходы
    const getCellState = (
        row: number,
        col: number,
        moves: AvailableMove[],
        tileType?: string,
        pirateType: string = Constants.pirateTypes.Usual,
    ): { state: GameState; field: FieldState } => {
        let state = getState([{ ...testPirates[0], type: pirateType }]);
        state = reducer(state, initMap(getMapData));
        state = reducer(state, initTeams(twoTeamsData));
        state = reducer(state, initPiratePositions());
        state = reducer(state, setCurrentHumanTeam());
        state = reducer(state, chooseHumanPirate({ pirate: '100' }));

        const fields = getFieldsWithoutMoves(state);
        fields[row][col] = { ...fields[row][col], tileType: tileType ?? fields[row][col].tileType };
        fields[row][col].availableMoves = moves;
        state = { ...state, fields };
        return { state, field: state.fields[row][col] };
    };

    test('Воскрешение и возврат на форте - новый пират и песочные часы', () => {
        // на клетке воскрешающего форта, где стоит пират, два хода на ту же клетку
        const { state, field } = getCellState(
            0,
            2,
            [getAvailableMove(1, { isRespawn: true }), getAvailableMove(2)],
            'respawn',
        );

        expect(CalcTooltipType({ row: 0, col: 2, field, state })).toEqual(TooltipTypes.Respawn);
        expect(getCellActions(state, 0, 2, field, false)).toEqual([
            expect.objectContaining({ move: expect.objectContaining({ num: 1 }), className: TooltipTypes.Respawn }),
            expect.objectContaining({ move: expect.objectContaining({ num: 2 }), className: TooltipTypes.SkipMove }),
        ]);
    });

    test('Отказ от полета и перелет с возвратом - крестик и песочные часы', () => {
        const { state, field } = getCellState(
            0,
            2,
            [getAvailableMove(1, { isAirplaneStay: true }), getAvailableMove(2)],
            'airplane',
        );

        expect(CalcTooltipType({ row: 0, col: 2, field, state })).toEqual(TooltipTypes.AirplaneActions);
        expect(getCellActions(state, 0, 2, field, false)).toEqual([
            expect.objectContaining({
                move: expect.objectContaining({ num: 1 }),
                className: TooltipTypes.AirplaneStay,
            }),
            expect.objectContaining({ move: expect.objectContaining({ num: 2 }), className: TooltipTypes.SkipMove }),
        ]);
    });

    test('Ожидание на пещере - значок дыры', () => {
        const { state, field } = getCellState(0, 2, [getAvailableMove(1)], 'hole');

        expect(CalcTooltipType({ row: 0, col: 2, field, state })).toEqual(TooltipTypes.GroundHole);
        expect(getCellActions(state, 0, 2, field, false)).toEqual([
            expect.objectContaining({ move: expect.objectContaining({ num: 1 }), className: TooltipTypes.GroundHole }),
        ]);
    });

    test('Одинаковые возвраты на ту же клетку - одни песочные часы', () => {
        // возврат по крокодилу и по стрелке назад неразличимы - показываем один вариант
        const { state, field } = getCellState(0, 2, [getAvailableMove(1), getAvailableMove(2)], 'ground');

        expect(CalcTooltipType({ row: 0, col: 2, field, state })).toEqual(TooltipTypes.SkipMove);
        expect(getCellActions(state, 0, 2, field, false)).toEqual([
            expect.objectContaining({ move: expect.objectContaining({ num: 1 }), className: TooltipTypes.SkipMove }),
        ]);
    });

    test('Ром на Пятнице и выход за бутылку с возвратом - ром в подарок и песочные часы', () => {
        // пират в ловушке, на той же клетке Пятница: за бутылку можно напоить Пятницу
        // или выйти по крокодилу с возвратом на ту же клетку
        const { state, field } = getCellState(
            0,
            2,
            [
                getAvailableMove(1, { isRumOnFriday: true, targetPirateId: '500' }),
                getAvailableMove(2, { isRumBottle: true }),
            ],
            'trap',
        );

        expect(CalcTooltipType({ row: 0, col: 2, field, state })).toEqual(TooltipTypes.RumActions);
        expect(getCellActions(state, 0, 2, field, true)).toEqual([
            expect.objectContaining({ move: expect.objectContaining({ num: 1 }), img: '/pictures/rum_gift.png' }),
            expect.objectContaining({ move: expect.objectContaining({ num: 2 }), className: TooltipTypes.SkipMove }),
        ]);
    });

    test('Обычный ход в подсказке рома - след без картинки', () => {
        // Пятница на соседней клетке: за бутылку можно напоить его или просто пойти на эту клетку
        const { state, field } = getCellState(2, 2, [
            getAvailableMove(1, { isRumOnFriday: true, targetPirateId: '500' }),
            getAvailableMove(2),
        ]);

        expect(CalcTooltipType({ row: 2, col: 2, field, state })).toEqual(TooltipTypes.RumActions);
        expect(getCellActions(state, 2, 2, field, true)).toEqual([
            expect.objectContaining({ move: expect.objectContaining({ num: 1 }), img: '/pictures/rum_gift.png' }),
            expect.objectContaining({
                move: expect.objectContaining({ num: 2 }),
                className: undefined,
                img: undefined,
            }),
        ]);
    });

    test('Выход за бутылку на соседнюю клетку и покупка клетки - своими картинками', () => {
        const rumState = getCellState(2, 2, [getAvailableMove(1, { isRumBottle: true })]);
        expect(getCellActions(rumState.state, 2, 2, rumState.field, true)).toEqual([
            expect.objectContaining({
                move: expect.objectContaining({ num: 1 }),
                img: rumState.field.image,
                rotate: rumState.field.rotate,
            }),
        ]);

        const buyState = getCellState(2, 2, [getAvailableMove(1, { isBuyTile: true })]);
        expect(getCellActions(buyState.state, 2, 2, buyState.field, true)).toEqual([
            expect.objectContaining({ move: expect.objectContaining({ num: 1 }), img: '/pictures/land_sale.png' }),
        ]);
    });

    test('Выход за бутылку на пещеру - подсказка повёрнута как на карте', () => {
        // пещера всегда рисуется входом в правый верхний угол, каким бы ни был поворот с сервера
        const { state, field } = getCellState(2, 2, [getAvailableMove(1, { isRumBottle: true })], 'hole');
        field.rotate = 1;

        expect(getCellActions(state, 2, 2, field, true)).toEqual([
            expect.objectContaining({ move: expect.objectContaining({ num: 1 }), img: field.image, rotate: 3 }),
        ]);
    });

    test('Ход через бочку с ромом - подсказка как на карте: без поворота в космическом оформлении', () => {
        // ход через промежуточную клетку с бочкой, повёрнутой на 180°
        const { state, field } = getCellState(2, 2, [getAvailableMove(1, { prev: { x: 1, y: 1 } })]);
        state.fields[1][1].tileType = 'rumbar';
        state.fields[1][1].rotate = 2;

        expect(getCellActions(state, 2, 2, field, false)).toEqual([
            expect.objectContaining({
                move: expect.objectContaining({ num: 1 }),
                img: state.fields[1][1].image,
                rotate: 2,
            }),
        ]);

        // в космическом оформлении бочка не поворачивается - и в подсказке тоже
        const space = { ...state, userSettings: { ...state.userSettings, imagesPackName: ImagesPacksIds.space } };
        expect(getCellActions(space, 2, 2, field, false)).toEqual([
            expect.objectContaining({ move: expect.objectContaining({ num: 1 }), rotate: 0 }),
        ]);
    });

    test('Сдвиг корабля и нырок в воду - картинка корабля и значок прыжка', () => {
        // на клетке воды рядом с кораблём два хода на одни и те же координаты
        const { state, field } = getCellState(1, 2, [getAvailableMove(1, { isShipMoving: true }), getAvailableMove(2)]);

        expect(CalcTooltipType({ row: 1, col: 2, field, state })).toEqual(TooltipTypes.SomeFields);
        expect(getCellActions(state, 1, 2, field, false)).toEqual([
            expect.objectContaining({
                move: expect.objectContaining({ num: 1 }),
                img: state.fields[0][2].image,
                rotate: state.fields[0][2].rotate,
            }),
            expect.objectContaining({ move: expect.objectContaining({ num: 2 }), className: TooltipTypes.Seajump }),
        ]);
    });

    test('Обычный ход через промежуточную клетку - её изображением, выстрел пушкой - значком прыжка', () => {
        const viaState = getCellState(2, 2, [getAvailableMove(1, { prev: { x: 1, y: 1 } })]);
        expect(getCellActions(viaState.state, 2, 2, viaState.field, false)).toEqual([
            expect.objectContaining({
                move: expect.objectContaining({ num: 1 }),
                img: viaState.state.fields[1][1].image,
                rotate: viaState.state.fields[1][1].rotate,
            }),
        ]);

        const cannonState = getCellState(3, 2, [getAvailableMove(1)]);
        expect(getCellActions(cannonState.state, 3, 2, cannonState.field, false)).toEqual([
            expect.objectContaining({ move: expect.objectContaining({ num: 1 }), className: TooltipTypes.Seajump }),
        ]);
    });

    test('Гибельный ход - подтверждение черепом', () => {
        // сервер отметил ход как гибельный для пирата (шаг на людоеда, на чужой корабль,
        // встреча Пятницы с миссионером) - тип клетки клиент не смотрит
        const death = getCellState(2, 2, [getAvailableMove(1, { isDeath: true })], 'cannibal');

        expect(CalcTooltipType({ row: 2, col: 2, field: death.field, state: death.state })).toEqual(
            TooltipTypes.DeathMove,
        );
        expect(getCellActions(death.state, 2, 2, death.field, false)).toEqual([
            expect.objectContaining({ move: expect.objectContaining({ num: 1 }), img: '/pictures/skull_light.png' }),
        ]);

        // тот же шаг, не отмеченный сервером (например, для Пятницы людоед не страшен), выполняется сразу
        const safe = getCellState(2, 2, [getAvailableMove(1)], 'cannibal');
        expect(CalcTooltipType({ row: 2, col: 2, field: safe.field, state: safe.state })).toEqual(
            TooltipTypes.NoTooltip,
        );
    });

    test('Пятница спускается с вертушки к Миссионеру - череп с номером уровня рядом с возвратом', () => {
        // Пятница на вершине горы, уровнем ниже чужой миссионер, рядом крокодил:
        // спуск к миссионеру гибелен, выход с возвратом на вершину - нет
        const base = getCellState(0, 2, [], 'mount', Constants.pirateTypes.Friday).state;
        const newState = buildSpinningState(base, 4, [
            getAvailableMove(1, { level: 3, isDeath: true }),
            getAvailableMove(2, { level: 4 }),
        ]);
        const field = newState.fields[0][2];

        expect(CalcTooltipType({ row: 0, col: 2, field, state: newState })).toEqual(TooltipTypes.SkipMove);
        expect(getCellActions(newState, 0, 2, field, false).map((it) => [it.className, it.img, it.levelName])).toEqual([
            [undefined, '/pictures/skull_light.png', 'II'],
            [undefined, field.image, 'I'],
        ]);
    });

    test('Гибельный спуск по вертушке без возврата - подтверждение черепом с номером уровня', () => {
        const base = getCellState(0, 2, [], 'mount', Constants.pirateTypes.Friday).state;
        const newState = buildSpinningState(base, 4, [getAvailableMove(1, { level: 3, isDeath: true })]);
        const field = newState.fields[0][2];

        expect(CalcTooltipType({ row: 0, col: 2, field, state: newState })).toEqual(TooltipTypes.DeathMove);
        expect(getCellActions(newState, 0, 2, field, false)).toEqual([
            expect.objectContaining({
                move: expect.objectContaining({ num: 1 }),
                img: '/pictures/skull_light.png',
                levelName: 'II',
            }),
        ]);
    });

    test('Ром на Пятнице на людоеде и выход за бутылку на людоеда - в подсказке оба варианта', () => {
        // пират с бутылкой на вертушке, рядом людоед, на нём Пятница: за бутылку можно
        // напоить Пятницу или выйти на людоеда шагом - ценой жизни пирата
        const { state, field } = getCellState(
            2,
            2,
            [
                getAvailableMove(1, { isRumOnFriday: true, targetPirateId: '500' }),
                getAvailableMove(2, { isRumBottle: true, isDeath: true }),
            ],
            'cannibal',
        );

        expect(CalcTooltipType({ row: 2, col: 2, field, state })).toEqual(TooltipTypes.RumActions);
        expect(getCellActions(state, 2, 2, field, true)).toEqual([
            expect.objectContaining({ move: expect.objectContaining({ num: 1 }), img: '/pictures/rum_gift.png' }),
            expect.objectContaining({ move: expect.objectContaining({ num: 2 }), img: '/pictures/skull_light.png' }),
        ]);
    });

    test('Две Пятницы на людоеде - в подсказке три варианта: выход черепом и ром каждой Пятнице', () => {
        // пират с бутылкой на вертушке, рядом людоед, на нём Пятницы двух команд: за бутылку можно
        // выйти на людоеда шагом (ценой жизни пирата) или напоить любого из Пятниц
        const getFriday = (id: string, teamId: number, name: string, backgroundColor: string): GamePirate => ({
            id,
            teamId,
            name,
            backgroundColor,
            photo: '',
            photoId: 0,
            type: Constants.pirateTypes.Friday,
            position: { level: 0, x: 2, y: 2 },
        });
        const cell = getCellState(
            2,
            2,
            [
                getAvailableMove(1, { isRumBottle: true, isDeath: true }),
                getAvailableMove(2, { isRumOnFriday: true, targetPirateId: '500' }),
                getAvailableMove(3, { isRumOnFriday: true, targetPirateId: '501' }),
            ],
            'cannibal',
        );
        const state = {
            ...cell.state,
            pirates: [
                ...cell.state.pirates!,
                getFriday('500', testTeamId, 'Пятница свой', 'red'),
                getFriday('501', 1, 'Пятница чужой', 'blue'),
            ],
        };

        expect(CalcTooltipType({ row: 2, col: 2, field: cell.field, state })).toEqual(TooltipTypes.RumActions);

        // целей рома две - у значка рома рамка цвета команды и имя
        const actions = getCellActions(state, 2, 2, cell.field, true);
        expect(actions.map((it) => [it.img, it.target?.name, it.target?.backgroundColor])).toEqual([
            ['/pictures/skull_light.png', undefined, undefined],
            ['/pictures/rum_gift.png', 'Пятница свой', 'red'],
            ['/pictures/rum_gift.png', 'Пятница чужой', 'blue'],
        ]);
    });
});

describe('InitPirates tests', () => {
    test('добавляем бенгана и пирата', () => {
        const groupInfo = {
            photos: [
                {
                    subTypeCount: 1,
                },
                {
                    subTypeCount: 1,
                },
                {
                    subTypeCount: 1,
                },
            ],
            extension: '.jpg',
        };
        const gannPhotos = [
            {
                subTypeCount: 1,
            },
            {
                subTypeCount: 1,
            },
            {
                subTypeCount: 1,
            },
        ];
        const girls: GamePirateInitiation[] = [
            {
                teamId: 1,
                photoId: 0,
                type: Constants.pirateTypes.Usual,
            },
            {
                teamId: 1,
                photoId: 0,
                type: Constants.pirateTypes.Usual,
            },
            {
                teamId: 2,
                photoId: 1,
                type: Constants.pirateTypes.BenGunn,
            },
            {
                teamId: 2,
                photoId: 2,
                type: Constants.pirateTypes.BenGunn,
            },
        ];
        girls.forEach((it, idx) => {
            const initPhoto = InitPirate({
                girlType: it.type,
                pirateId: `pirate-${idx}`,
                allGirls: girls,
                teamId: 1,
                imageGroupId: ImageGroupsIds.anime,
                teamGroup: groupInfo,
                gannPhotos,
            });
            it.photoId = initPhoto.photoId;
        });

        girls.push({
            teamId: 1,
            photoId: InitPirate({
                girlType: Constants.pirateTypes.BenGunn,
                pirateId: 'new-ben-gunn',
                allGirls: girls,
                teamId: 1,
                imageGroupId: ImageGroupsIds.anime,
                teamGroup: groupInfo,
                gannPhotos,
            }).photoId,
            type: Constants.pirateTypes.BenGunn,
        });

        girls.push({
            teamId: 1,
            photoId: InitPirate({
                girlType: Constants.pirateTypes.Usual,
                pirateId: 'new-pirate',
                allGirls: girls,
                teamId: 1,
                imageGroupId: ImageGroupsIds.anime,
                teamGroup: groupInfo,
                gannPhotos,
            }).photoId,
            type: Constants.pirateTypes.Usual,
        });

        let old = 0;
        girls
            .filter((it) => it.type === Constants.pirateTypes.Usual)
            .map((it) => it.photoId)
            .sort()
            .forEach((it) => {
                expect(it).not.toEqual(old);
                old = it!;
            });
    });

    // у каждого героя два рисунка со своими именем и описанием:
    // случайное число ниже 0.5 выбирает первый, от 0.5 - второй;
    // выбор картинок не запоминается - каждый вызов выбирает рисунок заново
    beforeEach(() => pirateIdentities.init(undefined));
    afterEach(() => jest.restoreAllMocks());

    const initHero = (girlType: string, isFallen?: boolean): InitPirateDto =>
        InitPirate({
            girlType,
            pirateId: 'hero',
            teamId: 1,
            imageGroupId: ImageGroupsIds.anime,
            teamGroup: {
                photos: [{ subTypeCount: 1 }],
                extension: '.jpg',
            },
            isFallen,
        });

    test('каждый рисунок Пятницы - со своим именем и описанием', () => {
        jest.spyOn(Math, 'random').mockReturnValue(0.1);
        const first = initHero(Constants.pirateTypes.Friday);
        jest.spyOn(Math, 'random').mockReturnValue(0.9);
        const second = initHero(Constants.pirateTypes.Friday);

        // Пятница Белка и Пятница
        expect(first).toEqual({
            photo: 'commonfridays/friday_1.jpg',
            photoId: 1,
            name: 'Пятница Белка',
            description: Constants.fridayPhotos[0].description,
        });
        expect(second).toEqual({
            photo: 'commonfridays/friday_2.jpg',
            photoId: 2,
            name: 'Пятница',
            description: Constants.fridayPhotos[1].description,
        });
    });

    test('каждый рисунок Миссионера - со своим именем и описанием', () => {
        jest.spyOn(Math, 'random').mockReturnValue(0.1);
        const first = initHero(Constants.pirateTypes.Missioner);
        jest.spyOn(Math, 'random').mockReturnValue(0.9);
        const second = initHero(Constants.pirateTypes.Missioner);

        // Миссионер Жёлудь и Миссионер
        expect(first).toEqual({
            photo: 'common_missioners/missioner_1.jpg',
            photoId: 1,
            name: 'Миссионер Жёлудь',
            description: Constants.missionerPhotos[0].description,
        });
        expect(second).toEqual({
            photo: 'common_missioners/missioner_2.jpg',
            photoId: 2,
            name: 'Миссионер',
            description: Constants.missionerPhotos[1].description,
        });
    });

    test('спившийся Миссионер получает тот же рисунок с бутылкой рома, своё имя и описание', () => {
        jest.spyOn(Math, 'random').mockReturnValue(0.1);
        const first = initHero(Constants.pirateTypes.Missioner, true);
        jest.spyOn(Math, 'random').mockReturnValue(0.9);
        const second = initHero(Constants.pirateTypes.Missioner, true);

        // Миссионер Жёлудь с бутылкой рома и спившийся Миссионер - с именем и описанием спившегося
        expect(first).toEqual({
            photo: 'common_missioners/missioner_1_fallen.jpg',
            photoId: 1,
            name: Constants.missionerFallenPhotos[0].name,
            description: Constants.missionerFallenPhotos[0].description,
        });
        expect(second).toEqual({
            photo: 'common_missioners/missioner_2_fallen.jpg',
            photoId: 2,
            name: Constants.missionerFallenPhotos[1].name,
            description: Constants.missionerFallenPhotos[1].description,
        });
    });
});
