import cn from 'classnames';
import Image from 'react-bootstrap/Image';

import './pirateIcon.less';

interface PirateProps {
    pirate: GamePirate;
    teamCoins: number;
    onClick: () => void;
    onCoinClick: () => void;
    children: React.ReactElement;
}

const calcDivHeight = (coins: number): number => (coins * 3 >= 50 ? 50 : coins * 3);

const PirateIcon = ({ pirate, teamCoins, onClick, onCoinClick, children }: PirateProps) => {
    const isDisabled = pirate.isDrunk || pirate.isInTrap || pirate.isInHole;
    let coinImg = '/pictures/ruble.png';
    if (pirate.isDrunk) coinImg = '/pictures/rum.png';
    if (pirate.withBigCoin) coinImg = '/pictures/gold_ruble.png';

    return (
        <div className="photo-position">
            <Image
                src={`/pictures/${pirate.photo}`}
                className={cn('photo', {
                    'photo-active': pirate.isActive || false,
                })}
                style={{
                    filter: isDisabled ? 'grayscale(100%)' : undefined,
                    cursor: isDisabled ? 'default' : 'pointer',
                    height: pirate.sized ? `${100 + calcDivHeight(teamCoins)}px` : undefined,
                    transition: 'height 0.3s ease',
                }}
                onClick={onClick}
            />
            {children}
            {(pirate.withCoin !== undefined || pirate.withBigCoin !== undefined || pirate.isDrunk) && (
                <>
                    <Image
                        src={coinImg}
                        roundedCircle
                        className={cn({
                            moneta: !pirate.isDrunk,
                            rum: pirate.isDrunk,
                        })}
                        style={{
                            top: pirate.sized
                                ? `${(pirate.isDrunk ? 20 : 60) + calcDivHeight(teamCoins)}px`
                                : undefined,
                        }}
                        onClick={onCoinClick}
                    />
                    {!pirate.withCoin && !pirate.withBigCoin && !pirate.isDrunk && (
                        <Image
                            src="/pictures/cross-linear-icon.png"
                            roundedCircle
                            className={cn('moneta')}
                            style={{
                                top: pirate.sized ? `${60 + calcDivHeight(teamCoins)}px` : undefined,
                            }}
                            onClick={onCoinClick}
                        />
                    )}
                </>
            )}
        </div>
    );
};

export default PirateIcon;
