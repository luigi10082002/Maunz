import { expect, type Page } from '@playwright/test'

export async function entrar(page: Page, usuario: string, caminho = '/') {
  await page.goto(caminho)
  await page.getByRole('button', { name: 'Entrar' }).click()
  await page.locator('#username').fill(usuario)
  await page.locator('#password').fill('dev123')
  await page.locator('#kc-login').click()
  await expect(page.getByRole('banner')).toBeVisible()
}

/** Chama a API com o token da sessão, para preparar e limpar dados. */
export async function api(page: Page, metodo: string, caminho: string, corpo?: unknown, cabecalhos: Record<string, string> = {}) {
  return page.evaluate(
    async ([m, c, b, h]) => {
      const chave = Object.keys(sessionStorage).find((k) => k.startsWith('oidc.user:'))!
      const token = JSON.parse(sessionStorage.getItem(chave)!).access_token
      const r = await fetch(`http://localhost:5080${c}`, { method: m, headers: { Authorization: `Bearer ${token}`, 'Content-Type': 'application/json', ...h }, body: b ? JSON.stringify(b) : undefined })
      return { status: r.status, corpo: r.status === 204 ? null : await r.json() }
    },
    [metodo, caminho, corpo, cabecalhos] as const,
  )
}

export const semRolagemLateral = (page: Page) => page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)
