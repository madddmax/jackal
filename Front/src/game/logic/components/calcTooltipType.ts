import { TooltipTypes } from '../../constants';
import { FieldState, GameState } from '../../types';
import { getVariantKey, isReturnMove } from '../gameLogic';

export interface CalcTooltipTypeProps {
    row: number;
    col: number;
    field: FieldState;
    state: GameState;
}

export const CalcTooltipType = ({ row, col, field, state }: CalcTooltipTypeProps): string => {
    const team = state.teams.find((it) => it.id == state.currentHumanTeamId);
    const activePirate = state.pirates?.find((it) => it.id == team?.activePirate);
    const pirateField = activePirate && state.fields[activePirate.position.y][activePirate.position.x];
    const isOwnTile = activePirate?.position.y === row && activePirate?.position.x === col;

    const move = field.availableMoves[0];

    // использование рома на миссионере или Пятнице и покупку клетки за монету всегда подтверждаем:
    // вместе с ромом на миссионера на ту же клетку может быть доступен выход за бутылку
    // из ловушки или с клетки-вертушки
    if (field.availableMoves.some((it) => it.isRumOnMissioner || it.isRumOnFriday || it.isBuyTile)) {
        return TooltipTypes.RumActions;
    }

    // ход на ту же клетку, на которой стоит пират, подтверждаем всегда:
    // пират остаётся на месте, а ход или бутылка рома тратятся;
    // на вертушке спуск на уровень ниже - обычный ход, там подтверждаем только ходы с возвратом
    if (isOwnTile && activePirate) {
        const hasReturn = field.availableMoves.some(
            (it) => !it.isAirplaneStay && !it.isRespawn && isReturnMove(field, activePirate, it),
        );
        if (field.levels.length == 1 || hasReturn) {
            if (move.isRespawn) return TooltipTypes.Respawn;
            if (field.tileType == 'hole') return TooltipTypes.GroundHole;

            // на клетке самолета можно остаться, отказавшись от полета (крестик),
            // или улететь и вернуться на ту же клетку - по крокодилу или стрелке (песочные часы)
            const hasStay = field.availableMoves.some((it) => it.isAirplaneStay);
            if (hasStay && hasReturn) return TooltipTypes.AirplaneActions;
            if (hasStay) return TooltipTypes.AirplaneStay;

            return TooltipTypes.SkipMove;
        }
    }

    // ход, сразу приводящий к гибели пирата (шаг на людоеда, на чужой корабль,
    // встреча Пятницы с миссионером), подтверждаем черепом
    if (field.availableMoves.some((it) => it.isDeath)) {
        return TooltipTypes.DeathMove;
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
