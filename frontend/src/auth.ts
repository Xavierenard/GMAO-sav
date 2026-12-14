import { PublicClientApplication } from '@azure/msal-browser';

// MODE ESSAI (VITE_ESSAI=true) : pas de connexion Microsoft, on choisit un compte de démonstration. Jamais en production.
export const ESSAI = import.meta.env.VITE_ESSAI === 'true';

// Connexion Microsoft Entra ID (SSO + MFA)
export const msal = new PublicClientApplication({
  auth: {
    clientId: import.meta.env.VITE_ENTRA_CLIENT_ID || '00000000-0000-0000-0000-000000000000',
    authority: `https://login.microsoftonline.com/${import.meta.env.VITE_ENTRA_TENANT_ID || 'common'}`,
    redirectUri: window.location.origin
  },
  cache: { cacheLocation: 'sessionStorage' }
});

export const apiScopes = [import.meta.env.VITE_API_SCOPE as string];
