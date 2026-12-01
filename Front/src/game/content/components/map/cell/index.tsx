import cn from 'classnames';
import { RefObject } from 'react';
import { useDispatch, useSelector } from 'react-redux';
import { TooltipRefProps } from 'react-tooltip';
import { GiFootprint } from 'react-icons/gi';

import './cell.less';
import Level from './level';
import LevelZero from './levelZero';
import TurnIcon from './turnIcon';
import store from '/app/store';
import { showMessage } from '/common/redux/commonSlice';
import { TooltipTypes } from '/game/constants';
import gameHub from '/game/hub/gameHub';
import { CalcTooltipType } from '/game/logic/components/calcTooltipType';
import {
    getLevelNumeral,
    getMoveVariantImage,
    getRumActionImage,
    getRumTarget,
    getRumTargetsCount,
    hasFreeMoney,
} from '/game/logic/gameLogic';
import { getGameField, getGameSettings, getGameStatistics } from '/game/redux/gameSlice';
import { AvailableMove, FieldState, GameState } from '/game/types';

interface CellAvailableMove extends AvailableMove {
    img?: string;
    rotate?: number;
    // номер уровня римской цифрой - для многоуровневых клеток
    levelName?: string;
}

interface CellProps {
    row: number;
    col: number;
    tooltipRef: RefObject<TooltipRefProps>;
}

