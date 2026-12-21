import fs from 'fs';
import path from 'path';

import { tilePhotos } from './tilePhotos';
import { Constants, ImagesPacksIds } from '/app/constants';

// классическое оформление карты - в его папке лежат картинки клеток вкладки «Описание клеток»
const FIELDS_PATH = path.join(__dirname, '../../../../public/fields');

describe('tilePhotos', () => {
    test('Картинка каждой клетки лежит в классическом оформлении карты', () => {
        const files = new Set(fs.readdirSync(FIELDS_PATH));

        const classicSettings: AppTilesSettings = Constants.imagesPackTiles[ImagesPacksIds.classic];

        const missing = tilePhotos
            .filter((tile) => {
                const ext = classicSettings[tile.image]?.extension ?? Constants.defaultImageExtension;
                const index = classicSettings[tile.image]?.variantsCount ? '_1' : '';
                return !files.has(tile.image + index + ext);
            })
            .map((tile) => tile.image);

        expect(missing).toEqual([]);
    });

    test('Названия и картинки клеток не повторяются', () => {
        const names = tilePhotos.map((tile) => tile.name);
        const images = tilePhotos.map((tile) => tile.image);

        expect(new Set(names).size).toBe(names.length);
        expect(new Set(images).size).toBe(images.length);
    });
});
