import 'bootstrap/dist/css/bootstrap.min.css';
import { useEffect } from 'react';
import { Provider, useSelector } from 'react-redux';
import { BrowserRouter } from 'react-router-dom';

import './App.css';
import Header from './content/header';
import Layout from './content/layout';
import NavigateSetter from './content/layout/navigateSetter';
import store from './store';
import { getColorScheme } from '/common/redux/commonSlice';

const ColorSchemeApplier = () => {
    const colorScheme = useSelector(getColorScheme);

    useEffect(() => {
        document.documentElement.dataset.colorScheme = colorScheme;
        // режим bootstrap: классическая - светлый, тёмная - родной тёмный,
        // тёплая и холодная - собственные режимы из main.css, компоненты перекрашиваются сами
        document.documentElement.dataset.bsTheme = colorScheme === 'lightgray' ? 'light' : colorScheme;
        localStorage.colorScheme = colorScheme;
    }, [colorScheme]);

    return null;
};

function App() {
    return (
        <Provider store={store}>
            <ColorSchemeApplier />
            <BrowserRouter>
                <NavigateSetter />
                <Header />
                <Layout />
            </BrowserRouter>
        </Provider>
    );
}

export default App;
