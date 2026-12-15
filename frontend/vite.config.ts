import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

export default defineConfig({
  plugins: [react()],
  base: '/GMAO-sav/',
  server: {
    port: 5173,
    host: true,
    allowedHosts: true,
    proxy: { '/api': 'http://localhost:5080' }
  }
});
