import { TooltipTypes } from '../constants';
import { AvailableMove, BrowserStorage, FieldState, GameState } from '../types';
import { GameLevel } from '../types/gameContent';
import { LevelInfoResponse } from '../types/gameSaga';
import girlsMap from './components/girlsMap';
import { Constants, ImagesPacksIds } from '/app/constants';

export { girlsMap };
export const hasFreeMoney = (level: GameLevel) => {
    return level.pirates.coins < level.info.coins || level.pirates.bigCoins < level.info.bigCoins;
};
export const constructGameLevel = (info: LevelInfoResponse): GameLevel => ({
    info,
    pirates: {
        coins: 0,
        bigCoins: 0,
    },
});

// Фон клетки на карте: по настройке клетка с монетами показывается исходной картинкой -
// сундук с числом лежавших на ней монет или сокровище (большая монета);
// закрытые клетки и клетки без данных об исходных монетах - обычной картинкой
export const getCellImage = (field: FieldState, userSettings: BrowserStorage): string | undefined => {
    if (!userSettings.showInitialCoinCells) return field.image;
    const pack = Constants.imagesPacks[userSettings.imagesPackName];
    if (field.initialBigCoins) return `${pack}treasure.png`;
    const coins = field.initialCoins ?? 0;
    return coins >= 1 && coins <= 5 ? `${pack}chest${coins}.png` : field.image;
};

// Поворот фона клетки: как прислал сервер, кроме клеток, чей рисунок нельзя поворачивать как угодно:
// вход пещеры должен оставаться в правом верхнем углу, куда пираты не ставятся
// (рисунок повёрнут на 270° - как DirectionType.Left на сервере),
// в космическом оформлении бочка с ромом нарисована стоящими песочными часами,
// а надпись на карамбе не должна оказаться вверх ногами - оставляем только поворот до 90°
export const getCellRotate = (field: FieldState, userSettings: BrowserStorage): number | undefined => {
    if (field.tileType == 'hole') return 3;
    if (field.tileType == 'rumbar' && userSettings.imagesPackName == ImagesPacksIds.space) return 0;
    // повороты на 180° и 270° (2 и 3) превращаются в 0° и 90°
    if (field.tileType == 'caramba') return field.rotate == undefined ? undefined : field.rotate % 2;
    return field.rotate;
};

// Номера уровней клеток-вертушек - как на изображениях клеток
const levelNumerals = ['I', 'II', 'III', 'IV', 'V'];

// Номер уровня клетки-вертушки для игрока: внутренний уровень - сколько ходов осталось до выхода из клетки,
// на карте нумерация обратная - сколько ходов уже сделано в клетке (вход на гору - I, уровень перед выходом - V)
export const getLevelNumeral = (levelsCount: number, level: number): string => levelNumerals[levelsCount - 1 - level];

// Вариант хода: клетка, через которую ход проходит (без prev - прямой ход),
// уровень, на который ход приводит, и сдвиг корабля вместо хода пирата
export const getVariantKey = (move: AvailableMove): string =>
    [move.prev ? `${move.prev.x}:${move.prev.y}` : '', move.level, move.isShipMoving].join('|');

// Ход с возвратом на ту же клетку - по крокодилу или стрелке назад, за бутылку с вертушки:
// цель хода совпадает с клеткой пирата;
// спуск на уровень ниже на вертушке тоже ведёт на ту же клетку, но это обычный ход
export const isReturnMove = (field: FieldState, pirate: GamePirate, move: AvailableMove): boolean =>
    !(field.levels.length > 1 && move.level === pirate.position.level - 1);

// Картинка варианта хода в подсказке выбора: прыжок в воду показывается значком прыжка (без картинки),
// остальные ходы - клеткой, через которую проходят
export const getMoveVariantImage = (
    field: FieldState,
    move: AvailableMove,
    viaField?: FieldState,
): string | undefined => {
    if (field.tileType == 'water' && !move.isShipMoving) return undefined;
    return viaField?.image;
};

// Цель использования рома - Пятница или миссионер, на которого тратится бутылка:
// на одной клетке их может быть несколько, каждый вариант хода указывает своего героя
export const getRumTarget = (state: GameState, move: AvailableMove): GamePirate | undefined => {
    if (move.targetPirateId == undefined) return undefined;
    return state.pirates?.find((it) => it.id == move.targetPirateId);
};

// Число целей рома (Пятниц и миссионеров) среди вариантов хода на клетке:
// один герой может давать несколько ходов, поэтому считаем разные цели
export const getRumTargetsCount = (moves: AvailableMove[]): number =>
    new Set(moves.filter((it) => it.isRumOnMissioner || it.isRumOnFriday).map((it) => it.targetPirateId)).size;

