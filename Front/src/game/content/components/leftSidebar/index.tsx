import cn from 'classnames';
import { Fragment, useRef, useState } from 'react';
import { Button, Form, InputGroup, Modal } from 'react-bootstrap';
import Image from 'react-bootstrap/Image';
import { FaInfoCircle } from 'react-icons/fa';
import { useDispatch, useSelector } from 'react-redux';
import { Tooltip, TooltipRefProps } from 'react-tooltip';

import {
    chooseHumanPirate,
    getBuyTileForCoin,
    getBuyTileMovesAvailable,
    getCurrentPlayerPirates,
    getIncludeMovesWithRum,
    getPirateAutoChange,
    getRumBottles,
    getTeamCoins,
    getUserSettings,
    refreshMap,
    refreshTeamColors,
    saveMySettings,
    setBuyTileForCoin,
    setIncludeMovesWithRum,
    setPirateAutoChange,
    takeOrPutCoin,
} from '../../../redux/gameSlice';
import ArcText from './arcText';
import './leftSidebar.less';
import PirateIcon from './pirateIcon';
import { Constants, ImagesPacksIds } from '/app/constants';

function LeftSidebar() {
    const dispatch = useDispatch();
    const pirateTooltip = useRef<TooltipRefProps>(null);

    const currentPlayerPirates = useSelector(getCurrentPlayerPirates);
    const hasPirateAutoChange = useSelector(getPirateAutoChange);
    const includeMovesWithRum = useSelector(getIncludeMovesWithRum);
    const rumBottlesCount = useSelector(getRumBottles);
    const buyTileForCoin = useSelector(getBuyTileForCoin);
    const buyTileMovesAvailable = useSelector(getBuyTileMovesAvailable);
    const userSettings = useSelector(getUserSettings);
    const teamCoins = useSelector(getTeamCoins);

    const [isOpenSettings, setIsOpenSettings] = useState<boolean>(false);
    const [gameSpeed, setGameSpeed] = useState<number>(userSettings.gameSpeed || 0);
    const [hasChessBar, setHasChessBar] = useState<boolean>(userSettings.hasChessBar);

    const onClick = (girl: GamePirate) => () => dispatch(chooseHumanPirate({ pirate: girl.id }));
    const onCoinClick = (girl: GamePirate) => () => dispatch(takeOrPutCoin({ pirate: girl.id }));

    const toggleSettings = () => setIsOpenSettings((prev) => !prev);

    const pirateAutoChangeToggle = (event: { target: { checked: boolean } }) =>
        dispatch(setPirateAutoChange(event.target.checked));
    const includeMovesWithRumToggle = (event: { target: { checked: boolean } }) =>
        dispatch(setIncludeMovesWithRum(event.target.checked));
    const buyTileForCoinToggle = (event: { target: { checked: boolean } }) =>
        dispatch(setBuyTileForCoin(event.target.checked));

    const increaseSpeed = () => {
        if (gameSpeed >= 10) return;
        dispatch(
            saveMySettings({
                ...userSettings,
                gameSpeed: gameSpeed + 1,
            }),
        );
        setGameSpeed((prev) => prev + 1);
    };

    const decreaseSpeed = () => {
        if (gameSpeed <= 0) return;
        dispatch(
            saveMySettings({
                ...userSettings,
                gameSpeed: gameSpeed - 1,
            }),
        );
        setGameSpeed((prev) => prev - 1);
    };

    const switchChessBar = () => {
        dispatch(
            saveMySettings({
                ...userSettings,
                hasChessBar: !hasChessBar,
            }),
        );
        setHasChessBar((prev) => !prev);
    };

    const switchImagesPackName = (event: { target: { value: string } }) => {
        const val = Object.values(ImagesPacksIds).includes(event.target.value as ImagesPacksIds)
            ? (event.target.value as ImagesPacksIds)
            : ImagesPacksIds.classic;
        dispatch(
            saveMySettings({
                ...userSettings,
                imagesPackName: val,
            }),
        );
        dispatch(refreshMap());
    };

    const switchClassicTeamColors = () => {
        dispatch(
            saveMySettings({
                ...userSettings,
                classicTeamColors: !userSettings.classicTeamColors,
            }),
        );
        dispatch(refreshTeamColors());
    };

    const switchShowInitialCoinCells = () => {
        dispatch(
            saveMySettings({
                ...userSettings,
                showInitialCoinCells: !userSettings.showInitialCoinCells,
            }),
        );
    };

    return (
        <>
            {currentPlayerPirates &&
                currentPlayerPirates.map((girl, index) => (
                    <Fragment key={`pirate_${index}`}>
                        <PirateIcon
                            pirate={girl}
                            teamCoins={teamCoins}
                            onClick={onClick(girl)}
                            onCoinClick={onCoinClick(girl)}
                        >
                            <>
                                {girl.name && (
                                    <div className="photo-name">
                                        <ArcText text={girl.name} />
                                    </div>
                                )}
                                {girl.name && girl.description && (
                                    <FaInfoCircle id={`pirate-${index}-info`} size={12} className="photo-name-info" />
                                )}
                            </>
                        </PirateIcon>
                        {girl.name && girl.description && (
                            <Tooltip
                                ref={pirateTooltip}
                                anchorSelect={`#pirate-${index}-info`}
                                place="right"
                                content={girl.description}
                                border="1px solid black"
                                opacity={1}
                                style={{
                                    backgroundColor: 'white',
                                    color: 'black',
                                    width: '300px',
                                    zIndex: 1000,
                                }}
                                openEvents={{ mouseenter: true }}
                                closeEvents={{ mouseleave: true }}
                            />
                        )}
                    </Fragment>
                ))}

            <Form.Group controlId="formBasicCheckbox">
                <Form.Check
                    id="rum-bottle-switch"
                    className="photo-position float-end mb-3 mt-2"
                    style={{ marginLeft: 0 }}
                    type="switch"
                    label={
                        <div style={{ width: '83px' }}>
                            <Image
                                src="/pictures/rum-slim.png"
                                className={cn('rum-bottle', 'me-1', 'mt-2', {
                                    'rum-bottle-disabled': !includeMovesWithRum,
                                })}
                            />
                            x <span className="bottles-count">{rumBottlesCount}</span>
                        </div>
                    }
                    checked={includeMovesWithRum}
                    onChange={includeMovesWithRumToggle}
                />
                {buyTileMovesAvailable && (
                    <Form.Check
                        id="buy-tile-switch"
                        className="photo-position float-end mb-3"
                        type="switch"
                        label={
                            <div style={{ width: '83px' }}>
                                <Image
                                    src="/pictures/land_sale.png"
                                    className={cn('coin', 'me-1', 'mt-2', {
                                        'coin-disabled': !buyTileForCoin,
                                    })}
                                />
                            </div>
                        }
                        checked={buyTileForCoin}
                        onChange={buyTileForCoinToggle}
                    />
                )}
                <Button variant="outline-secondary" size="sm" onClick={toggleSettings}>
                    Настройки
                </Button>
            </Form.Group>
            <Modal
                className="settings-modal"
                show={isOpenSettings}
                onHide={() => setIsOpenSettings(false)}
                keyboard={false}
            >
                <Modal.Header>
                    <Modal.Title>Локальные настройки</Modal.Title>
                </Modal.Header>
                <Modal.Body>
                    <Form>
                        <Form.Group className="mb-3" controlId="images-pack-change-switch">
                            <Form.Label>Оформление карты</Form.Label>
                            <Form.Select
                                id="images-pack-change-switch"
                                name="imagesPackName"
                                value={userSettings.imagesPackName ?? ImagesPacksIds.classic}
                                onChange={switchImagesPackName}
                            >
                                {Object.keys(Constants.imagesPacks).map((it) => (
                                    <option key={it} value={it}>
                                        {it}
                                    </option>
                                ))}
                            </Form.Select>
                        </Form.Group>
                        <Form.Group className="mb-3" controlId="pirate-auto-change-switch">
                            <Form.Check
                                id="pirate-auto-change-switch"
                                type="switch"
                                label="Автовыбор персонажа"
                                checked={hasPirateAutoChange}
                                onChange={pirateAutoChangeToggle}
                            />
                        </Form.Group>
                        <Form.Group className="mb-3" controlId="chess-bar-change-switch">
                            <Form.Check
                                id="chess-bar-change-switch"
                                type="switch"
                                label="Шахматная нотация"
                                checked={hasChessBar}
                                onChange={switchChessBar}
                            />
                        </Form.Group>
                        <Form.Group className="mb-3" controlId="classic-team-colors-switch">
                            <Form.Check
                                id="classic-team-colors-switch"
                                type="switch"
                                label="Классические цвета команд"
                                checked={userSettings.classicTeamColors}
                                onChange={switchClassicTeamColors}
                            />
                        </Form.Group>
                        <Form.Group className="mb-3" controlId="initial-coin-cells-switch">
                            <Form.Check
                                id="initial-coin-cells-switch"
                                type="switch"
                                label="Показывать исходные клетки монет"
                                checked={userSettings.showInitialCoinCells}
                                onChange={switchShowInitialCoinCells}
                            />
                        </Form.Group>
                        <Form.Group className="mb-3" controlId="turn-delay-change-switch">
                            <Form.Label>Задержка хода</Form.Label>
                            <InputGroup className="mb-3" size="sm">
                                <Button variant="outline-secondary" onClick={decreaseSpeed} disabled={gameSpeed <= 0}>
                                    -
                                </Button>
                                <Form.Control value={gameSpeed / 10} readOnly />
                                <Button variant="outline-secondary" onClick={increaseSpeed} disabled={gameSpeed >= 10}>
                                    +
                                </Button>
                            </InputGroup>
                        </Form.Group>
                    </Form>
                </Modal.Body>
            </Modal>
        </>
    );
}

export default LeftSidebar;
