/// <reference types="vitest/config" />
import react from '@vitejs/plugin-react'
import { defineConfig, loadEnv } from 'vite'
import { destinosPadrao, politicaDeSeguranca } from './csp.ts'

// https://vite.dev/config/
export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, '.', 'VITE_')
  const csp = politicaDeSeguranca({
    api: env.VITE_API_URL ?? destinosPadrao.api,
    keycloak: env.VITE_KEYCLOAK_URL ?? destinosPadrao.keycloak,
    arquivos: env.VITE_ARQUIVOS_URL ?? destinosPadrao.arquivos,
  })
  return {
    plugins: [react()],
    // Só no preview: o `npm run dev` injeta scripts no HTML para recarregar na hora.
    preview: { headers: { 'Content-Security-Policy': csp } },
    // Componentes (e2e/ é do Playwright). "css" para o teste do tema ler o tokens.css.
    test: { environment: 'jsdom', include: ['src/**/*.test.{ts,tsx}'], css: true },
  }
})
