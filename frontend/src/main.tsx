import React from 'react';
import ReactDOM from 'react-dom/client';
import { MsalProvider } from '@azure/msal-react';
import { BrowserRouter } from 'react-router-dom';
import { ESSAI, msal } from './auth';
import App, { AppEssai } from './App';
import './theme.css';

const routeSpa = sessionStorage.getItem('gmao-spa-route');
if (routeSpa) {
  sessionStorage.removeItem('gmao-spa-route');
  window.history.replaceState(null, '', `${import.meta.env.BASE_URL}${routeSpa.replace(/^\//, '')}`);
}

if ('serviceWorker' in navigator && !ESSAI) {
  navigator.serviceWorker.register(`${import.meta.env.BASE_URL}sw.js`).catch(() => undefined);
}

const racine = () => ReactDOM.createRoot(document.getElementById('root')!);

if (ESSAI) {
  racine().render(
    <React.StrictMode>
      <BrowserRouter basename={import.meta.env.BASE_URL}>
        <AppEssai />
      </BrowserRouter>
    </React.StrictMode>
  );
} else {
  msal.initialize().then(async () => {
    const r = await msal.handleRedirectPromise();
    if (r?.account) msal.setActiveAccount(r.account);
    racine().render(
      <React.StrictMode>
        <MsalProvider instance={msal}>
          <BrowserRouter basename={import.meta.env.BASE_URL}>
            <App />
          </BrowserRouter>
        </MsalProvider>
      </React.StrictMode>
    );
  });
}
