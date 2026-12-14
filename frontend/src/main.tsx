import React from 'react';
import ReactDOM from 'react-dom/client';
import { MsalProvider } from '@azure/msal-react';
import { BrowserRouter } from 'react-router-dom';
import { ESSAI, msal } from './auth';
import App, { AppEssai } from './App';
import './theme.css';

if ('serviceWorker' in navigator && !ESSAI) navigator.serviceWorker.register('/sw.js').catch(() => undefined);

const racine = () => ReactDOM.createRoot(document.getElementById('root')!);

if (ESSAI) {
  racine().render(
    <React.StrictMode>
      <BrowserRouter>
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
          <BrowserRouter>
            <App />
          </BrowserRouter>
        </MsalProvider>
      </React.StrictMode>
    );
  });
}