const Cell = ({ row, col, tooltipRef }: CellProps) => {
    const field = useSelector<{ game: GameState }, FieldState>((state) => getGameField(state, row, col));
    const gameStat = useSelector(getGameStatistics);
    const { gameId, cellSize, pirateSize } = useSelector(getGameSettings);
    const hasMove = field.availableMoves.length > 0;

    const dispatch = useDispatch();

    const onClick = () => {
        if (gameId == undefined) {
            dispatch(
                showMessage({
                    isError: true,
                    errorCode: 'HasNoGameId',
                    messageText: 'Не найден ключ игры',
                }),
            );

            return;
        }

        const makeMove = (move: AvailableMove) => {
            gameHub.makeGameMove({
                gameId: gameId,
                moveNum: move.num,
                pirateId: move.pirateId,
                turnNumber: gameStat?.turnNumber,
            });
        };
        const tooltipOnClick = (move: AvailableMove) => () => {
            makeMove(move);
            tooltipRef.current?.close();
        };

        const gameState = store.getState().game as GameState;
        const tooltipType = CalcTooltipType({ row, col, field, state: gameState });
        switch (tooltipType) {
            case TooltipTypes.Respawn:
            case TooltipTypes.GroundHole:
            case TooltipTypes.SkipMove:
            case TooltipTypes.Seajump:
            case TooltipTypes.AirplaneStay:
                tooltipRef.current?.open({
                    anchorSelect: `#cell_${col}_${row}`,
                    content: (
                        <div
                            className={tooltipType}
                            style={{
                                width: pirateSize,
                                height: pirateSize,
                                cursor: 'pointer',
                            }}
                            onClick={tooltipOnClick(field.availableMoves[0])}
                        />
                    ),
                });
                break;
            case TooltipTypes.SomeFields: {
                const team = gameState.teams.find((it) => it.id == gameState.currentHumanTeamId);
                const activePirate = gameState.pirates?.find((it) => it.id == team?.activePirate);
                const pirateField = activePirate && gameState.fields[activePirate.position.y][activePirate.position.x];

                // вариант хода показываем клеткой, через которую он проходит:
                // ход через промежуточную клетку - её изображением, сдвиг корабля и прямой ход - клеткой пирата;
                // для многоуровневой клетки подписываем уровень, на который приводит ход
                const moves: CellAvailableMove[] = field.availableMoves.map((it) => {
                    const viaField = it.prev ? gameState.fields[it.prev.y][it.prev.x] : pirateField;
                    return {
                        ...it,
                        img: getMoveVariantImage(field, it, viaField),
                        rotate: viaField?.rotate,
                        levelName:
                            field.levels.length > 1 ? getLevelNumeral(field.levels.length, it.level) : undefined,
                    };
                });

                tooltipRef.current?.open({
                    anchorSelect: `#cell_${col}_${row}`,
                    content: (
                        <>
                            {moves.map((it) => (
                                <span
                                    key={`move-variant-${it.num}`}
                                    style={{
                                        margin: '5px 3px',
                                        cursor: 'pointer',
                                        display: 'inline-block',
                                        textAlign: 'center',
                                        color: 'black',
                                    }}
                                    onClick={tooltipOnClick(it)}
                                >
                                    {it.img ? (
                                        <img
                                            style={{
                                                transform:
                                                    it.rotate && it.rotate > 0 ? `rotate(${it.rotate * 90}deg)` : 'none',
                                                width: pirateSize * 1.6,
                                                height: pirateSize * 1.6,
                                                cursor: 'pointer',
                                                display: 'block',
                                            }}
                                            src={it.img}
                                        />
                                    ) : (
                                        // прыжок в воду без сдвига корабля
                                        <div
                                            className="seajump"
                                            style={{ width: pirateSize * 1.6, height: pirateSize * 1.6 }}
                                        />
                                    )}
                                    {it.levelName && <div style={{ fontSize: 12 }}>{it.levelName}</div>}
                                </span>
                            ))}
                        </>
                    ),
                });
                break;
            }
            case TooltipTypes.AirplaneActions: {
                // отказ от полета - крестик,
                // перелет с возвратом на ту же клетку (крокодил, стрелка) - песочные часы
                const actions: { move: AvailableMove; className: string }[] = [];
                const stayMove = field.availableMoves.find((it) => it.isAirplaneStay);
                const returnMove = field.availableMoves.find((it) => !it.isAirplaneStay);
                if (stayMove) actions.push({ move: stayMove, className: TooltipTypes.AirplaneStay });
                if (returnMove) actions.push({ move: returnMove, className: TooltipTypes.SkipMove });

                tooltipRef.current?.open({
                    anchorSelect: `#cell_${col}_${row}`,
                    content: (
                        <>
                            {actions.map((it) => (
                                <span
                                    key={`airplane-action-${it.move.num}`}
                                    style={{
                                        margin: '5px 3px',
                                        cursor: 'pointer',
                                        display: 'inline-block',
                                    }}
                                    onClick={tooltipOnClick(it.move)}
                                >
                                    <div
                                        className={it.className}
                                        style={{ width: pirateSize * 1.6, height: pirateSize * 1.6 }}
                                    />
                                </span>
                            ))}
                        </>
                    ),
                });
                break;
            }
            case TooltipTypes.RumActions: {
                // использование рома на миссионере или Пятнице и покупку клетки за монету всегда подтверждаем,
                // вместе с ромом на героя может быть доступен выход за бутылку - предлагаем выбор;
                // на клетке может быть несколько Пятниц или миссионеров - каждой цели рома свой вариант хода:
                // цель одна - достаточно значка "ром в подарок",
                // целей несколько и нужно выбирать - добавляем значку, как пирату на карте, рамку цвета команды и имя;
                // обычный ход показываем следом
                const needTargetChoice = getRumTargetsCount(field.availableMoves) > 1;
                tooltipRef.current?.open({
                    anchorSelect: `#cell_${col}_${row}`,
                    content: (
                        <>
                            {field.availableMoves.map((it) => {
                                // выход за бутылку показываем клеткой-целью, повёрнутой как на карте
                                const rotate = it.isRumBottle ? field.rotate : undefined;
                                const target = needTargetChoice ? getRumTarget(gameState, it) : undefined;
                                const img = getRumActionImage(field, it);
                                // для многоуровневой клетки подписываем уровень, на котором стоит цель
                                const levelName =
                                    target && field.levels.length > 1
                                        ? getLevelNumeral(field.levels.length, it.level)
                                        : undefined;

                                return (
                                    <span
                                        key={`rum-action-${it.num}`}
                                        style={{
                                            margin: '5px 3px',
                                            cursor: 'pointer',
                                            display: 'inline-block',
                                            textAlign: 'center',
                                            color: 'black',
                                        }}
                                        onClick={tooltipOnClick(it)}
                                    >
                                        {img ? (
                                            <img
                                                src={img}
                                                style={{
                                                    transform:
                                                        rotate && rotate > 0 ? `rotate(${rotate * 90}deg)` : 'none',
                                                    width: pirateSize,
                                                    height: pirateSize,
                                                    cursor: 'pointer',
                                                    // цель рома показываем как пирата на карте - с рамкой цвета команды
                                                    borderRadius: target ? '50%' : undefined,
                                                    border: target
                                                        ? `3px ${target.backgroundColor || 'transparent'} solid`
                                                        : undefined,
                                                }}
                                            />
                                        ) : (
                                            <GiFootprint
                                                size={pirateSize}
                                                style={{ color: 'dimGray', cursor: 'pointer' }}
                                            />
                                        )}
                                        {target && (
                                            <div style={{ fontSize: 12 }}>
                                                {target.name}
                                                {levelName && ` ${levelName}`}
                                            </div>
                                        )}
                                    </span>
                                );
                            })}
                        </>
                    ),
                });
                break;
            }
            case TooltipTypes.NoTooltip:
            default:
                makeMove(field.availableMoves[0]);
                break;
        }
    };

    return (
        <>
            {hasMove && <TurnIcon moves={field.availableMoves} />}
            <div
                key="main_cell"
                id={`cell_${col}_${row}`}
                className={cn(
                    'cell',
                    { 'cell-dark': field.dark === true },
                    { 'cell-active': field.highlight === true },
                )}
                style={{
                    width: cellSize,
                    height: cellSize,
                    backgroundImage: field.image ? `url(${field.image})` : '',
                    transform: field.rotate && field.rotate > 0 ? `rotate(${field.rotate * 90}deg)` : 'none',
                    opacity: hasMove ? '0.5' : '1',
                    cursor: hasMove ? 'pointer' : 'default',
                }}
                onClick={hasMove ? onClick : undefined}
            ></div>
            {field.levels &&
                field.levels.length === 1 &&
                (hasFreeMoney(field.levels[0]) ||
                    (field.levels[0].features && field.levels[0].features.length > 0)) && (
                    <LevelZero
                        key={`cell-level-0`}
                        cellSize={cellSize}
                        pirateSize={pirateSize}
                        data={field.levels[0]}
                        onClick={hasMove ? onClick : undefined}
                    />
                )}
            {field.levels &&
                field.levels.length > 1 &&
                field.levels
                    .filter((it) => it.features && it.features.length > 0)
                    .map((it, idx) => (
                        <Level
                            key={`cell-level-${idx}-features`}
                            cellSize={cellSize}
                            pirateSize={pirateSize}
                            field={field}
                            data={it}
                            hasFeaturesOnly
                            onClick={hasMove ? onClick : undefined}
                        />
                    ))}
            {field.levels &&
                field.levels.length > 1 &&
                field.levels
                    .filter((it) => hasFreeMoney(it))
                    .map((it, idx) => (
                        <Level
                            key={`cell-level-${idx}-pirates`}
                            cellSize={cellSize}
                            pirateSize={pirateSize}
                            field={field}
                            data={it}
                            onClick={hasMove ? onClick : undefined}
                        />
                    ))}
        </>
    );
};

export default Cell;
