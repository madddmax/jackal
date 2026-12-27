import { TeamGroup } from '../gameLogic.types';
import { pirateIdentities } from './pirateIdentities';
import { Constants, ImageGroupsIds } from '/app/constants';
import { getAnotherRandomValue } from '/app/global';
import { PirateIdentity, PiratePhotoIdentity } from '/common/types/common';

export interface InitPiratesPhotoProps {
    girlType: string;
    // идентификатор пирата: по нему выбранная картинка запоминается на всю партию
    pirateId: string;
    allGirls?: GamePirateInitiation[];
    teamId: number;
    imageGroupId: ImageGroupsIds;
    teamGroup: TeamGroup;
    gannPhotos?: PirateIdentity[];
    // миссионер спился после использования рома
    isFallen?: boolean;
}

export interface InitPirateDto {
    photo: string;
    photoId: number;
    name?: string;
    sized?: boolean;
    description?: string;
}

// герой на острове один, занятых картинок нет: его рисунок выбирается просто случайно
const getHeroPhoto = (photos: PirateIdentity[]): PiratePhotoIdentity => {
    const num = Math.floor(Math.random() * photos.length + 1);
    return { type: num, subtype: num, origin: num };
};

// картинку пирату выбираем один раз за партию, пока не менялся набор картинок команды;
// у героев рисунки от набора не зависят, поэтому для них набор не передаём
const getPiratePhoto = (
    pirateId: string,
    imageGroupId: ImageGroupsIds | undefined,
    photos: PirateIdentity[],
    except: number[],
    pickRandom: (photos: PirateIdentity[], except: number[]) => PiratePhotoIdentity = getAnotherRandomValue,
): PiratePhotoIdentity => {
    const known = pirateIdentities.get(pirateId, imageGroupId);
    if (known) return known;

    const photo = pickRandom(photos, except);
    pirateIdentities.set(pirateId, imageGroupId, photo);
    return photo;
};

const calcSized = (girl: PirateIdentity, subtype: number): boolean | undefined =>
    Array.isArray(girl.sized) ? girl.sized.indexOf(subtype) >= 0 : girl.sized;

export const InitPirate = ({
    girlType,
    pirateId,
    allGirls,
    teamId,
    imageGroupId,
    teamGroup,
    gannPhotos,
    isFallen,
}: InitPiratesPhotoProps): InitPirateDto => {
    if (girlType == Constants.pirateTypes.BenGunn) {
        const pnumber = getPiratePhoto(
            pirateId,
            imageGroupId,
            gannPhotos ?? Constants.gannPhotos,
            allGirls
                ?.filter((pr) => pr.type == Constants.pirateTypes.BenGunn && pr.photoId > 0)
                .map((pr) => pr.photoId) ?? [],
        );
        const girl = (gannPhotos ?? Constants.gannPhotos)[pnumber.type - 1] as PirateIdentity;
        return {
            photo: `commonganns/gann_${pnumber.origin}.png`,
            photoId: pnumber.type,
            name: girl.name,
            sized: calcSized(girl, pnumber.subtype),
            description: girl.description,
        };
    } else if (girlType == Constants.pirateTypes.Friday) {
        const pnumber = getPiratePhoto(pirateId, undefined, Constants.fridayPhotos, [], getHeroPhoto);
        const girl = Constants.fridayPhotos[pnumber.type - 1] as PirateIdentity;
        return {
            photo: `commonfridays/friday_${pnumber.origin}.jpg`,
            photoId: pnumber.type,
            name: girl.name,
            sized: calcSized(girl, pnumber.subtype),
            description: girl.description,
        };
    } else if (girlType == Constants.pirateTypes.Missioner) {
        const pnumber = getPiratePhoto(pirateId, undefined, Constants.missionerPhotos, [], getHeroPhoto);
        const girl = Constants.missionerPhotos[pnumber.type - 1] as PirateIdentity;
        // спившийся миссионер - тот же рисунок с бутылкой рома: missioner_N_fallen.jpg;
        // имя и описание берём из missionerFallenPhotos по номеру рисунка
        const fallen = Constants.missionerFallenPhotos[pnumber.type - 1];
        return {
            photo: `common_missioners/missioner_${pnumber.origin}${isFallen ? '_fallen' : ''}.jpg`,
            photoId: pnumber.type,
            name: isFallen ? fallen.name : girl.name,
            sized: calcSized(girl, pnumber.subtype),
            description: isFallen ? fallen.description : girl.description,
        };
    } else {
        const pnumber = getPiratePhoto(
            pirateId,
            imageGroupId,
            teamGroup.photos,
            allGirls
                ?.filter((pr) => pr.teamId == teamId && pr.type == Constants.pirateTypes.Usual && pr.photoId > 0)
                .map((pr) => pr.photoId) ?? [],
        );
        const girl = teamGroup.photos[pnumber.type - 1] as PirateIdentity;
        return {
            photo: `${imageGroupId}/pirate_${pnumber.origin}${teamGroup.extension || '.png'}`,
            photoId: pnumber.type,
            name: girl.name,
            sized: calcSized(girl, pnumber.subtype),
            description: girl.description,
        };
    }
};
