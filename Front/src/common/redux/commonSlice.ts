import { PayloadAction, createSlice } from '@reduxjs/toolkit';

import { ColorScheme, CommonState, MessageInfo } from '../types/common';

// порядок переключения схем кнопкой в шапке: классическая, тёплая, холодная, тёмная
const colorSchemeArray: ColorScheme[] = ['lightgray', 'warm', 'cold', 'dark'];

const getStoredColorScheme = (): ColorScheme =>
    typeof localStorage !== 'undefined' && colorSchemeArray.includes(localStorage.colorScheme as ColorScheme)
        ? (localStorage.colorScheme as ColorScheme)
        : 'warm';

export const commonSlice = createSlice({
    name: 'common',
    initialState: {
        messageQueue: [],
        colorScheme: getStoredColorScheme(),
    } satisfies CommonState as CommonState,
    reducers: {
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
        getColorScheme: (state) => state.colorScheme,
    },
});

export const { showMessage, processError, hideError, setColorScheme, setNextColorScheme } = commonSlice.actions;

export const { getMessage, getColorScheme } = commonSlice.selectors;

export default commonSlice.reducer;
