import { execFileSync } from 'node:child_process'
import { expect, test, type Page } from '@playwright/test'
import { api, entrar, semRolagemLateral } from './apoio'

// Prefixo só destes testes: a limpeza apaga de verdade.
const INSUMO = 'E2E Painel Arame'

const limpar = () =>
  execFileSync('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'maunz', '-d', 'maunz', '-v', 'ON_ERROR_STOP=1', '-c', `DELETE FROM insumo WHERE nome = '${INSUMO}'`], { cwd: '..' })

test.beforeEach(() => limpar())
test.afterEach(() => limpar())

const blocos = (page: Page) => page.getByRole('main').getByRole('article')
const vendas = /^Vendas de \d{2}\/\d{4}$/

for (const [usuario, esperados] of [
  ['papeleiro.dev', ['Pedidos', 'Entregas', 'A receber', 'A pagar', 'Estoque', vendas]],
  ['financeiro.dev', ['A receber', 'A pagar', vendas]],
  ['estoque.dev', ['Estoque']],
] as const) {
  test(`painel_por_papel: ${usuario}`, async ({ page }) => {
    await entrar(page, usuario)
    await expect(blocos(page)).toHaveCount(esperados.length)
    for (const [i, nome] of esperados.entries()) await expect(blocos(page).nth(i).getByRole('heading')).toHaveText(nome)
    for (const alvo of await blocos(page).getByRole('link').all()) expect((await alvo.boundingBox())!.height).toBeGreaterThanOrEqual(44)
    expect(await semRolagemLateral(page)).toBe(true)
  })
}

test('painel_leva_a_lista', async ({ page }) => {
  await entrar(page, 'papeleiro.dev')
  const criado = await api(page, 'POST', '/api/v1/insumos', { nome: INSUMO, unidade: 'un', estoqueMinimo: 5 })
  expect(criado.status).toBe(201)
  const painel = (await api(page, 'GET', '/api/v1/painel')).corpo

  /** Volta ao painel pela marca, sem recarregar, e abre a lista pelo número. */
  async function abrir(texto: RegExp, endereco: string) {
    await page.getByRole('banner').locator('a.marca').click()
    await page.getByRole('main').getByRole('link', { name: texto }).click()
    await expect(page).toHaveURL(endereco)
  }

  await abrir(/abaixo do mínimo/, '/estoque?baixo=true')
  await expect(page.getByRole('checkbox', { name: 'Só abaixo do mínimo' })).toBeChecked()
  await expect(page.getByRole('list', { name: 'Saldos' }).getByRole('article')).toHaveCount(painel.estoqueBaixo)

  for (const [texto, recorte, total] of [
    [/a avaliar/, 'situacao=enviado', painel.pedidos.aAvaliar],
    [/vendas?: /, 'recorte=vendidos_no_mes', painel.vendas.quantidade],
    [/entregues?: /, 'recorte=entregues_no_mes', painel.vendas.entregues],
    [/de alteração/, 'recorte=com_solicitacao', null],
  ] as const) {
    await abrir(texto, `/pedidos?${recorte}`)
    const [nome, valor] = recorte.split('=')
    await expect(page.locator(`#filtro-${nome}`)).toHaveValue(valor)
    if (total === null) continue
    await expect(
      total > 0 ? page.getByRole('navigation', { name: 'Páginas' }).getByText(`(${total})`) : page.getByText('Nada encontrado com esses filtros.'),
    ).toBeVisible()
  }

  await abrir(/atrasadas?$/, '/producao?atrasadas=true')
  await expect(page.getByText('Mostrando só entregas atrasadas.')).toBeVisible()
  await abrir(/nos próximos/, `/producao?de=${painel.hoje}&ate=${new Date(Date.parse(painel.hoje) + painel.entregas.dias * 86_400_000).toISOString().slice(0, 10)}`)
  await expect(page.getByRole('link', { name: 'Ver a fila toda' })).toBeVisible()

  await abrir(/cobranças? em aberto/, '/cobrancas')
  await expect(page.getByLabel('Situação')).toHaveValue('em_aberto')
  await abrir(/cobranças? vencidas?/, '/cobrancas?situacao=vencida')
  await expect(page.getByLabel('Situação')).toHaveValue('vencida')
  await abrir(/contas? em aberto/, '/contas-pagar')
  await expect(page.getByLabel('Situação')).toHaveValue('aberta')
  await abrir(/contas? vencidas?/, '/contas-pagar?situacao=vencida')
  await expect(page.getByLabel('Situação')).toHaveValue('vencida')
  expect(await semRolagemLateral(page)).toBe(true)
})
