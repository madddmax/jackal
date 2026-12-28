import reducer, { getColorScheme, setColorScheme, setNextColorScheme } from './commonSlice';

const getInitialState = () => ({ common: reducer(undefined, { type: 'unknown' }) });

describe('commonSlice', () => {
    describe('colorScheme', () => {
        it('по умолчанию используется тема warm', () => {
            expect(getColorScheme(getInitialState())).toBe('warm');
        });

        it('setColorScheme переключает тему на light', () => {
            const state = reducer(getInitialState().common, setColorScheme('light'));

            expect(getColorScheme({ common: state })).toBe('light');
        });

        it('setColorScheme возвращает тему warm', () => {
            const lightState = reducer(getInitialState().common, setColorScheme('light'));
            const state = reducer(lightState, setColorScheme('warm'));

            expect(getColorScheme({ common: state })).toBe('warm');
        });

        // светлая, тёплая, холодная, тёмная - и по кругу обратно в светлую
        it('setNextColorScheme переключает темы по кругу: warm, cold, dark, light, warm', () => {
            let state = getInitialState().common;
            expect(getColorScheme({ common: state })).toBe('warm');

            state = reducer(state, setNextColorScheme());
            expect(getColorScheme({ common: state })).toBe('cold');

            state = reducer(state, setNextColorScheme());
            expect(getColorScheme({ common: state })).toBe('dark');

            state = reducer(state, setNextColorScheme());
            expect(getColorScheme({ common: state })).toBe('light');

            state = reducer(state, setNextColorScheme());
            expect(getColorScheme({ common: state })).toBe('warm');
        });
    });
});
