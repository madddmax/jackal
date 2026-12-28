export type ColorScheme = 'lightgray' | 'warm' | 'cold' | 'dark';

export interface CommonState {
    message?: MessageInfo;
    messageQueue: MessageInfo[];
    colorScheme: ColorScheme;
}

export interface MessageInfo {
    isError: boolean;
    errorCode: string;
    messageText: string;
}

export interface ErrorInfo {
    error: boolean;
    errorCode: string;
    errorMessage: string;
}

export interface PirateIdentity {
    subTypeCount: number;
    name?: string;
    sized?: boolean | number[];
    description?: string;
}

export interface PiratePhotoIdentity {
    type: number;
    subtype: number;
    origin: number;
}
