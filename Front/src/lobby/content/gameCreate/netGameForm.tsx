import { useState } from 'react';
import { Button } from 'react-bootstrap';
import { useDispatch, useSelector } from 'react-redux';

import { getNetGames } from '../../redux/lobbySlice';
import { NetGameInfo } from '../../types/lobbySlice';
import { Constants, ImageGroupsIds } from '/app/constants';
import { convertToGamers, convertToSettings } from '/app/global';
import { PlayerTypes } from '/common/constants';
import GameSettingsForm from '/common/content/gameSettingsForm';
import { PlayerInfo } from '/common/types/players';
import gameHub from '/game/hub/gameHub';
import { getUserSettings, saveMySettings } from '/game/redux/gameSlice';
import { GameSettingsFormData } from '/game/types/hubContracts';

const isEqualsLists = (sList: string[], rList: string[]): boolean => {
    if (sList.length !== rList.length) return false;
    for (let i = 0; i < sList.length; i++) {
        if (sList[i] !== rList[i]) return false;
    }
    return true;
};

export interface NetGameFormProps {
    netGame: NetGameInfo;
}

const NetGameForm = ({ netGame }: NetGameFormProps) => {
    const dispatch = useDispatch();

    const userSettings = useSelector(getUserSettings);
    const netGames = useSelector(getNetGames);

    const [groups, setGroups] = useState<ImageGroupsIds[]>(userSettings.groups);

    const newNetStart = () => {
        gameHub.startPublicGame(netGame.id, convertToSettings(formData));
    };

    let counter = 0;
    const allowedGamers: PlayerInfo[] = netGame.users
        .map((it) => ({ id: counter++, type: PlayerTypes.Human, userId: it.id, userName: it.login }) as PlayerInfo)
        .concat([
            { id: counter++, type: PlayerTypes.Robot, userId: 0 } as PlayerInfo,
            { id: counter++, type: PlayerTypes.Robot2, userId: 0 } as PlayerInfo,
        ]);

    const formData: GameSettingsFormData = {
        players: {
            mode:
                netGame.settings.gameMode === Constants.gameModeTypes.TwoPlayersInTeam
                    ? 8
                    : netGame.settings.players.length,
            gamers: convertToGamers(
                netGame.settings.players,
                allowedGamers,
                (
                    userSettings.players || [
                        PlayerTypes.Human,
                        PlayerTypes.Robot2,
                        PlayerTypes.Robot,
                        PlayerTypes.Robot2,
                    ]
                ).map((it) => allowedGamers.find((gm) => gm.type === it) ?? allowedGamers[0]),
            ),
            groups: groups,
        },
        allowedGamers,
        // код секретной карты занимает место номера карты
        mapId: netGame.settings.mapId ?? netGame.settings.secretMapId,
        mapSize: netGame.settings.mapSize,
        tilesPackName: netGame.settings.tilesPackName,
        isStoredMap: true,
    };

    const setFormData = (data: GameSettingsFormData) => {
        if (!isEqualsLists(groups, data.players.groups)) {
            saveToLocalStorage(data.players.groups);
            setGroups(data.players.groups);
        }
        const curGame = netGames.find((it) => it.id === netGame?.id);
        if (curGame?.isCreator) {
            gameHub.netChange(netGame?.id, convertToSettings(data));
        }
    };

    const saveToLocalStorage = (grps: ImageGroupsIds[]) => {
        dispatch(
            saveMySettings({
                ...userSettings,
                groups: grps,
            }),
        );
    };

    return (
        <GameSettingsForm
            id={netGame.id}
            viewers={netGame.users}
            isPublic
            isEditGroupsOnly={!netGame.isCreator}
            onSecretMap={() => gameHub.netSecret(netGame.id)}
            gameSettingsData={formData}
            setGameSettingsData={setFormData}
        >
            <>
                {netGame.isCreator && (
                    <Button variant="primary" type="submit" onClick={newNetStart}>
                        Начать
                    </Button>
                )}
            </>
        </GameSettingsForm>
    );
};

export default NetGameForm;
