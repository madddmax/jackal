import { PayloadAction } from '@reduxjs/toolkit';
import { call, delay, fork, put, select, take, takeEvery } from 'redux-saga/effects';

import {
    applyPirateChanges,
    applyStat,
    applyTurnChanges,
    getGameSettings,
    getGameStatistics,
    getUserSettings,
    highlightHumanMoves,
    initGame,
} from '../redux/gameSlice';
import { BrowserStorage, GameStateSettings } from '../types';
import { GameStartResponse, GameTurnQueueItem, GameTurnResponse } from '../types/gameSaga';
import { history } from '/app/global';
import { getAuth } from '/auth/redux/authSlice';
import { AuthState } from '/auth/types/auth';
import { errorsWrapper, sagaActions } from '/common/sagas';

// события ходов ждут здесь своей очереди: применяем их по одному с паузой
const animateQueue: GameTurnQueueItem[] = [];

export function* applyStartData(action: { payload: GameStartResponse }) {
    const data = action.payload;
    const auth: AuthState = yield select(getAuth);
    data.stats.isCurrentUsersMove = data.stats.currentUserId === auth.user?.id;
    data.teams.forEach((it) => {
        if (it.userId === auth.user?.id) it.isCurrentUser = true;
    });
    yield put(initGame(data));
    yield put(applyStat(data));
    yield put(
        applyPirateChanges({
            moves: data.moves,
            changes: data.pirates,
        }),
    );
    yield put(highlightHumanMoves({ moves: data.moves }));
    history.navigate && history.navigate('/');
}

export function* applyTurn(action: { payload: GameTurnResponse }) {
    // событие ждёт своей очереди, и за это время пользователь может начать или открыть другую партию -
    // запоминаем, к какой партии оно относится: сервер называет её в ответе,
    // ответ старого сервера считаем относящимся к текущей на момент получения
    const { gameId }: GameStateSettings = yield select(getGameSettings);
    animateQueue.push({
        gameId: action.payload.gameId ?? gameId,
        data: action.payload,
    });
    yield put({
        type: sagaActions.START_ANIMATE,
    });
    return;
}

function* watchAnimation() {
    while (true) {
        yield take(sagaActions.START_ANIMATE);
        yield call(doAnimate);
    }
}

function* doAnimate() {
    let elm = animateQueue.shift();
    while (elm) {
        // ошибка в одном событии не должна останавливать все саги приложения
        yield call(errorsWrapper(applyTurnData), applyTurnChanges(elm));
        elm = animateQueue.shift();
    }
    yield put({
        type: sagaActions.STOP_ANIMATE,
    });
}

export function* applyTurnData(action: PayloadAction<GameTurnQueueItem>) {
    // пока событие ждало очереди, партия могла смениться - ход чужой партии пропускаем, без паузы
    const { gameId }: GameStateSettings = yield select(getGameSettings);
    if (action.payload.gameId !== gameId) return;

    const { data } = action.payload;
    const prevStat: GameStat | undefined = yield select(getGameStatistics);
    const auth: AuthState = yield select(getAuth);
    data.stats.isCurrentUsersMove = data.stats.currentUserId === auth.user?.id;
    const { gameSpeed: speed }: BrowserStorage = yield select(getUserSettings);

    // перед применением ходов соперников делаем паузу - анимация
    if (!prevStat?.isCurrentUsersMove && speed > 0) {
        yield delay(speed * 100);
    }

    // все изменения хода применяем одним действием: партия не сменится между его частями
    yield put(action);
}

export function* applyLookingData(action: { payload: GameStartResponse }) {
    const data = action.payload;
    const auth: AuthState = yield select(getAuth);
    data.stats.isCurrentUsersMove = data.stats.currentUserId === auth.user?.id;
    data.teams.forEach((it) => {
        if (it.userId === auth.user?.id) it.isCurrentUser = true;
    });
    yield put(initGame(data));
    yield put(applyStat(data));
    yield put(
        applyPirateChanges({
            moves: data.moves,
            changes: data.pirates,
        }),
    );
    yield put(highlightHumanMoves({ moves: data.moves }));
    history.navigate && history.navigate('/');
}

export default function* rootSaga() {
    yield takeEvery(sagaActions.GAME_START_APPLY_DATA, errorsWrapper(applyStartData));
    yield takeEvery(sagaActions.GAME_TURN_APPLY_DATA, errorsWrapper(applyTurn));
    yield takeEvery(sagaActions.GAME_START_LOOKING_DATA, errorsWrapper(applyLookingData));
    yield fork(watchAnimation);
}
