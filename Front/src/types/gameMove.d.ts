interface GameMove {
    moveNum: number;
    from: GameMovePosition;
    to: GameMovePosition;
    prev?: {
        x: number;
        y: number;
    };
    isShipMoving: boolean;
    withCoin: boolean;
    withBigCoin: boolean;
    withRumBottle: boolean;
    withRumOnMissioner: boolean;
    withRumOnFriday: boolean;
    withRespawn: boolean;
    withLighthouse: boolean;
    withQuakeFirst: boolean;
    withQuakeLast: boolean;
    withCannabis: boolean;
    withBuyTile: boolean;
    withAirplaneStay: boolean;
    // Пятница или миссионер, на которого тратится ром - на клетке их может быть несколько
    targetPirateId?: string;
    // герои, для которых ход заканчивается гибелью (шаг на людоеда, на чужой корабль,
    // встреча Пятницы с миссионером) - с одной клетки ход могут делать разные герои
    deathPirateIds?: string[];
}

interface GameMovePosition {
    pirateIds: string[];
    level: number;
    x: number;
    y: number;
}
