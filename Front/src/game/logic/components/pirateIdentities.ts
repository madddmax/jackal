import { ImageGroupsIds } from '/app/constants';
import { PiratePhotoIdentity } from '/common/types/common';

// выбор картинки пирата: для какого набора картинок команды выбрана и какая именно
interface PirateIdentityItem extends PiratePhotoIdentity {
    // при смене набора картинок команды выбор делается заново;
    // для героев не задан: их рисунки от набора не зависят
    imageGroupId?: ImageGroupsIds;
}

interface GameIdentities {
    // когда в партии последний раз выбирали картинки - по этому времени забываем старые партии
    updatedAt: number;
    // выбор по идентификатору пирата
    items: { [pirateId: string]: PirateIdentityItem };
}

type GamesIdentities = { [gameId: number]: GameIdentities };

// помним выбор только для последних партий
const MAX_GAMES = 10;

const STORAGE_KEY = 'pirateIdentities';

// sessionStorage недоступен в тестах: jest работает в node
const readGames = (): GamesIdentities => {
    if (typeof sessionStorage === 'undefined') return {};

    try {
        const games: unknown = JSON.parse(sessionStorage.getItem(STORAGE_KEY) ?? '{}');
        return games && typeof games === 'object' ? (games as GamesIdentities) : {};
    } catch {
        // хранилище не прочиталось - картинки выберем заново
        return {};
    }
};

// выбор хранился в localStorage и оставался после закрытия вкладки;
// теперь он нужен только в её пределах, поэтому старую запись оттуда убираем
const removeOldStorage = () => {
    if (typeof localStorage === 'undefined') return;

    try {
        localStorage.removeItem(STORAGE_KEY);
    } catch {
        // localStorage недоступен - старой записи в нём нет
    }
};

const writeGames = (games: GamesIdentities) => {
    if (typeof sessionStorage === 'undefined') return;

    try {
        sessionStorage.setItem(STORAGE_KEY, JSON.stringify(games));
    } catch {
        // хранилище недоступно или переполнено - до конца сеанса выбор держим в памяти
    }

    removeOldStorage();
};

// картинки и имена пиратов выбираются на клиенте случайно и на сервер не передаются;
// чтобы они не менялись при перезагрузке партии (непринятый ход, переподключение,
// обновление страницы), запоминаем выбор по идентификатору пирата до конца партии
export const pirateIdentities = {
    // загруженная партия; пока она не загружена, выбор не запоминается
    gameId: undefined as number | undefined,
    // выбор текущей партии по идентификатору пирата
    items: {} as { [pirateId: string]: PirateIdentityItem },

    // партия загружена: для другой партии берём запомненный для неё выбор,
    // для той же (непринятый ход, переподключение) память уже актуальна
    init(gameId: number | undefined) {
        if (gameId !== this.gameId) {
            this.items = gameId !== undefined ? (readGames()[gameId]?.items ?? {}) : {};
        }

        this.gameId = gameId;
    },

    // выбранная пирату раньше картинка, пока не менялся набор картинок его команды
    get(pirateId: string, imageGroupId?: ImageGroupsIds): PiratePhotoIdentity | undefined {
        const item = this.items[pirateId];
        if (!item || item.imageGroupId !== imageGroupId) return undefined;

        return { type: item.type, subtype: item.subtype, origin: item.origin };
    },

    set(pirateId: string, imageGroupId: ImageGroupsIds | undefined, photo: PiratePhotoIdentity) {
        if (this.gameId === undefined) return;

        this.items[pirateId] = { ...photo, imageGroupId };

        const games = readGames();
        games[this.gameId] = { updatedAt: Date.now(), items: this.items };
        const outdated = Object.entries(games)
            .sort((a, b) => b[1].updatedAt - a[1].updatedAt)
            .slice(MAX_GAMES);
        outdated.forEach(([gameId]) => delete games[Number(gameId)]);
        writeGames(games);
    },
};
