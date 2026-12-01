import { TooltipTypes } from '../constants';
import reducer, {
    applyChanges,
    applyPirateChanges,
    highlightHumanMoves,
    initMap,
    initPiratePositions,
    initTeams,
    setCurrentHumanTeam,
} from '../redux/gameSlice';
import { getMapData } from '../redux/mapDataForTests';
import {
    getLevelNumeral,
    getMoveVariantImage,
    getRumActionImage,
    getRumTarget,
    getRumTargetsCount,
} from '../logic/gameLogic';
import { AvailableMove, FieldState, GameState } from '../types';
import { GameTeamResponse } from '../types/gameSaga';
import { CalcTooltipType } from './components/calcTooltipType';
import { InitPirate } from './components/initPirate';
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

    test('Ром на миссионере и на Пятнице - ром в подарок, выход за бутылку - клетка-цель, покупка клетки - договор, обычный ход - след', () => {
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
            name: 'Крысобелка',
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
        expect(getRumTargetsCount([getAvailableMove(1, { isRumOnMissioner: true, targetPirateId: '600' })])).toEqual(
            1,
        );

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

    test('Выбираем между уровнями вертушки, на которые приводят ходы', () => {
        // на клетке-вертушке два хода: спуск на уровень ниже и выход с возвратом на верхний уровень
        const withSpinning = reducer(
            defaultState,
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
        const fields = getFieldsWithoutMoves(withSpinning);
        fields[0][2].availableMoves = [getAvailableMove(1, { level: 3 }), getAvailableMove(2, { level: 4 })];
        const newState = { ...withSpinning, fields };

        const result = CalcTooltipType({ row: 0, col: 2, field: newState.fields[0][2], state: newState });
        expect(result).toEqual(TooltipTypes.SomeFields);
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
        girls.forEach((it) => {
            const initPhoto = InitPirate({
                girlType: it.type,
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

    test('пятница получает фото крысобелки', () => {
        const initPhoto = InitPirate({
            girlType: Constants.pirateTypes.Friday,
            teamId: 1,
            imageGroupId: ImageGroupsIds.anime,
            teamGroup: {
                photos: [{ subTypeCount: 1 }],
                extension: '.jpg',
            },
        });

        expect(initPhoto.photo).toEqual('commonfridays/friday_1.jpg');
        expect(initPhoto.photoId).toEqual(1);
        expect(initPhoto.name).toEqual('Крысобелка');
    });

    test('миссионер получает фото жёлудя защитника', () => {
        const initPhoto = InitPirate({
            girlType: Constants.pirateTypes.Missioner,
            teamId: 1,
            imageGroupId: ImageGroupsIds.anime,
            teamGroup: {
                photos: [{ subTypeCount: 1 }],
                extension: '.jpg',
            },
        });

        expect(initPhoto.photo).toEqual('common_missioners/missioner_1.jpg');
        expect(initPhoto.photoId).toEqual(1);
        expect(initPhoto.name).toEqual('Жёлудь защитник');
    });

    test('спившийся миссионер получает фото жёлудя с бутылкой рома', () => {
        const initPhoto = InitPirate({
            girlType: Constants.pirateTypes.Missioner,
            teamId: 1,
            imageGroupId: ImageGroupsIds.anime,
            teamGroup: {
                photos: [{ subTypeCount: 1 }],
                extension: '.jpg',
            },
            isFallen: true,
        });

        expect(initPhoto.photo).toEqual('common_missioners/missioner_1_fallen.jpg');
        expect(initPhoto.photoId).toEqual(1);
        expect(initPhoto.name).toEqual('Жёлудь защитник');
    });
});
