import reducer, { getColorScheme, setColorScheme, setNextColorScheme } from './commonSlice';

const getInitialState = () => ({ common: reducer(undefined, { type: 'unknown' }) });

describe('commonSlice', () => {
    describe('colorScheme', () => {
        it('по умолчанию используется схема warm', () => {
            expect(getColorScheme(getInitialState())).toBe('warm');
        });

        it('setColorScheme переключает схему на lightgray', () => {
            const state = reducer(getInitialState().common, setColorScheme('lightgray'));

            expect(getColorScheme({ common: state })).toBe('lightgray');
        });

        it('setColorScheme возвращает схему warm', () => {
            const lightgrayState = reducer(getInitialState().common, setColorScheme('lightgray'));
            const state = reducer(lightgrayState, setColorScheme('warm'));

            expect(getColorScheme({ common: state })).toBe('warm');
        });

        // классическая, тёплая, холодная, тёмная - и по кругу обратно в классическую
        it('setNextColorScheme переключает схемы по кругу: warm, cold, dark, lightgray, warm', () => {
            let state = getInitialState().common;
            expect(getColorScheme({ common: state })).toBe('warm');

            state = reducer(state, setNextColorScheme());
            expect(getColorScheme({ common: state })).toBe('cold');

            state = reducer(state, setNextColorScheme());
            expect(getColorScheme({ common: state })).toBe('dark');

            state = reducer(state, setNextColorScheme());
            expect(getColorScheme({ common: state })).toBe('lightgray');

            state = reducer(state, setNextColorScheme());
            expect(getColorScheme({ common: state })).toBe('warm');
        });
    });
});
