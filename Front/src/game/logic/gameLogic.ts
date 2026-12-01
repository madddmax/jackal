import { AvailableMove, FieldState, GameState } from '../types';
import { GameLevel } from '../types/gameContent';
import { LevelInfoResponse } from '../types/gameSaga';
import girlsMap from './components/girlsMap';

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

// Номера уровней клеток-вертушек - как на изображениях клеток
const levelNumerals = ['I', 'II', 'III', 'IV', 'V'];

// Номер уровня клетки-вертушки для игрока: внутренний уровень - сколько ходов осталось до выхода из клетки,
// на карте нумерация обратная - сколько ходов уже сделано в клетке (вход на гору - I, уровень перед выходом - V)
export const getLevelNumeral = (levelsCount: number, level: number): string => levelNumerals[levelsCount - 1 - level];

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
