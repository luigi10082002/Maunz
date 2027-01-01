import { execFileSync } from 'node:child_process'
import { expect, test, type Page } from '@playwright/test'
import { api, entrar, semRolagemLateral } from './apoio'

// Prefixo só destes testes: a limpeza apaga de verdade.
const PREFIXO = 'E2E Estoque '
const INSUMO = `${PREFIXO}Papel`

function limpar() {
  const insumos = `SELECT id FROM insumo WHERE nome LIKE '${PREFIXO}%'`
  // O livro do estoque só aceita inclusão: sai com os gatilhos desligados nesta transação.
  const comando = `BEGIN;
    SET LOCAL session_replication_role = replica;
    DELETE FROM movimento_estoque WHERE insumo_id IN (${insumos});
    DELETE FROM inventario WHERE id IN (SELECT inventario_id FROM inventario_item WHERE insumo_id IN (${insumos}));
    DELETE FROM inventario_item WHERE insumo_id IN (${insumos});
    DELETE FROM insumo WHERE nome LIKE '${PREFIXO}%';
    COMMIT;`
  execFileSync('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'maunz', '-d', 'maunz', '-v', 'ON_ERROR_STOP=1', '-c', comando], { cwd: '..' })
}

test.beforeEach(() => limpar())
test.afterEach(() => limpar())

const sobra = async (page: Page, insumoId: string, quantidade: number) =>
  expect((await api(page, 'POST', `/api/v1/estoque/${insumoId}/movimentos`, { tipo: 'sobra', quantidade }, { 'Idempotency-Key': crypto.randomUUID() })).status).toBe(201)

/** Um insumo com saldo 500 e mínimo 800. */
async function preparar(page: Page) {
  await entrar(page, 'estoque.dev', '/estoque')
  const insumo = await api(page, 'POST', '/api/v1/insumos', { nome: INSUMO, unidade: 'folha', estoqueMinimo: 800 })
  expect(insumo.status).toBe(201)
  await sobra(page, insumo.corpo.id, 500)
  return insumo.corpo.id as string
}

/** Recarregar pode voltar à tela de entrada, conforme a sessão do Keycloak. */
async function recarregar(page: Page) {
  await page.reload()
  const entrarBotao = page.getByRole('button', { name: 'Entrar' })
  await expect(entrarBotao.or(page.getByRole('banner')).first()).toBeVisible()
  if (await entrarBotao.isVisible()) await entrarBotao.click()
}

test('saldo, extrato, saída e estorno', async ({ page }) => {
  const id = await preparar(page)
  await page.goto(`/estoque`)
  await recarregar(page)
  const cartao = page.getByRole('article', { name: INSUMO })
  await expect(cartao.getByText('Abaixo do mínimo')).toBeVisible()
  await page.getByRole('checkbox', { name: 'Só abaixo do mínimo' }).check()
  await expect(cartao).toBeVisible()
  expect(await semRolagemLateral(page)).toBe(true)
  await cartao.getByRole('link', { name: INSUMO }).click()
  await expect(page).toHaveURL(new RegExp(id))
  await page.getByRole('button', { name: 'Lançar saída, perda ou sobra' }).click()
  await page.getByLabel('Tipo').selectOption('perda')
  await page.getByLabel('Quantidade (folha)').fill('20')
  await page.getByLabel('Motivo').fill('Folhas molhadas')
  await page.getByRole('button', { name: 'Registrar' }).click()
  await expect(page.getByText('Saldo: 480 folha')).toBeVisible()
  await page.getByRole('button', { name: 'Estornar perda de 20' }).click()
  await page.getByLabel('Motivo do estorno').fill('Lançamento errado')
  await page.getByRole('dialog').getByRole('button', { name: 'Estornar' }).click()
  await expect(page.getByText('Lançamento estornado.')).toBeVisible()
  await expect(page.getByText('Saldo: 500 folha')).toBeVisible()
  await expect(page.getByText('Estornado.', { exact: true })).toBeVisible()
  expect(await semRolagemLateral(page)).toBe(true)
})

test('contagem_sobrevive_recarga', async ({ page }) => {
  await preparar(page)
  await page.goto('/estoque/contagem')
  await recarregar(page)
  await page.getByLabel(`${INSUMO} (folha)`).fill('470')
  await recarregar(page)
  await expect(page.getByLabel(`${INSUMO} (folha)`)).toHaveValue('470')
  expect(await semRolagemLateral(page)).toBe(true)
})

test('contagem_409_lista', async ({ page }) => {
  const id = await preparar(page)
  await page.goto('/estoque/contagem')
  await recarregar(page)
  await page.getByLabel(`${INSUMO} (folha)`).fill('470')
  await sobra(page, id, 10)
  await page.getByRole('button', { name: 'Enviar contagem' }).click()
  await expect(page.getByRole('region', { name: 'Reconferir' })).toContainText(`${INSUMO}: o saldo era 500 e agora é 510 folha`)
  await expect(page.getByLabel(`${INSUMO} (folha)`)).toHaveValue('470')
  await page.getByRole('button', { name: `Conferi ${INSUMO}` }).click()
  await page.getByRole('button', { name: 'Enviar contagem' }).click()
  await expect(page.getByText('Contagem registrada: 1 contados, 1 ajustados.')).toBeVisible()
  await expect(page.getByText('Saldo no sistema: 470')).toBeVisible()
})
