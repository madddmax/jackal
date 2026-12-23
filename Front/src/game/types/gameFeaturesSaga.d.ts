export interface CheckMapRequest {
    // номер карты или код секретной карты вида secret-N
    mapId?: number | string;
    mapSize: number;
    tilesPackName?: string;
}

export interface CheckMapResponse {
    direction: string;
    difficulty: string;
    difficultyPoints: number;
}
