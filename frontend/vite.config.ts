import { fileURLToPath, URL } from 'node:url';

import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  root: fileURLToPath(new URL('.', import.meta.url)),
  plugins: [react()],
  server: {
    // 0.0.0.0: visible from the PC when Vite runs in a container.
    host: '0.0.0.0',
    port: 5173,
    proxy: { '/api': process.env.MIARR_API ?? 'http://127.0.0.1:8586' },
  },
  build: {
    outDir: fileURLToPath(new URL('../_output/UI', import.meta.url)),
    emptyOutDir: true,
  },
  test: {
    environment: 'jsdom',
    setupFiles: './src/test/setup.ts',
    coverage: {
      reporter: ['text-summary', 'lcov'],
      reportsDirectory: fileURLToPath(new URL('../coverage/frontend', import.meta.url)),
    },
  },
});
