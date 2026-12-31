/// <reference types="vitest/config" />
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  // Componentes (e2e/ é do Playwright). "css" para o teste do tema ler o tokens.css.
  test: { environment: 'jsdom', include: ['src/**/*.test.{ts,tsx}'], css: true },
})