// Картинка варианта хода в подсказке выбора: использование рома на миссионере или Пятнице - ром в подарок,
// выход за бутылку - клетка, на которую ход ведёт,
// покупка клетки за монету - договор купли-продажи (та же картинка, что на переключателе покупки);
// обычный ход показывается следом (без картинки)
export const getRumActionImage = (field: FieldState, move: AvailableMove): string | undefined => {
    if (move.isRumOnMissioner || move.isRumOnFriday) return '/pictures/rum_gift.png';
    if (move.isRumBottle) return field.image;
    if (move.isBuyTile) return '/pictures/land_sale.png';
    return undefined;
};

// Вариант хода в подсказке подтверждения или выбора:
// редкий ход показываем особым значком (className), остальные - картинкой
export interface CellAction {
    move: AvailableMove;
    className?: string;
    img?: string;
    rotate?: number;
    // номер уровня римской цифрой - для многоуровневых клеток
    levelName?: string;
    // цель рома - Пятница или миссионер, когда на клетке их несколько
    target?: GamePirate;
}

// Все варианты хода на клетку для подсказки:
// воскрешение, отказ от полета, ожидание на пещере, возврат на ту же клетку и прыжок в воду -
// особым значком, гибельный для пирата ход (шаг на людоеда, на чужой корабль, встреча Пятницы
// с миссионером) - черепом, ром на герое и покупка клетки - своими картинками,
// обычный ход - клеткой, через которую проходит (в подсказке рома - следом, без картинки);
// на вертушке ходы по её уровням - спуск и возврат - показываем её картинкой с номером уровня;
// неразличимые варианты (один значок, один путь и один уровень) показываем один раз
export const getCellActions = (
    state: GameState,
    row: number,
    col: number,
    field: FieldState,
    usualAsFootprint: boolean,
): CellAction[] => {
    const team = state.teams.find((it) => it.id == state.currentHumanTeamId);
    const activePirate = state.pirates?.find((it) => it.id == team?.activePirate);
    const pirateField = activePirate && state.fields[activePirate.position.y][activePirate.position.x];
    const isOwnTile = activePirate?.position.y === row && activePirate?.position.x === col;
    const needTargetChoice = getRumTargetsCount(field.availableMoves) > 1;

    const actions: CellAction[] = [];
    const shown = new Set<string>();
    for (const it of field.availableMoves) {
        // клетка, через которую ход проходит: ход через промежуточную клетку - она,
        // сдвиг корабля и прямой ход - клетка пирата
        const viaField = it.prev ? state.fields[it.prev.y][it.prev.x] : pirateField;
        let className: string | undefined;
        let img: string | undefined;
        let rotate: number | undefined;
        let target: GamePirate | undefined;
        if (it.isRespawn) {
            className = TooltipTypes.Respawn;
        } else if (it.isAirplaneStay) {
            className = TooltipTypes.AirplaneStay;
        } else if (it.isRumOnMissioner || it.isRumOnFriday) {
            img = getRumActionImage(field, it);
            target = needTargetChoice ? getRumTarget(state, it) : undefined;
        } else if (it.isBuyTile) {
            img = getRumActionImage(field, it);
        } else if (it.isDeath) {
            // гибельный ход показываем черепом - на вертушке вместе с номером уровня
            img = '/pictures/skull_light.png';
        } else if (isOwnTile && activePirate && field.tileType == 'hole') {
            className = TooltipTypes.GroundHole;
        } else if (isOwnTile && activePirate && field.levels.length == 1 && isReturnMove(field, activePirate, it)) {
            // возврат на ту же клетку - песочные часы; на вертушке возврат, как и спуск,
            // показываем картинкой вертушки с номером уровня - уходит в обычный ход ниже
            className = TooltipTypes.SkipMove;
        } else if (it.isRumBottle) {
            // выход за бутылку показываем клеткой-целью, повёрнутой как на карте
            img = field.image;
            rotate = getCellRotate(field, state.userSettings);
        } else if (!usualAsFootprint) {
            img = getMoveVariantImage(field, it, viaField);
            rotate = viaField && getCellRotate(viaField, state.userSettings);
            // прыжок в воду без сдвига корабля и выстрел пушкой - значком прыжка
            if (!img || (field.tileType == 'cannon' && !it.isQuakeBegin && !it.isQuakeEnd)) {
                className = TooltipTypes.Seajump;
                img = undefined;
            }
        }

        const key = [className ?? img, rotate, getVariantKey(it), it.targetPirateId ?? ''].join('|');
        if (shown.has(key)) continue;
        shown.add(key);

        actions.push({
            move: it,
            className,
            img,
            rotate,
            // для многоуровневой клетки подписываем уровень, на который приводит ход
            levelName: field.levels.length > 1 ? getLevelNumeral(field.levels.length, it.level) : undefined,
            target,
        });
    }
    return actions;
};
