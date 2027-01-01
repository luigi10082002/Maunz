import { execFileSync } from 'node:child_process'
import { expect, test, type Page } from '@playwright/test'
import { api, entrar, semRolagemLateral } from './apoio'

// Prefixo só destes testes: a limpeza apaga de verdade.
const PREFIXO = 'E2E Compra '
const FORNECEDOR = `${PREFIXO}Atacado`
const INSUMO = `${PREFIXO}Papel`

function limpar() {
  const compras = `SELECT id FROM compra WHERE fornecedor_id IN (SELECT id FROM fornecedor WHERE nome LIKE '${PREFIXO}%')`
  const insumos = `SELECT id FROM insumo WHERE nome LIKE '${PREFIXO}%'`
  // O livro do estoque só aceita inclusão: sai com os gatilhos desligados nesta transação.
  const comando = `BEGIN;
    SET LOCAL session_replication_role = replica;
    DELETE FROM conta_pagar WHERE compra_id IN (${compras});
    DELETE FROM movimento_estoque WHERE insumo_id IN (${insumos});
    DELETE FROM compra_recebimento WHERE compra_id IN (${compras});
    DELETE FROM compra_item WHERE compra_id IN (${compras});
    DELETE FROM compra WHERE id IN (${compras});
    DELETE FROM insumo_fornecedor WHERE insumo_id IN (${insumos});
    DELETE FROM insumo WHERE nome LIKE '${PREFIXO}%';
    DELETE FROM fornecedor WHERE nome LIKE '${PREFIXO}%';
    COMMIT;`
  execFileSync('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'maunz', '-d', 'maunz', '-v', 'ON_ERROR_STOP=1', '-c', comando], { cwd: '..' })
}

test.beforeEach(() => limpar())
test.afterEach(() => limpar())

/** Quem cuida do estoque, com um fornecedor e um insumo em embalagem de 500, abaixo do mínimo. */
async function preparar(page: Page) {
  await entrar(page, 'estoque.dev', '/compras')
  const fornecedor = (await api(page, 'POST', '/api/v1/fornecedores', { nome: FORNECEDOR })).corpo
  const insumo = (await api(page, 'POST', '/api/v1/insumos', { nome: INSUMO, unidade: 'folha', estoqueMinimo: 800 })).corpo
  const ligado = await api(page, 'PUT', `/api/v1/insumos/${insumo.id}/fornecedores`, { versao: insumo.versao, fornecedores: [{ fornecedorId: fornecedor.id, preferido: true, quantidadePorEmbalagem: 500 }] })
  expect(ligado.status).toBe(200)
  return { fornecedor, insumo }
}

const comprasDe = async (page: Page, fornecedorId: string) => (await api(page, 'GET', `/api/v1/compras?fornecedorId=${fornecedorId}`)).corpo.itens as { id: string; status: string }[]

async function preencherRecebida(page: Page, fornecedorId: string, insumoId: string) {
  await page.goto('/compras/recebida')
  await page.getByLabel('Fornecedor').selectOption(fornecedorId)
  await page.getByLabel('Insumo').selectOption(insumoId)
  await page.getByLabel('Embalagens').fill('2')
  await page.getByLabel('Preço total do item (R$)').fill('59,90')
  await page.getByRole('button', { name: 'Registrar compra recebida' }).click()
}

test('compra_ja_recebida', async ({ page }) => {
  const { fornecedor, insumo } = await preparar(page)
  await preencherRecebida(page, fornecedor.id, insumo.id)
  await expect(page.getByRole('status').filter({ hasText: 'criada, enviada e recebida.' })).toBeVisible()
  await expect(page.getByText('Recebido: 1000 folha')).toBeVisible()
  expect((await comprasDe(page, fornecedor.id)).map((c) => c.status)).toEqual(['recebida'])
  expect(await semRolagemLateral(page)).toBe(true)
})

test('retoma_sem_duplicar', async ({ page }) => {
  const { fornecedor, insumo } = await preparar(page)
  // O servidor grava, mas a resposta não chega: primeiro na criação, depois no recebimento.
  const perder = (caminho: RegExp) => {
    let perdida = false
    return page.route(caminho, async (rota) => {
      if (perdida || rota.request().method() !== 'POST') return rota.fallback()
      perdida = true
      await rota.fetch()
      await rota.abort()
    })
  }
  await perder(/\/api\/v1\/compras$/)
  await preencherRecebida(page, fornecedor.id, insumo.id)
  await expect(page.getByText('parou no passo 1 de 3')).toBeVisible()
  await perder(/\/recebimentos$/)
  await page.reload()
  await entrarDeNovo(page)
  await page.getByRole('button', { name: 'Continuar de onde parou' }).click()
  await expect(page.getByText('parou no passo 3 de 3')).toBeVisible()
  await expect(page.getByText('não será criada de novo')).toBeVisible()
  await page.getByRole('button', { name: 'Continuar de onde parou' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'criada, enviada e recebida.' })).toBeVisible()
  expect((await comprasDe(page, fornecedor.id)).map((c) => c.status)).toEqual(['recebida'])
  // Um recebimento só: o estoque não entra em dobro.
  await expect(page.getByText('Recebido: 1000 folha')).toBeVisible()
})

/** Recarregar pode voltar à tela de entrada, conforme a sessão do Keycloak. */
async function entrarDeNovo(page: Page) {
  const entrarBotao = page.getByRole('button', { name: 'Entrar' })
  await expect(entrarBotao.or(page.getByRole('banner')).first()).toBeVisible()
  if (await entrarBotao.isVisible()) await entrarBotao.click()
}

test('texto_para_copiar', async ({ page, context }) => {
  await context.grantPermissions(['clipboard-read', 'clipboard-write'])
  const { fornecedor, insumo } = await preparar(page)
  await page.getByRole('checkbox', { name: 'Repor também o estoque mínimo' }).check()
  await page.getByRole('region', { name: FORNECEDOR }).getByRole('link', { name: 'Montar a compra' }).click()
  // A sugestão vem preenchida: 800 de mínimo são 2 embalagens de 500.
  await expect(page.getByLabel('Insumo')).toHaveValue(insumo.id)
  await expect(page.getByLabel('Embalagens')).toHaveValue('2')
  await page.getByLabel('Preço total do item (R$)').fill('59,90')
  await page.getByRole('button', { name: 'Salvar rascunho' }).click()
  await page.getByRole('button', { name: 'Copiar para o WhatsApp' }).click()
  await expect(page.getByText('Texto copiado.')).toBeVisible()
  expect(await page.evaluate(() => navigator.clipboard.readText())).toContain(`- ${INSUMO}: 2 embalagens de 500 folha (1000 folha)`)
  expect(await semRolagemLateral(page)).toBe(true)

  await page.getByRole('button', { name: 'Marcar como enviada' }).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Marcar como enviada' }).click()
  await page.getByRole('button', { name: 'Receber' }).click()
  await page.getByLabel(`${INSUMO} (folha)`).fill('400')
  await page.getByRole('button', { name: 'Registrar recebimento' }).click()
  await expect(page.getByText('ainda falta material')).toBeVisible()
  await expect(page.getByLabel('Texto')).toHaveValue(new RegExp(`${INSUMO}: 600 folha`))
  expect((await comprasDe(page, fornecedor.id)).map((c) => c.status)).toEqual(['recebida_parcial'])
})
