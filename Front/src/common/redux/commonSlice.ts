import { PayloadAction, createSlice } from '@reduxjs/toolkit';

import { ColorScheme, CommonState, MessageInfo } from '../types/common';

const getStoredColorScheme = (): ColorScheme =>
    typeof localStorage !== 'undefined' && localStorage.colorScheme === 'lightgray' ? 'lightgray' : 'linen';

const colorSchemeArray: ColorScheme[] = ['lightgray', 'linen'];

export const commonSlice = createSlice({
    name: 'common',
    initialState: {
        enableSockets: true,
        messageQueue: [],
        colorScheme: getStoredColorScheme(),
    } satisfies CommonState as CommonState,
    reducers: {
        activateSockets: (state, action: PayloadAction<boolean>) => {
            state.enableSockets = action.payload;
        },
        setNextColorScheme: (state) => {
            const idx = colorSchemeArray.findIndex((it) => it == state.colorScheme);
            state.colorScheme =
                idx >= colorSchemeArray.length - 1 || idx < 0 ? colorSchemeArray[0] : colorSchemeArray[idx + 1];
        },
        setColorScheme: (state, action: PayloadAction<ColorScheme>) => {
            state.colorScheme = action.payload;
        },
        showMessage: (state, action: PayloadAction<MessageInfo>) => {
            if (state.message) {
                state.messageQueue.push(action.payload);
            } else {
                state.message = action.payload;
            }
        },
        processError: (state) => {
            state.message = state.messageQueue.shift();
        },
        hideError: (state) => {
            state.message = undefined;
        },
    },
    selectors: {
        getMessage: (state) => state.message,
        getEnableSockets: (state) => state.enableSockets,
        getColorScheme: (state) => state.colorScheme,
    },
});

export const { activateSockets, showMessage, processError, hideError, setColorScheme, setNextColorScheme } =
    commonSlice.actions;

export const { getMessage, getEnableSockets, getColorScheme } = commonSlice.selectors;

export default commonSlice.reducer;
