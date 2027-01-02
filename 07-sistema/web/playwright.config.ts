import { defineConfig } from '@playwright/test'

const semTela = Object.fromEntries(Object.entries(process.env).filter(([nome, v]) => v !== undefined && !['DISPLAY', 'WAYLAND_DISPLAY'].includes(nome))) as Record<string, string>

// Precisa de API (5080), Keycloak (8080) e o site na 5173 (`npm run dev`, ou o preview, com a CSP, como no CI); usa o Chrome instalado.
export default defineConfig({
  testDir: 'e2e',
  workers: 1,
  expect: { timeout: 15_000 }, // o primeiro login pode demorar com a máquina carregada
  // No WSL, o Chrome sem janela que enxerga a tela do WSLg trava o processo de GPU: não dispara requestAnimationFrame nem
  // cria o WebGL. Sem DISPLAY e WAYLAND_DISPLAY, ele desenha o 3D por software (SwiftShader). Visto em 25/12/2026.
  use: { baseURL: 'http://localhost:5173', timezoneId: 'America/Sao_Paulo', channel: 'chrome', trace: 'retain-on-failure', launchOptions: { env: semTela } },
  projects: [
    { name: 'celular', use: { viewport: { width: 360, height: 740 }, hasTouch: true, isMobile: true } },
    { name: 'computador', use: { viewport: { width: 1280, height: 800 } } },
  ],
})
