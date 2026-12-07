import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'
import path from 'path'

export default defineConfig({
  plugins: [react()],
  resolve: {
    alias: {
      '@': path.resolve(__dirname, './src'),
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