import Image from 'react-bootstrap/Image';

import { tilePhotos } from './tilePhotos';
import { Constants, ImagesPacksIds } from '/app/constants';

// Клетки острова: квадратная картинка, название и действие при открытии
const TileGallery = () => {
    // картинки берём из классического оформления карты
    const imagesPath = Constants.imagesPacks[ImagesPacksIds.classic];

    return (
        <div style={styles.mainContainer}>
            <div style={styles.groupContainer}>
                {/* Сетка карточек клеток */}
                <div style={styles.photosGrid}>
                    {tilePhotos.map((tile) => (
                        <div key={tile.image} style={styles.tileCard}>
                            <div style={styles.cardTop}>
                                <div style={styles.imageContainer}>
                                    <Image
                                        src={`${imagesPath}${tile.image}${Constants.defaultImageExtension}`}
                                        alt={tile.name}
                                        style={styles.tileImage}
                                    />
                                </div>
                                <h3 style={styles.tileName}>{tile.name}</h3>
                            </div>
                            <p style={styles.tileDescription}>{tile.description}</p>
                        </div>
                    ))}
                </div>
            </div>
        </div>
    );
};

const styles = {
    mainContainer: {
        maxWidth: '1200px',
        margin: '0 auto',
        padding: '10px',
        fontFamily: "'Segoe UI', Tahoma, Geneva, Verdana, sans-serif",
    },
    groupContainer: {
        marginBottom: '30px',
        backgroundColor: '#f9f3e8',
        padding: '20px',
        borderRadius: '15px',
        boxShadow: '0 4px 15px rgba(0,0,0,0.1)',
    },
    photosGrid: {
        display: 'grid',
        gridTemplateColumns: 'repeat(auto-fill, minmax(280px, 1fr))',
        gap: '25px',
        marginTop: '20px',
    },
    tileCard: {
        backgroundColor: 'white',
        border: '1px solid #ddd',
        borderRadius: '10px',
        padding: '20px',
        boxShadow: '0 2px 8px rgba(0,0,0,0.1)',
        display: 'flex',
        flexDirection: 'column' as const,
    },
    cardTop: {
        display: 'flex',
        alignItems: 'center',
        marginBottom: '15px',
    },
    imageContainer: {
        flexShrink: 0,
        marginRight: '15px',
    },
    tileImage: {
        width: '80px',
        height: '80px',
        objectFit: 'cover' as const,
        // клетка квадратная, в отличие от круглых фото жителей
        borderRadius: '8px',
        border: '1px solid #ddd',
    },
    tileName: {
        fontSize: '1.3rem',
        color: '#2c3e50',
        margin: 0,
        flex: 1,
        wordBreak: 'break-word' as const,
    },
    tileDescription: {
        fontSize: '0.95rem',
        color: '#666',
        lineHeight: '1.5',
        margin: 0,
        width: '100%',
    },
};

export default TileGallery;
