import { fileURLToPath, URL } from 'node:url';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';

/** The API runs on http://localhost:5080 (see backend/README.md). Port 4200 matches the API's CORS settings. */
const apiTarget = 'http://localhost:5080';

export default defineConfig({
  plugins: [react()],
  resolve: {
    alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) },
  },
  server: {
    port: 4200,
    strictPort: true,
    proxy: {
      '/api': { target: apiTarget, changeOrigin: false, secure: false },
      '/health': { target: apiTarget, secure: false },
    },
  },
  preview: { port: 4200 },
  build: {
    outDir: 'dist',
    // Keeps the bundle compatible with a strict CSP (script-src 'self'): no inline scripts.
    modulePreload: { polyfill: false },
  },
});
