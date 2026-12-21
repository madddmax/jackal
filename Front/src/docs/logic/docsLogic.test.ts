import docsLogic from './docsLogic';

describe('docsLogic tests', () => {
    test('Генерация всех вариантов одного тайла', () => {
        expect(docsLogic.GetTileVariants('empty', 4, '.png')).toEqual([
            'empty_1.png',
            'empty_2.png',
            'empty_3.png',
            'empty_4.png',
        ]);
    });
});
