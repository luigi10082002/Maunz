import { expect, test, type Page } from '@playwright/test'
import { entrar, semRolagemLateral } from './apoio'

// CA225: só abre telas, sem criar nem apagar dados.
const telas = ['/', '/catalogo', '/pedidos', '/pedidos/novo', '/clientes', '/clientes/novo', '/fornecedores', '/fornecedores/novo', '/insumos', '/insumos/novo', '/papeis', '/papeis/novo', '/modelos', '/modelos/novo', '/aparencia']

/** Alvos visíveis menores que 44 px. Caixa de marcar conta pelo rótulo; links no meio de texto ficam de fora. */
const alvosPequenos = (page: Page) =>
  page.evaluate(() =>
    [...document.querySelectorAll<HTMLElement>('button, input, select, textarea, a.botao, a.cartao, a.voltar, header a, nav a, .grade a')]
      .filter((e) => !e.closest('.ag-root-wrapper input, .ag-hidden') && e.getClientRects().length > 0)
      .map((e) => (e.matches('[type=checkbox], [type=radio]') ? (e.closest('label') ?? e) : e))
      .map((e) => ({ e, r: e.getBoundingClientRect() }))
      .filter(({ r }) => r.width < 43.5 || r.height < 43.5)
      .map(({ e, r }) => `${e.outerHTML.slice(0, 80)} (${Math.round(r.width)}x${Math.round(r.height)})`),
  )

/** Anda com o Tab e devolve os elementos focados sem contorno. A grade tem o próprio realce. */
async function semFocoVisivel(page: Page) {
  const falhas: string[] = []
  for (let i = 0; i < 8; i++) {
    await page.keyboard.press('Tab')
    const falha = await page.evaluate(() => {
      const e = document.activeElement
      if (!e || e === document.body || e.closest('.ag-root-wrapper')) return null
      const estilo = getComputedStyle(e)
      return estilo.outlineStyle === 'none' || parseFloat(estilo.outlineWidth) < 2 ? e.outerHTML.slice(0, 80) : null
    })
    if (falha) falhas.push(falha)
  }
  return falhas
}

test('tema_sem_rolagem_lateral', async ({ page }) => {
  test.setTimeout(120_000)
  await entrar(page, 'papeleiro.dev')
  for (const tela of telas) {
    await page.goto(tela)
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
    await expect(page.getByText('Carregando...')).toHaveCount(0)
    expect.soft(await semRolagemLateral(page), `rolagem lateral em ${tela}`).toBe(true)
    expect.soft(await alvosPequenos(page), `alvos menores que 44 px em ${tela}`).toEqual([])
    expect.soft(await semFocoVisivel(page), `foco sem contorno em ${tela}`).toEqual([])
  }
})
