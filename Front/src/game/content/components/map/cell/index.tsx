import { HubConnectionState } from '@microsoft/signalr';
import cn from 'classnames';
import { RefObject } from 'react';
import { useDispatch, useSelector } from 'react-redux';
import { TooltipRefProps } from 'react-tooltip';
import { GiFootprint } from 'react-icons/gi';

import './cell.less';
import Level from './level';
import LevelZero from './levelZero';
import TurnIcon from './turnIcon';
import { debugLog, hubConnection } from '/app/global';
import store from '/app/store';
import { showMessage } from '/common/redux/commonSlice';
import { TooltipTypes } from '/game/constants';
import gameHub from '/game/hub/gameHub';
import { CalcTooltipType } from '/game/logic/components/calcTooltipType';
import { getCellActions, getCellImage, getCellRotate, hasFreeMoney } from '/game/logic/gameLogic';
import { getGameField, getGameSettings, getGameStatistics, getUserSettings } from '/game/redux/gameSlice';
import { AvailableMove, FieldState, GameState } from '/game/types';

interface CellProps {
    row: number;
    col: number;
    tooltipRef: RefObject<TooltipRefProps>;
}

const Cell = ({ row, col, tooltipRef }: CellProps) => {
    const field = useSelector<{ game: GameState }, FieldState>((state) => getGameField(state, row, col));
    const gameStat = useSelector(getGameStatistics);
    const { gameId, cellSize, pirateSize } = useSelector(getGameSettings);
    const userSettings = useSelector(getUserSettings);
    const hasMove = field.availableMoves.length > 0;
    // фон клетки: по настройке - исходная клетка монет, иначе обычная картинка клетки
    const image = getCellImage(field, userSettings);
    // поворот фона клетки: как прислал сервер, если рисунок клетки можно поворачивать в выбранном оформлении
    const rotate = getCellRotate(field, userSettings);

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
            gameHub
                .makeGameMove({
                    gameId: gameId,
                    moveNum: move.num,
                    pirateId: move.pirateId,
                    turnNumber: gameStat?.turnNumber,
                })
                .catch((err: unknown) => {
                    debugLog(err);
                    // сервер не принял ход (позиция устарела) или соединение потеряно -
                    // без ответа на клик пользователь не узнал бы причину;
                    // при живом соединении заново загружаем партию: снимок вернёт актуальную позицию
                    const isConnected = hubConnection.state === HubConnectionState.Connected;
                    dispatch(
                        showMessage({
                            isError: true,
                            errorCode: 'MoveRejected',
                            messageText: isConnected ? 'Ход не принят. Обновляем позицию' : 'Нет соединения с сервером',
                        }),
                    );
                    if (isConnected) {
                        gameHub.loadGame(gameId);
                    }
                });
        };
        const tooltipOnClick = (move: AvailableMove) => () => {
            makeMove(move);
            tooltipRef.current?.close();
        };

        const gameState = store.getState().game as GameState;
        const tooltipType = CalcTooltipType({ row, col, field, state: gameState });
        if (tooltipType == TooltipTypes.NoTooltip) {
            makeMove(field.availableMoves[0]);
            return;
        }

        // подтверждение или выбор хода: все варианты хода на клетку показываем значками -
        // редкий ход (возврат на ту же клетку, отказ от полета, прыжок в воду и т.п.) - своим значком,
        // обычный ход - клеткой, через которую проходит: ход через промежуточную клетку - её изображением,
        // сдвиг корабля и прямой ход - клеткой пирата; для многоуровневой клетки подписываем уровень;
        // в подсказке рома обычный ход показываем следом
        const actions = getCellActions(gameState, row, col, field, tooltipType == TooltipTypes.RumActions);
        // несколько вариантов показываем крупнее, кроме подсказки рома - её варианты могут идти длинным рядом
        const size = actions.length > 1 && tooltipType != TooltipTypes.RumActions ? pirateSize * 1.6 : pirateSize;
        tooltipRef.current?.open({
            anchorSelect: `#cell_${col}_${row}`,
            content: (
                <>
                    {actions.map((it) => (
                        <span
                            key={`move-action-${it.move.num}`}
                            style={{
                                margin: '5px 3px',
                                cursor: 'pointer',
                                display: 'inline-block',
                                textAlign: 'center',
                                color: 'black',
                            }}
                            onClick={tooltipOnClick(it.move)}
                        >
                            {it.className ? (
                                <div className={it.className} style={{ width: size, height: size }} />
                            ) : it.img ? (
                                <img
                                    src={it.img}
                                    style={{
                                        transform: it.rotate && it.rotate > 0 ? `rotate(${it.rotate * 90}deg)` : 'none',
                                        width: size,
                                        height: size,
                                        cursor: 'pointer',
                                        display: 'block',
                                        // цель рома показываем как пирата на карте - с рамкой цвета команды
                                        borderRadius: it.target ? '50%' : undefined,
                                        border: it.target
                                            ? `3px ${it.target.backgroundColor || 'transparent'} solid`
                                            : undefined,
                                    }}
                                />
                            ) : (
                                <GiFootprint size={size} style={{ color: 'dimGray', cursor: 'pointer' }} />
                            )}
                            {(it.target || it.levelName) && (
                                <div style={{ fontSize: 12 }}>
                                    {it.target?.name}
                                    {it.levelName && ` ${it.levelName}`}
                                </div>
                            )}
                        </span>
                    ))}
                </>
            ),
        });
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
                    backgroundImage: image ? `url(${image})` : '',
                    transform: rotate && rotate > 0 ? `rotate(${rotate * 90}deg)` : 'none',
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
