import { Constants, ImageGroupsIds, ImagesPacksIds } from './constants';
import { getAnotherRandomValue, getRandomMapId, getTileImage } from './global';
import { PiratePhotoIdentity } from '/common/types/common';

interface GroupTest {
    photo?: PiratePhotoIdentity;
}

describe('global functions tests', () => {
    test('Подбираем разных пираток', () => {
        const groupPhotos = [
            {
                subTypeCount: 1,
            },
            {
                subTypeCount: 1,
            },
            {
                subTypeCount: 1,
            },
            {
                subTypeCount: 1,
            },
        ];
        const girls: GroupTest[] = [{}, {}, {}];
        girls.forEach((it) => {
            it.photo = getAnotherRandomValue(
                groupPhotos,
                girls.filter((pr) => pr.photo && pr.photo.type > 0).map((pr) => pr.photo!.type) ?? [],
            );
        });

        let old = 0;
        girls
            .map((it) => it.photo?.type)
            .sort()
            .forEach((it) => {
                expect(it).not.toEqual(old);
                old = it!;
            });

        girls.push({
            photo: getAnotherRandomValue(
                groupPhotos,
                girls.filter((pr) => pr.photo && pr.photo.type > 0).map((pr) => pr.photo?.type ?? 0) ?? [],
            ),
        });

        expect(girls.map((it) => it.photo?.type).sort()).toEqual([1, 2, 3, 4]);
    });

    test('Подбираем разных пираток 2', () => {
        const group = Constants.imageGroups[ImageGroupsIds.reAnime];
        const girls: GroupTest[] = [{}, {}, {}];
        girls.forEach((it) => {
            it.photo = getAnotherRandomValue(
                group.photos,
                girls.filter((pr) => pr.photo && pr.photo.type > 0).map((pr) => pr.photo?.type ?? 0) ?? [],
            );
        });

        let old = 0;
        girls
            .map((it) => it.photo?.type)
            .sort()
            .forEach((it) => {
                expect(it).not.toEqual(old);
                old = it!;
            });
    });
});

describe('getTileImage tests', () => {
    const gameId = 77;

    // рисунки пустой клетки в оформлении на карте 11x11
    const emptyImages = (pack: ImagesPacksIds, id: number = gameId): string[][] => {
        const rows: string[][] = [];
        for (let y = 0; y < 11; y++) {
            rows.push(Array.from({ length: 11 }, (_, x) => getTileImage(pack, 'empty', x, y, id)));
        }
        return rows;
    };

    test.each(Object.values(ImagesPacksIds))(
        'В оформлении %s пустая клетка получает одну из четырёх картинок',
        (pack) => {
            const packTiles: AppTilesSettings = Constants.imagesPackTiles[pack];
            const ext = packTiles['empty']?.extension ?? Constants.defaultImageExtension;

            const images = emptyImages(pack).flat();

            expect([...new Set(images)].sort()).toEqual(
                ['empty_1', 'empty_2', 'empty_3', 'empty_4'].map((it) => Constants.imagesPacks[pack] + it + ext).sort(),
            );
        },
    );

    test('Рисунок клетки не случайный: тот же результат при повторном вызове', () => {
        const random = jest.spyOn(Math, 'random');

        expect(getTileImage(ImagesPacksIds.classic, 'empty', 3, 4, gameId)).toEqual(
            getTileImage(ImagesPacksIds.classic, 'empty', 3, 4, gameId),
        );
        expect(random).not.toHaveBeenCalled();

        random.mockRestore();
    });

    test('Рисунок зависит от координат клетки и от номера партии', () => {
        const images = emptyImages(ImagesPacksIds.classic);

        // в одной партии клетки разные
        expect(new Set(images.flat()).size).toBe(4);
        // в другой партии сочетание другое
        expect(emptyImages(ImagesPacksIds.classic, gameId + 1)).not.toEqual(images);
    });

    // смена формулы перерисовала бы карты во всех партиях
    test('Формула закреплена: партия 1, клетка (0, 10) и клетка (3, 0)', () => {
        const packTiles = Constants.imagesPackTiles[ImagesPacksIds.classic];
        const ext = packTiles['empty']?.extension ?? Constants.defaultImageExtension;
        expect(getTileImage(ImagesPacksIds.classic, 'empty', 0, 10, 1)).toEqual('/fields/empty_4' + ext);
        expect(getTileImage(ImagesPacksIds.classic, 'empty', 3, 0, 1)).toEqual('/fields/empty_2' + ext);
    });

    test('Клетка без вариантов - одна картинка', () => {
        expect(getTileImage(ImagesPacksIds.space, 'forest', 2, 3, gameId)).toEqual('/fields_space/forest.png');
    });

    test('Без номера партии рисунок тот же, что с нулевым номером', () => {
        // в конструкторе карт документации номера партии нет
        expect(getTileImage(ImagesPacksIds.classic, 'empty', 5, 6)).toEqual(
            getTileImage(ImagesPacksIds.classic, 'empty', 5, 6, 0),
        );
    });
});

describe('getRandomMapId tests', () => {
    test('Номер карты - целое число от 0 до int32.MaxValue', () => {
        const mapIds = Array.from({ length: 100 }, () => getRandomMapId());

        mapIds.forEach((it) => {
            expect(Number.isInteger(it)).toBe(true);
            expect(it).toBeGreaterThanOrEqual(0);
            expect(it).toBeLessThanOrEqual(2147483647);
        });
        // номера разные, а не одно и то же число
        expect(new Set(mapIds).size).toBeGreaterThan(1);
    });

    test('Границы диапазона: 0 и int32.MaxValue', () => {
        const getRandomValues = jest.spyOn(crypto, 'getRandomValues');
        const nextRandom = (value: number) =>
            getRandomValues.mockImplementationOnce(((array: Uint32Array) => {
                array[0] = value;
                return array;
            }) as typeof crypto.getRandomValues);

        nextRandom(0);
        expect(getRandomMapId()).toBe(0);

        // старший бит отбрасывается: максимум беззнакового 32-битного числа даёт int32.MaxValue
        nextRandom(0xffffffff);
        expect(getRandomMapId()).toBe(2147483647);

        // число со старшим битом не становится отрицательным
        nextRandom(0x80000000);
        expect(getRandomMapId()).toBe(1073741824);

        getRandomValues.mockRestore();
    });
});
