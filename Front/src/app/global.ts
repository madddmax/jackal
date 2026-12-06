import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import dayjs from 'dayjs';
import { NavigateFunction } from 'react-router-dom';

import config from './config';
import { Constants, ImagesPacksIds } from './constants';
import { PirateIdentity, PiratePhotoIdentity } from '/common/types/common';
import { PlayerInfo, PlayersInfo } from '/common/types/players';
import { GamePlayer, GameSettings, GameSettingsFormData } from '/game/types/hubContracts';

export const uuidGen = () => {
    return '10000000-1000-4000-8000-100000000000'.replace(/[018]/g, (c) =>
        (+c ^ (crypto.getRandomValues(new Uint8Array(1))[0] & (15 >> (+c / 4)))).toString(16),
    );
};

// случайный номер карты: 0..int32.MaxValue без отрицательных чисел, как Random.Next() на сервере;
// старший бит отбрасывается, поэтому в номере 31 бит
export const getRandomMapId = (): number => crypto.getRandomValues(new Uint32Array(1))[0] >>> 1;

export const getRandomValues = (min: number, max: number, count: number): number[] => {
    if (max - min + 1 < count) return [];

    const arr = [] as number[];
    while (arr.length < count) {
        const x = Math.floor(Math.random() * (max - min + 1) + min);
        if (!arr.includes(x)) {
            arr.push(x);
        }
    }
    return arr;
};

export const getAnotherRandomValue = (photos: PirateIdentity[], except: number[]): PiratePhotoIdentity => {
    if (photos.length <= except.length) return { type: 1, subtype: 1, origin: 1 };

    let num = except.length > 0 ? except[0] : 1;
    while (except.includes(num)) {
        num = Math.floor(Math.random() * photos.length + 1);
    }

    if (photos.length > 0 && photos[num - 1].subTypeCount > 1) {
        let subnum = Math.floor(Math.random() * photos[num - 1].subTypeCount + 1);
        return { type: num, subtype: subnum, origin: num * 10 + subnum };
    }

    return { type: num, subtype: num, origin: num };
};

export interface fromNowStruct {
    value: number;
    unit: string;
    color: string;
}

export const fromNow = (ts: number) => {
    let inSec = Math.abs(dayjs(ts * 1000).diff(new Date(), 's'));
    if (inSec < 60) {
        return {
            value: inSec,
            unit: 'с',
            color: 'green',
        };
    }
    inSec = Math.ceil(inSec / 60);
    return {
        value: inSec,
        unit: 'м',
        color: inSec < 3 ? 'orange' : 'red',
    };
};

export const debugLog = (message?: unknown, ...optionalParams: unknown[]) => {
    if (config.HasDebug) console.log(message, optionalParams);
};

interface History {
    navigate?: NavigateFunction;
}

export const history: History = {};

export const hubConnection = new HubConnectionBuilder()
    .withUrl(config.HubApi, { accessTokenFactory: () => localStorage.auth })
    .withAutomaticReconnect()
    .configureLogging(LogLevel.Information)
    .build();

const convertToPlayers = (data: PlayersInfo): GamePlayer[] => {
    const { mode, gamers } = data;

    if (mode == 1) return [{ userId: gamers[0].userId, type: gamers[0].type, position: Constants.positions[0] }];
    else if (mode == 2)
        return [
            { userId: gamers[0].userId, type: gamers[0].type, position: Constants.positions[0] },
            { userId: gamers[2].userId, type: gamers[2].type, position: Constants.positions[2] },
        ];
    else
        return gamers.map((it, index) => ({
            userId: it.userId,
            type: it.type,
            position: Constants.positions[index],
        }));
};

export const convertToSettings = (data: GameSettingsFormData): GameSettings => ({
    players: convertToPlayers(data.players),
    // секретная карта задаётся кодом вместо номера
    mapId: typeof data.mapId === 'number' ? data.mapId : undefined,
    secretMapId: typeof data.mapId === 'string' ? data.mapId : undefined,
    mapSize: data.mapSize,
    tilesPackName: data.tilesPackName,
    gameMode: data.players.mode == 8 ? Constants.gameModeTypes.TwoPlayersInTeam : Constants.gameModeTypes.FreeForAll,
});

export const convertToGamers = (data: GamePlayer[], gamers: PlayerInfo[], defaults: PlayerInfo[]): PlayerInfo[] => {
    if (data.length == 1) return data.map((it) => getGamerByPlayer(it, gamers)).concat(defaults.slice(1));
    if (data.length == 2) {
        return [getGamerByPlayer(data[0], gamers), defaults[1], getGamerByPlayer(data[1], gamers), defaults[3]];
    } else return data.map((it) => getGamerByPlayer(it, gamers));
};

const getGamerByPlayer = (man: GamePlayer, gamers: PlayerInfo[]) => {
    return man.userId > 0
        ? (gamers.find((gm) => gm.userId === man.userId) ?? gamers[0])
        : (gamers.find((gm) => gm.type === man.type.toLocaleLowerCase()) ?? gamers[0]);
};

// перемешивание битов числа (MurmurHash3): соседние клетки и соседние партии
// дают независимые комбинации битов, поэтому узора на карте не видно
const mixBits = (value: number): number => {
    let mixed = value | 0;
    mixed = Math.imul(mixed ^ (mixed >>> 16), 0x85ebca6b);
    mixed = Math.imul(mixed ^ (mixed >>> 13), 0xc2b2ae35);
    return (mixed ^ (mixed >>> 16)) >>> 0;
};

// имена файлов вариантов рисунка клетки: первый - без номера, остальные с _2, _3 и т.д.
// (empty.png, empty_2.png, empty_3.png, empty_4.png)
export const getTileVariants = (tileType: string, variants: number): string[] =>
    Array.from({ length: variants }, (_, index) => (index === 0 ? tileType : `${tileType}_${index + 1}`));

// рисунок клетки: вариант выбирается не случайно, а по координатам и номеру партии,
// поэтому у всех игроков и при перезагрузке партии картинка одна и та же;
// номера партии нет в конструкторе карт документации
export const getTileImage = (
    imagesPackName: ImagesPacksIds,
    tileType: string,
    x: number,
    y: number,
    gameId?: number,
): string => {
    const pack = Constants.imagesPacks[imagesPackName];
    const tileVariants: { [tileType: string]: number } = Constants.imagesPackTiles[imagesPackName];
    const variants = tileVariants[tileType];
    if (!variants) return `${pack}${tileType}.png`;

    const seed = Math.imul(x, 0x9e3779b1) ^ Math.imul(y, 0x85ebca77) ^ Math.imul(gameId ?? 0, 0xc2b2ae35);
    return `${pack}${getTileVariants(tileType, variants)[mixBits(seed) % variants]}.png`;
};
