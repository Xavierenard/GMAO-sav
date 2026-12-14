import { PublicClientApplication } from '@azure/msal-browser';

// Connexion Microsoft Entra ID (SSO + MFA)
export const msal = new PublicClientApplication({
  auth: {
    clientId: import.meta.env.VITE_ENTRA_CLIENT_ID,
    authority: `https://login.microsoftonline.com/${import.meta.env.VITE_ENTRA_TENANT_ID}`,
    redirectUri: window.location.origin
  },
  cache: { cacheLocation: 'sessionStorage' }
});

export const apiScopes = [import.meta.env.VITE_API_SCOPE as string];
