import { HubConnection, HubConnectionState } from '@microsoft/signalr';
import { useEffect, useRef, useState } from 'react';
import { useDispatch } from 'react-redux';

import { debugLog } from '/app/global';
import { showMessage } from '/common/redux/commonSlice';
import { sagaActions } from '/common/sagas';

// пауза перед повторной попыткой поднять соединение, когда автопереподключение не удалось
const RESTART_DELAY_MS = 5000;

const useHub = (enableSockets: boolean, hubConnection?: HubConnection) => {
    const [hubConnectionState, setHubConnectionState] = useState<HubConnectionState>(
        hubConnection?.state ?? HubConnectionState.Disconnected,
    );
    const dispatch = useDispatch();
    const restartTimer = useRef<ReturnType<typeof setTimeout>>();
    // обработчики соединения регистрируются один раз, а сокеты могут выключить позже -
    // проверяем актуальную настройку
    const socketsEnabled = useRef(enableSockets);
    socketsEnabled.current = enableSockets;

    useEffect(() => {
        debugLog('useHub', hubConnection, hubConnection?.state);

        if (!hubConnection) {
            setHubConnectionState(HubConnectionState.Disconnected);
            return;
        }
        if (!enableSockets) {
            hubConnection.stop();
            return;
        }

        if (hubConnection.state === HubConnectionState.Disconnected) {
            debugLog('start connection', hubConnection.state);
            hubConnection
                .start()
                .then(() => setHubConnectionState(hubConnection?.state))
                .catch((err) => {
                    debugLog('hubConnection error', err);
                    dispatch(
                        showMessage({
                            isError: true,
                            errorCode: err.response?.statusText,
                            messageText: 'Соединение не установлено',
                        }),
                    );
                });
        }

        return () => {
            hubConnection.stop();
        };
    }, [hubConnection, enableSockets, dispatch]);

    // сервер не возвращает подписку на партию после переподключения: восстановив соединение,
    // загружаем текущую партию заново; об утрате связи сообщаем - иначе ходы молча не уходят
    useEffect(() => {
        if (!hubConnection) {
            return;
        }

        // автопереподключение исчерпано - само соединение уже не поднимется
        const restart = () => {
            if (!socketsEnabled.current || hubConnection.state !== HubConnectionState.Disconnected) {
                return;
            }
            hubConnection
                .start()
                .then(() => {
                    dispatch({ type: sagaActions.GAME_RECONNECTED });
                })
                .catch((err: unknown) => {
                    debugLog('hubConnection restart error', err);
                    restartTimer.current = setTimeout(restart, RESTART_DELAY_MS);
                });
        };

        hubConnection.onreconnecting(() => {
            if (!socketsEnabled.current) return;
            dispatch(
                showMessage({
                    isError: true,
                    errorCode: 'Reconnecting',
                    messageText: 'Соединение с сервером потеряно, переподключаем…',
                }),
            );
        });
        hubConnection.onreconnected(() => {
            if (!socketsEnabled.current) return;
            dispatch({ type: sagaActions.GAME_RECONNECTED });
        });
        hubConnection.onclose(() => {
            if (!socketsEnabled.current) return;
            dispatch(
                showMessage({
                    isError: true,
                    errorCode: 'Disconnected',
                    messageText: 'Нет связи с сервером, восстанавливаем…',
                }),
            );
            restartTimer.current = setTimeout(restart, RESTART_DELAY_MS);
        });

        return () => {
            clearTimeout(restartTimer.current);
        };
    }, [hubConnection, dispatch]);

    return { hubConnectionState };
};

export default useHub;
