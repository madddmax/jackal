import CellPhoto from './cellPhoto';
import { Constants, ImagesPacksIds } from '/app/constants';
import { FieldState } from '/game/types';

interface CellProps {
    row: number;
    col: number;
    cellSize: number;
    imageName: string;
    imagesPackName: ImagesPacksIds;
    onClick: (img: string | undefined) => void;
}

const Cell = ({ row, col, onClick, cellSize, imageName, imagesPackName }: CellProps) => {
    const field: FieldState = {
        tileType: imageName,
        // каждой клетке - свой файл: варианты рисунка (empty, empty_2) показываем отдельными клетками,
        // поэтому случайный выбор варианта по координатам из getTileImage здесь не подходит
        image: `${Constants.imagesPacks[imagesPackName]}${imageName}`,
        levels: [
            {
                info: {
                    level: 0,
                    coins: 0,
                    bigCoins: 0,
                },
                pirates: {
                    coins: 0,
                    bigCoins: 0,
                },
            },
        ],
        availableMoves: [],
    };

    return <CellPhoto row={row} col={col} cellSize={cellSize} field={field} onClick={onClick} />;
};

export default Cell;
