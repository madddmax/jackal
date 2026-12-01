import { TooltipTypes } from '../../constants';
import { AvailableMove, FieldState, GameState } from '../../types';

export interface CalcTooltipTypeProps {
    row: number;
    col: number;
    field: FieldState;
    state: GameState;
}

// Вариант хода: клетка, через которую ход проходит (без prev - прямой ход),
// уровень, на который ход приводит, и сдвиг корабля вместо хода пирата
const getVariantKey = (move: AvailableMove): string =>
    [move.prev ? `${move.prev.x}:${move.prev.y}` : '', move.level, move.isShipMoving].join('|');

export const CalcTooltipType = ({ row, col, field, state }: CalcTooltipTypeProps): string => {
    const team = state.teams.find((it) => it.id == state.currentHumanTeamId);
    const activePirate = state.pirates?.find((it) => it.id == team?.activePirate);
    const pirateField = activePirate && state.fields[activePirate.position.y][activePirate.position.x];

    const move = field.availableMoves[0];

    // использование рома на миссионере или Пятнице и покупку клетки за монету всегда подтверждаем:
    // вместе с ромом на миссионера на ту же клетку может быть доступен выход за бутылку
    // из ловушки или с клетки-вертушки
    if (field.availableMoves.some((it) => it.isRumOnMissioner || it.isRumOnFriday || it.isBuyTile)) {
        return TooltipTypes.RumActions;
    }

    if (field.levels.length == 1 && activePirate?.position.y === row && activePirate?.position.x === col) {
        if (move.isRespawn) return TooltipTypes.Respawn;
        if (field.tileType == 'hole') return TooltipTypes.GroundHole;

        // на клетке самолета можно остаться, отказавшись от полета (крестик),
        // или улететь и вернуться на ту же клетку - по крокодилу или стрелке (песочные часы)
        const hasStay = field.availableMoves.some((it) => it.isAirplaneStay);
        const hasReturn = field.availableMoves.some((it) => !it.isAirplaneStay);
        if (hasStay && hasReturn) return TooltipTypes.AirplaneActions;
        if (hasStay) return TooltipTypes.AirplaneStay;

        return TooltipTypes.SkipMove;
    }

    // на клетке несколько значимых вариантов хода: цель достигается с разных клеток,
    // на другой уровень или по-разному (сдвиг корабля и нырок в воду) - предлагаем выбор
    if (field.availableMoves.length > 1 && new Set(field.availableMoves.map(getVariantKey)).size > 1) {
        return TooltipTypes.SomeFields;
    }

    if (
        state.lastMoves.length > 1 &&
        ((field.tileType == 'water' &&
            !field?.image?.includes('ship_') &&
            !pirateField?.image?.includes('ship_') &&
            !pirateField?.image?.includes('water.png')) || // and jump from beach to water
            (field.tileType == 'cannon' && !move.isQuakeBegin && !move.isQuakeEnd))
    ) {
        return TooltipTypes.Seajump;
    }
    return TooltipTypes.NoTooltip;
};
