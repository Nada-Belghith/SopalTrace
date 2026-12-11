import { fileURLToPath, URL } from 'node:url'
import process from 'node:process'

import { defineConfig, loadEnv } from 'vite'
import vue from '@vitejs/plugin-vue'
import vueDevTools from 'vite-plugin-vue-devtools'

// https://vite.dev/config/
export default defineConfig(({ mode }) => {
  // API cible du proxy : conteneur Docker par défaut ; API lancée sur le poste avec « npm run dev:poste » (fichier .env.poste).
  const cibleApi = loadEnv(mode, process.cwd(), '').API_PROXY_TARGET || 'http://sopaltrace.api:8080'

  return {
    plugins: [
      vue(),
      // vueDevTools(),
    ],
    resolve: {
      alias: {
        '@': fileURLToPath(new URL('./src', import.meta.url))
      },
    },
    // Force Vite to always re-bundle deps on start — prevents "Outdated Optimize Dep" (504)
    // errors that occur after Docker container rebuilds invalidate the chunk hashes.
    optimizeDeps: {
      force: true,
    },
    server: {
      host: true,
      allowedHosts: ['.ngrok-free.app'],
      // Automatically reload the page when a stale/missing chunk is detected
      // instead of showing a hard error in the browser console.
      hmr: {
        overlay: true,
      },
      proxy: {
        '/api': {
          target: cibleApi,
          changeOrigin: true,
          secure: false,
        }
      }
    },
  }
})
