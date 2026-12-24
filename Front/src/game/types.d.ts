import { ImageGroupsIds, ImagesPacksIds } from '/app/constants';
import { GameLevel } from '/game/types/gameContent';

export interface GameState {
    stat?: GameStat;
    teamScores?: GameScore[];
    mapForecasts?: GameForecast[];
    hasPirateAutoChange: boolean;
    includeMovesWithRum: boolean;
    buyTileForCoin: boolean;

    gameSettings: GameStateSettings;
    userSettings: BrowserStorage;
    fields: FieldState[][];
    pirates?: GamePirate[];
    lastMoves: GameMove[];
    teams: TeamState[];
    currentHumanTeamId: number;
    highlight_x: number;
    highlight_y: number;
}

export interface GameStateSettings {
    gameId?: number;
    gameMode?: string;
    // номер карты или код секретной карты, пока партия не окончена
    mapId?: number | string;
    mapSize?: number;
    cellSize: number;
    pirateSize: number;
    tilesPackName?: string;

    tilesPackNames: string[];
}

export interface BrowserStorage {
    groups: ImageGroupsIds[];
    players?: string[];
    playersMode?: number;
    mapSize: number;
    hasChessBar: boolean;
    mapId?: number;
    imagesPackName: ImagesPacksIds;
    tilesPackName?: string;
    gameSpeed: number;
    classicTeamColors: boolean;
    showInitialCoinCells: boolean;
}

export interface TeamState {
    id: number;
    isCurrentUser?: boolean;
    activePirate: string;
    name: string;
    backColor: string;
    imageGroupId: ImageGroupsIds;
    isHuman: boolean;
}

export interface GamePlace {
    cell: FieldState;
    level: GameLevel;
}

export interface FieldState {
    tileType: string;
    image?: string;
    rotate?: number;
    // сколько монет лежало на клетке в начале игры
    initialCoins?: number;
    initialBigCoins?: number;
    levels: GameLevel[];
    availableMoves: AvailableMove[];
    highlight?: boolean;
    dark?: boolean;
}

export interface AvailableMove {
    num: number;
    isRespawn: boolean;
    isQuakeBegin: boolean;
    isQuakeEnd: boolean;
    isLighthouse: boolean;
    isRumBottle?: boolean;
    isRumOnMissioner?: boolean;
    isRumOnFriday?: boolean;
    isBuyTile?: boolean;
    // отказ от полета - пират остается на клетке самолета
    isAirplaneStay?: boolean;
    // ход заканчивается гибелью пирата - подтверждаем черепом;
    // признак сервер даёт по героям, здесь он взят для активного пирата
    isDeath?: boolean;
    // Пятница или миссионер, на которого тратится ром - на клетке их может быть несколько
    targetPirateId?: string;
    pirateId: string;
    prev?: {
        x: number;
        y: number;
    };
    // уровень клетки, на который приводит ход
    level: number;
    isShipMoving: boolean;
}

export interface HighlightHumanMovesActionProps {
    moves?: GameMove[];
}

export interface ChooseHumanPirateActionProps {
    pirate: string;
}

export interface TakeOrPutCoinActionProps {
    pirate: string;
}

export interface ChangeTeamImageGroupActionProps {
    teamId: number;
    imageGroupId: ImageGroupsIds;
}
