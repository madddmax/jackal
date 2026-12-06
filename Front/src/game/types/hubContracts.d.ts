import { PlayerInfo, PlayersInfo } from '/common/types/players';

export interface makeGameMoveRequestProps {
    gameId: number;
    moveNum: number;
    pirateId: string;
    turnNumber?: number;
}

export interface GameSettingsFormData {
    players: PlayersInfo;
    allowedGamers: PlayerInfo[];
    // номер карты или код секретной карты вида secret-N
    mapId?: number | string;
    mapSize: number;
    tilesPackName?: string;
    isStoredMap: boolean;
}

export interface GameSettings {
    players: GamePlayer[];
    mapId?: number;
    // код секретной карты вместо номера: номер знает только сервер
    secretMapId?: string;
    mapSize: number;
    tilesPackName?: string;
    gameMode?: string;
    piratesPerPlayer?: number;
}

export interface GamePlayer {
    userId: number;
    type: string;
    position: string;
}
