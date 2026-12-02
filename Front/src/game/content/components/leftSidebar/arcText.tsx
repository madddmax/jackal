import { useId } from 'react';

import './arcText.less';

const TEXT_ARC = 'M -10 -10 A 50 45 0 0 0 110 -10';
const MIN_FONT_SIZE = 8;
const MAX_FONT_SIZE = 18;
const TEXT_WIDTH = 150;
const AVERAGE_CHAR_WIDTH = 0.55;

interface ArcTextProps {
    text: string;
}

const ArcText = ({ text }: ArcTextProps) => {
    const pathId = `arc-${useId().replace(/:/g, '')}`;
    const fontSize = Math.min(MAX_FONT_SIZE, TEXT_WIDTH / (text.length * AVERAGE_CHAR_WIDTH));

    return (
        <svg className="arc-text" viewBox="0 0 100 55" role="img" aria-label={text}>
            <defs>
                <path id={pathId} d={TEXT_ARC} />
            </defs>
            <text
                className="arc-text__text"
                textAnchor="middle"
                style={{ fontSize: Math.max(MIN_FONT_SIZE, fontSize) }}
            >
                <textPath href={`#${pathId}`} startOffset="50%" letter-spacing="1.5">
                    {text}
                </textPath>
            </text>
        </svg>
    );
};

export default ArcText;
