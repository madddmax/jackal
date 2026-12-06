import { turnQueue } from '../sagas/turnQueue';
import { GameSettings, makeGameMoveRequestProps } from '../types/hubContracts';
import { debugLog, hubConnection } from '/app/global';
import { sagaActions } from '/common/sagas';

// ход отправлен и ждёт ответа сервера
let moveInFlight = false;
// страховка: если ответ сервера не придёт, блокировка повторных ходов снимается
const MOVE_TIMEOUT_MS = 10000;

const gameHub = {
    startGame: (settings: GameSettings) => {
        hubConnection.invoke('start', { settings }).catch((err) => {
            debugLog(err);
        });
    },
    startPublicGame: (id: number, settings: GameSettings) => {
        hubConnection.invoke('startPublic', { id, settings }).catch((err) => {
            debugLog(err);
        });
    },
    loadGame: (gameId: number, keepRoute = false) => {
        // события ходов, полученные до запроса, старше партии, которая придёт в ответ
        turnQueue.reset(keepRoute);
        return hubConnection.invoke('load', { gameId }).catch((err) => {
            debugLog(err);
        });
    },
    makeGameMove: (payload: makeGameMoveRequestProps) => {
        // повторный клик до ответа сервера не отправляем: в продолжении составного хода номер хода
        // не меняется, и второй запрос прошёл бы проверку номера и сделал лишний шаг
        if (moveInFlight) return Promise.resolve();
        moveInFlight = true;
        setTimeout(() => {
            moveInFlight = false;
        }, MOVE_TIMEOUT_MS);

        // ошибку сервера и потерю соединения возвращаем вызывающему коду: send о них не сообщал
        return hubConnection.invoke('move', payload).finally(() => {
            moveInFlight = false;
        });
    },
    netCreate: (settings: GameSettings) => {
        hubConnection.send('netStart', { settings });
    },
    netChange: (id: number, settings: GameSettings) => {
        hubConnection.send('netUpdate', { id, settings });
    },
    // код секретной карты приходит с новым состоянием публичной игры
    netSecret: (id: number) => {
        hubConnection.send('netSecret', { id });
    },
    netJoin: (id: number) => {
        hubConnection.send('netJoin', { id });
    },
    getEventHandlers: [
        { name: 'GetStartData', sagaAction: sagaActions.GAME_START_APPLY_DATA },
        { name: 'LoadGameData', sagaAction: sagaActions.GAME_START_LOOKING_DATA },
        { name: 'GetMoveChanges', sagaAction: sagaActions.GAME_TURN_APPLY_DATA },
        { name: 'GetActiveGames', sagaAction: sagaActions.ACTIVE_GAMES_APPLY_DATA },
        { name: 'GetActiveNetGames', sagaAction: sagaActions.NET_GAMES_APPLY_DATA },
        { name: 'GetNetGameData', sagaAction: sagaActions.NET_GAME_APPLY_DATA },
        { name: 'GetUsersOnline', sagaAction: sagaActions.NET_GAME_USERS_ONLINE },
    ],
};

export default gameHub;
