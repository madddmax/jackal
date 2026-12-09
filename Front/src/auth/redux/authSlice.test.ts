import reducer, { checkAuth, setAuth } from './authSlice';
import { axiosInstance } from '/common/sagas';

// common/sagas импортирует authSlice по алиасу /auth, которого нет в конфиге Jest, -
// подменяем экземпляром axios без заголовков, как после загрузки страницы без токена.
// jest.mock поднимается выше импортов
jest.mock('/common/sagas', () => {
    const axios = jest.requireActual<typeof import('axios')>('axios').default;
    return { axiosInstance: axios.create({ baseURL: 'http://localhost:5130/api/' }) };
});

// заголовок, который axios отправит в запросе
const getSentAuthorization = async (): Promise<string | null> => {
    const originalAdapter = axiosInstance.defaults.adapter;
    let sent: string | null = null;
    axiosInstance.defaults.adapter = async (config) => {
        const value: unknown = config.headers.get('Authorization');
        sent = typeof value === 'string' ? value : null;
        return { data: {}, status: 200, statusText: 'OK', headers: {}, config };
    };

    try {
        await axiosInstance({ url: 'v1/auth/check', method: 'post', data: {} });
    } finally {
        axiosInstance.defaults.adapter = originalAdapter;
    }
    return sent;
};

// в Jest нет localStorage - хранилище в памяти
const createStorage = () => {
    const storage: Record<string, unknown> = {};
    storage.removeItem = (key: string) => {
        delete storage[key];
    };
    return storage;
};

describe('authSlice', () => {
    let storage: ReturnType<typeof createStorage>;

    beforeEach(() => {
        storage = createStorage();
        (globalThis as unknown as { localStorage: Storage }).localStorage = storage as unknown as Storage;
    });

    afterEach(() => {
        delete (globalThis as unknown as { localStorage?: unknown }).localStorage;
        delete axiosInstance.defaults.headers.common['Authorization'];
    });

    describe('заголовок авторизации', () => {
        test('После входа запросы идут с токеном и префиксом Bearer', async () => {
            reducer(undefined, setAuth({ token: 'new.token.sig', isAuthorised: true }));

            expect(await getSentAuthorization()).toBe('Bearer new.token.sig');
            expect(storage.auth).toBe('new.token.sig');
        });

        test('После выхода токен и заголовок удаляются', async () => {
            reducer(undefined, setAuth({ token: 'new.token.sig', isAuthorised: true }));

            reducer(undefined, setAuth({ isAuthorised: false }));

            expect(await getSentAuthorization()).toBeNull();
            expect(storage.auth).toBeUndefined();
        });
    });

    describe('состояние', () => {
        test('Вход сохраняет пользователя', () => {
            const user = { id: 3, login: 'jack', rank: 'Peasant' };

            const state = reducer(undefined, setAuth({ token: 'new.token.sig', user, isAuthorised: true }));

            expect(state.isAuthorised).toBe(true);
            expect(state.user).toBe(user);
        });

        test('Неудачная проверка снимает авторизацию и пользователя', () => {
            const user = { id: 3, login: 'jack', rank: 'Peasant' };
            const loggedIn = reducer(undefined, setAuth({ token: 'new.token.sig', user, isAuthorised: true }));

            const state = reducer(loggedIn, checkAuth({ isAuthorised: false }));

            expect(state.isAuthorised).toBe(false);
            expect(state.user).toBeUndefined();
        });
    });
});
