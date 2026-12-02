import reducer, { getColorScheme, setColorScheme } from './commonSlice';

const getInitialState = () => ({ common: reducer(undefined, { type: 'unknown' }) });

describe('commonSlice', () => {
    describe('colorScheme', () => {
        it('по умолчанию используется схема linen', () => {
            expect(getColorScheme(getInitialState())).toBe('linen');
        });

        it('setColorScheme переключает схему на lightgray', () => {
            const state = reducer(getInitialState().common, setColorScheme('lightgray'));

            expect(getColorScheme({ common: state })).toBe('lightgray');
        });

        it('setColorScheme возвращает схему linen', () => {
            const lightgrayState = reducer(getInitialState().common, setColorScheme('lightgray'));
            const state = reducer(lightgrayState, setColorScheme('linen'));

            expect(getColorScheme({ common: state })).toBe('linen');
        });
    });
});
