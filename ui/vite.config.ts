import { defineConfig } from 'vite';
import { svelte } from '@sveltejs/vite-plugin-svelte';

// Output is embedded into the exe and served from https://app.local/ by Shell.cs
export default defineConfig({
  plugins: [svelte()],
  base: './',
  build: { target: 'chrome120', outDir: 'dist', emptyOutDir: true, assetsInlineLimit: 0, chunkSizeWarningLimit: 800 },
  server: { fs: { allow: ['..'] } },
});
