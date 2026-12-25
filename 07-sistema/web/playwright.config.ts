import { defineConfig } from '@playwright/test'

// Precisa de API (5080), Keycloak (8080) e `npm run dev` (5173) no ar; usa o Chrome instalado.
export default defineConfig({
  testDir: 'e2e',
  workers: 1,
  expect: { timeout: 15_000 }, // o primeiro login pode demorar com a máquina carregada
  // Sem estes dois flags, o Chrome 159 sem janela não dispara requestAnimationFrame (visto no WSL em 25/12/2026)
  // e nenhum clique fica "estável" para o Playwright.
  use: { baseURL: 'http://localhost:5173', channel: 'chrome', launchOptions: { args: ['--disable-gpu', '--disable-software-rasterizer'] } },
  projects: [
    { name: 'celular', use: { viewport: { width: 360, height: 740 }, hasTouch: true, isMobile: true } },
    { name: 'computador', use: { viewport: { width: 1280, height: 800 } } },
  ],
})
