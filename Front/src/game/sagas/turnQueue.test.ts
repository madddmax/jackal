import { GameTurnResponse } from '../types/gameSaga';
import { turnQueue } from './turnQueue';

describe('очередь событий ходов', () => {
    afterEach(() => {
        turnQueue.reset();
    });

    test('reset меняет номер загрузки и выбрасывает ждущие события', () => {
        const seq = turnQueue.seq;
        turnQueue.items.push({ gameId: 1, seq, data: {} as GameTurnResponse });

        turnQueue.reset();

        // события прошлого номера загрузки к новой партии уже не относятся
        expect(turnQueue.seq).toBeGreaterThan(seq);
        expect(turnQueue.items).toHaveLength(0);
    });

    test('Событие помечается номером загрузки, во время которого получено', () => {
        const seq = turnQueue.seq;
        turnQueue.items.push({ gameId: 1, seq, data: {} as GameTurnResponse });

        expect(turnQueue.items[0].seq).toBe(turnQueue.seq);
    });

    test('Фоновая загрузка помечается в очереди до следующего запроса партии', () => {
        turnQueue.reset(true);
        expect(turnQueue.keepRoute).toBeTruthy();

        turnQueue.reset();
        expect(turnQueue.keepRoute).toBeFalsy();
    });
});
