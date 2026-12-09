import { useEffect } from 'react';
import { Button, Form, InputGroup } from 'react-bootstrap';
import { useDispatch, useSelector } from 'react-redux';

import { PlayerTypes } from '../../constants';
import { sagaActions } from '../../sagas';
import { PlayersInfo } from '../../types/players';
import classes from './newgame.module.less';
import Players from './players';
import { getRandomMapId } from '/app/global';
import { getGameSettings, getMapForecasts, setMapForecasts } from '/game/redux/gameSlice';
import { GameSettingsFormData } from '/game/types/hubContracts';

export interface GameSettingsFormProps {
    id?: number;
    viewers?: UserInfo[];
    isPublic?: boolean;
    isEditGroupsOnly?: boolean;
    gameSettingsData: GameSettingsFormData;
    setGameSettingsData: (data: GameSettingsFormData) => void;
    // задать секретную карту: номер карты знает только сервер, каждое обращение задаёт новую карту
    onSecretMap?: () => void;
    children: React.ReactElement;
}

const GameSettingsForm = ({
    id,
    viewers,
    isPublic,
    isEditGroupsOnly,
    gameSettingsData,
    setGameSettingsData,
    onSecretMap,
    children,
}: GameSettingsFormProps) => {
    const dispatch = useDispatch();

    const { tilesPackNames } = useSelector(getGameSettings);
    const mapForecasts = useSelector(getMapForecasts);

    if (!gameSettingsData.mapId) gameSettingsData.mapId = getRandomMapId();

    useEffect(() => {
        dispatch({
            type: sagaActions.CHECK_MAP,
            payload: {
                mapId: gameSettingsData.mapId,
                mapSize: gameSettingsData.mapSize,
                tilesPackName: gameSettingsData.tilesPackName,
            },
        });

        return () => {
            dispatch(setMapForecasts());
        };
    }, [dispatch, gameSettingsData.mapId, gameSettingsData.mapSize, gameSettingsData.tilesPackName]);

    const setPlayers = (data: PlayersInfo) => {
        setGameSettingsData({
            ...gameSettingsData,
            players: data,
        });
    };

    const setMapSize = (data: number) => {
        setGameSettingsData({
            ...gameSettingsData,
            mapSize: data,
        });
    };

    const setTilesPackName = (data: string) => {
        setGameSettingsData({
            ...gameSettingsData,
            tilesPackName: data,
        });
    };

    const setMapId = (data: number | string) => {
        setGameSettingsData({
            ...gameSettingsData,
            mapId: data,
        });
        dispatch({
            type: sagaActions.CHECK_MAP,
            payload: {
                mapId: data,
                mapSize: gameSettingsData.mapSize,
                tilesPackName: gameSettingsData.tilesPackName,
            },
        });
    };

    const changeMapId = () => {
        setMapId(getRandomMapId());
    };

    const storeMapId = (event: { target: { checked: boolean } }) => {
        setGameSettingsData({
            ...gameSettingsData,
            isStoredMap: event.target.checked,
        });
    };

    const autosetting = () => {
        if (!viewers || viewers.length == 0) return;

        let clone = gameSettingsData.players.gamers.slice();
        let freePositions: number[] = [];
        for (let i = 0; i < clone.length; i++) {
            if (clone[i].type != PlayerTypes.Human) {
                freePositions.push(i);
            }
        }
        let busyUsers = clone.map((it) => it.userId);
        let freeUsers = viewers.filter((man) => busyUsers.indexOf(man.id) === -1);

        while (freePositions.length > 0 && freeUsers.length > 0) {
            let freePos = Math.floor(Math.random() * freePositions.length);
            let freeUser = Math.floor(Math.random() * freeUsers.length);

            let lucky = gameSettingsData.allowedGamers.find((it) => it.userId == freeUsers[freeUser].id);
            if (lucky) {
                clone[freePositions[freePos]] = lucky;
                freePositions.splice(freePos, 1);
            }
            freeUsers.splice(freeUser, 1);
        }

        setGameSettingsData({
            ...gameSettingsData,
            players: {
                ...gameSettingsData.players,
                gamers: clone,
            },
        });
    };

    return (
        <Form className={classes.newgame} onSubmit={(event) => event.preventDefault()}>
            {isPublic && (
                <>
                    <div>
                        <Form.Label>
                            № публичной игры: <span className="fw-bold">{id}</span>
                        </Form.Label>
                    </div>
                    <div className="mb-4">
                        <Form.Label>
                            Участники:{' '}
                            {viewers &&
                                viewers.map((it) => (
                                    <div key={it.id} className="badge border border-primary text-primary me-1">
                                        {it.login}
                                        <div className="ms-1 badge bg-primary">{it.id}</div>
                                    </div>
                                ))}
                        </Form.Label>
                    </div>
                </>
            )}
            <Players
                players={gameSettingsData.players}
                allowedGamers={gameSettingsData.allowedGamers}
                setPlayers={setPlayers}
                mapInfo={mapForecasts}
                isPublic={isPublic || false}
            />
            <div className="mt-3">
                {isPublic ? (
                    <>
                        <div className="badge rounded-pill bg-warning text-dark">Публичная игра</div>
                        <Button
                            className="float-end"
                            variant="outline-secondary"
                            size="sm"
                            type="submit"
                            onClick={autosetting}
                        >
                            Авторасстановка
                        </Button>
                    </>
                ) : (
                    <div className="badge rounded-pill bg-success">Частная игра</div>
                )}
            </div>
            <div className="mt-3">
                <div>
                    <Form.Label>Размер карты: {gameSettingsData.mapSize}</Form.Label>
                    <Form.Range
                        disabled={isEditGroupsOnly}
                        value={gameSettingsData.mapSize}
                        min={7}
                        max={13}
                        step={2}
                        name="mapSize"
                        onChange={(e) => setMapSize(Number(e.target.value))}
                        className="custom-slider"
                    />
                </div>
            </div>
            {tilesPackNames && tilesPackNames.length > 0 && (
                <Form.Group className="mb-3" controlId="formBasicSelect">
                    <Form.Label>Игровой набор</Form.Label>
                    <Form.Select
                        disabled={isEditGroupsOnly}
                        name="tilesPackName"
                        value={gameSettingsData.tilesPackName}
                        onChange={(event) => {
                            setTilesPackName(event.target.value);
                        }}
                    >
                        {tilesPackNames.map((it) => (
                                <option key={it} value={it}>
                                    {it}
                                </option>
                        ))}
                    </Form.Select>
                </Form.Group>
            )}
            <Form.Group className="mb-3" controlId="formBasicEmail">
                <Form.Label>Код карты</Form.Label>
                <InputGroup>
                    <Form.Control
                        type="text"
                        name="mapcode"
                        disabled={isEditGroupsOnly}
                        placeholder="Введите код"
                        value={gameSettingsData.mapId}
                        onChange={(event) => {
                            if (event.target.value) setMapId(Number(event.target.value));
                        }}
                    />
                    <Button variant="outline-secondary" disabled={isEditGroupsOnly} onClick={changeMapId}>
                        Поменять
                    </Button>
                    {onSecretMap && (
                        <Button variant="outline-secondary" disabled={isEditGroupsOnly} onClick={onSecretMap}>
                            Секрет
                        </Button>
                    )}
                </InputGroup>
            </Form.Group>
            <Form.Group className="mb-3" controlId="formBasicCheckbox">
                <Form.Check
                    type="checkbox"
                    disabled={isEditGroupsOnly}
                    label="Запоминать код карты"
                    checked={gameSettingsData.isStoredMap}
                    onChange={storeMapId}
                />
            </Form.Group>
            {children}
        </Form>
    );
};

export default GameSettingsForm;
