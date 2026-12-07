import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'

export default defineConfig({
  // GitHub Pages publica o site em /<repositório>/. O workflow define VITE_BASE_PATH=/VittaNexo/.
  // Em desenvolvimento a base continua "/".
  base: process.env.VITE_BASE_PATH || '/',
  plugins: [react(), tailwindcss()],
  resolve: {
    alias: {
      '@': `${import.meta.dirname}/src`,
    },
  },
  server: {
    port: 3000,
    // Só em desenvolvimento: o app mobile rodando no navegador (Expo web, porta 8081)
    // chama /api por este servidor. Nenhuma outra origem é liberada.
    cors: { origin: /^https?:\/\/[^/]+:8081$/ },
    proxy: {
      '/api': {
        target: 'http://localhost:5000',
        changeOrigin: true,
      },
    },
  },
})