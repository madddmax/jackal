export interface GameStartResponse {
    gameId: number;
    gameMode?: string;
    tilesPackName: string;
    // номер карты; отсутствует, пока секретная карта не раскрыта
    mapId?: number;
    // код секретной карты, пока партия не окончена
    secretMapId?: string;
    map: GameMapResponse;
    teams: GameTeamResponse[];
    pirates: GamePirate[];
    moves: GameMove[];
    stats: GameStat;
    // ответ старого сервера очков не несёт - блок команд появляется с первым ходом
    teamScores?: GameScore[];
}

export interface GameTurnResponse {
    // партия, к которой относится ход; ответ старого сервера его не несёт
    gameId?: number;
    changes: CellDiffResponse[];
    pirates: GamePirate[];
    pirateChanges: PirateDiffResponse[];
    moves: GameMove[];
    stats: GameStat;
    teamScores?: GameScore[];
    // номер карты; приходит только с последним ходом партии - с ним раскрывается секретная карта
    mapId?: number;
}

export interface GameMapResponse {
    changes: CellDiffResponse[];
    height: number;
    width: number;
}

interface CellDiffResponse {
    tileType: string;
    rotate: number;
    levels: LevelInfoResponse[];
    x: number;
    y: number;
    // сколько монет лежало на клетке в начале игры; ответ старого сервера их не несёт
    initialCoins?: number;
    initialBigCoins?: number;
}

export interface LevelInfoResponse {
    level: number;
    coins: number;
    bigCoins: number;
}

export interface GameTeamResponse {
    id: number;
    isCurrentUser?: boolean; // TODO: это поле вычисляемое на фронте
    name: string;
    coins: number;
    isHuman: boolean;
    userId: number;
    ship: {
        x: number;
        y: number;
    };
}

export interface GameStatisticsResponse {
    stats: GameStat;
    teamScores?: GameScore[];
}

export interface GamePirateChangesResponse {
    changes: PirateDiffResponse[];
    moves: GameMove[];
}

// событие хода в очереди анимации: изменения и партия, к которой они относятся
export interface GameTurnQueueItem {
    // сервер называет партию в ответе, ответ без неё считаем относящимся к текущей на момент получения
    gameId?: number;
    // номер загрузки партии, во время которого событие получено
    seq?: number;
    data: GameTurnResponse;
}

interface PirateDiffResponse extends GamePiratePosition {
    type: string;
    teamId: number;
    isAlive?: boolean;
    isDrunk?: boolean;
    isInTrap?: boolean;
    isInHole?: boolean;
    isFallen?: boolean;
}
