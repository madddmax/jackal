import docsLogic from './docsLogic';

describe('docsLogic tests', () => {
    test('Генерация всех вариантов одного тайла', () => {
        expect(docsLogic.GetTileVariants('empty', 4)).toEqual(['empty_1', 'empty_2', 'empty_3', 'empty_4']);
    });
});
