import { execFileSync } from 'node:child_process'
import { expect, test, type Page } from '@playwright/test'
import { api, entrar, semRolagemLateral } from './apoio'

// Prefixo só destes testes: a limpeza apaga de verdade.
const PREFIXO = 'E2E Pagar '
// Vencimentos bem antigos: o filtro "até" deixa só o que é destes testes.
const LISTA = '/contas-pagar?ate=2001-12-31'

function limpar() {
  const contas = `SELECT id FROM conta_pagar WHERE descricao LIKE '${PREFIXO}%'`
  // O pagamento não se apaga: sai com os gatilhos desligados nesta transação.
  const comando = `BEGIN;
    SET LOCAL session_replication_role = replica;
    DELETE FROM pagamento WHERE conta_id IN (${contas});
    DELETE FROM conta_pagar WHERE descricao LIKE '${PREFIXO}%';
    DELETE FROM categoria_despesa WHERE nome LIKE '${PREFIXO}%';
    COMMIT;`
  execFileSync('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'maunz', '-d', 'maunz', '-v', 'ON_ERROR_STOP=1', '-c', comando], { cwd: '..' })
}

test.beforeEach(() => limpar())
test.afterEach(() => limpar())

const contasDeTeste = async (page: Page) =>
  (await api(page, 'GET', '/api/v1/contas-pagar?ate=2001-12-31&tamanho=100')).corpo.itens as { descricao: string; situacao: string; pagamentos: unknown[] }[]

/** Uma conta vencida de 100, com 30 pagos. */
async function preparar(page: Page) {
  await entrar(page, 'financeiro.dev', '/contas-pagar')
  const categoria = await api(page, 'POST', '/api/v1/categorias-despesa', { nome: `${PREFIXO}Categoria` })
  expect(categoria.status).toBe(201)
  const conta = await api(page, 'POST', '/api/v1/contas-pagar', { categoriaId: categoria.corpo.id, descricao: `${PREFIXO}Aluguel`, valor: 100, vencimento: '2001-03-10' })
  expect(conta.status).toBe(201)
  const pagamento = await api(page, 'POST', `/api/v1/contas-pagar/${conta.corpo[0].id}/pagamentos`, { valor: 30, forma: 'pix', pagoEm: '2026-01-05' }, { 'Idempotency-Key': crypto.randomUUID() })
  expect(pagamento.status).toBe(201)
}

/** Navega por dentro do app: recarregar pode voltar à tela de entrada. */
async function abrirLista(page: Page) {
  await page.evaluate((caminho) => {
    history.pushState(null, '', caminho)
    dispatchEvent(new PopStateEvent('popstate'))
  }, LISTA)
  await expect(page.getByRole('heading', { name: 'Contas a pagar' })).toBeVisible()
}

test('selo_vencida_e_parcial', async ({ page }) => {
  await preparar(page)
  await abrirLista(page)
  const conta = page.getByRole('article', { name: `${PREFIXO}Aluguel` })
  await expect(conta.getByText('Vencida', { exact: true })).toBeVisible()
  await expect(conta.getByText('Paga em parte', { exact: true })).toBeVisible()
  await expect(conta.getByRole('list', { name: /^Pagamentos/ }).getByRole('listitem')).toHaveCount(1)
  expect(await semRolagemLateral(page)).toBe(true)
})

test('pagar_sem_duplicar', async ({ page }) => {
  await preparar(page)
  await abrirLista(page)
  const conta = page.getByRole('article', { name: `${PREFIXO}Aluguel` })
  // O servidor grava, mas a resposta não chega.
  const chaves: string[] = []
  await page.route(/\/pagamentos$/, async (rota) => {
    if (rota.request().method() !== 'POST') return rota.fallback()
    chaves.push(rota.request().headers()['idempotency-key'])
    if (chaves.length > 1) return rota.fallback()
    await rota.fetch()
    await rota.abort()
  })
  await conta.getByRole('button', { name: /^Pagar / }).click()
  await conta.getByLabel('Forma de pagamento').selectOption('pix')
  await conta.getByRole('button', { name: 'Registrar pagamento' }).click()
  await expect(conta.getByText('Não conseguimos falar com o servidor')).toBeVisible()
  await conta.getByRole('button', { name: 'Registrar pagamento' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'registrado.' })).toBeVisible()
  expect(chaves).toHaveLength(2)
  expect(chaves[1]).toBe(chaves[0])
  await expect(conta.getByText('Paga', { exact: true })).toBeVisible()
  expect((await contasDeTeste(page)).map((c) => c.pagamentos.length)).toEqual([2])
})

test('despesa_parcelada_estorno_e_cancelamento', async ({ page }) => {
  await entrar(page, 'papeleiro.dev', '/contas-pagar')
  await page.getByRole('link', { name: 'Categorias de despesa' }).click()
  await page.getByLabel('Nome da categoria').fill(`${PREFIXO}Categoria`)
  await page.getByRole('button', { name: 'Cadastrar' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'cadastrada' })).toBeVisible()
  expect(await semRolagemLateral(page)).toBe(true)

  await abrirLista(page)
  await page.getByRole('button', { name: 'Nova despesa' }).click()
  const despesa = page.getByRole('form', { name: 'Nova despesa' })
  await despesa.getByLabel('Descrição').fill(`${PREFIXO}Mesa`)
  await despesa.getByLabel('Categoria').selectOption({ label: `${PREFIXO}Categoria` })
  await despesa.getByLabel('Valor total (R$)').fill('100,00')
  await despesa.getByLabel('Parcelas').fill('3')
  await despesa.getByLabel('Primeiro vencimento').fill('2001-03-10')
  expect(await semRolagemLateral(page)).toBe(true)
  await despesa.getByRole('button', { name: 'Lançar despesa' }).click()
  await expect(page.getByRole('status').filter({ hasText: '3 parcelas' })).toBeVisible()

  const ultima = page.getByRole('article', { name: `${PREFIXO}Mesa (parcela 3 de 3)` })
  await expect(ultima.getByText('Valor: R$ 33,34')).toBeVisible()
  await ultima.getByRole('button', { name: /^Pagar / }).click()
  await ultima.getByLabel('Valor pago (R$)').fill('10,00')
  await ultima.getByLabel('Forma de pagamento').selectOption('pix')
  await ultima.getByRole('button', { name: 'Registrar pagamento' }).click()
  await expect(ultima.getByText('Paga em parte', { exact: true })).toBeVisible()
  await ultima.getByRole('button', { name: /^Estornar/ }).click()
  await page.getByRole('dialog').getByLabel('Motivo do estorno').fill('valor errado')
  await page.getByRole('dialog').getByRole('button', { name: 'Estornar' }).click()
  await expect(ultima.getByText('Estornado: não conta.')).toBeVisible()
  await ultima.getByRole('button', { name: /^Cancelar a conta/ }).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Cancelar a conta' }).click()
  await expect(ultima.getByText('Cancelada', { exact: true })).toBeVisible()
})

test('editar_conta_e_categoria', async ({ page }) => {
  await entrar(page, 'financeiro.dev', '/contas-pagar')
  const categoria = await api(page, 'POST', '/api/v1/categorias-despesa', { nome: `${PREFIXO}Categoria` })
  expect(categoria.status).toBe(201)
  const conta = await api(page, 'POST', '/api/v1/contas-pagar', { categoriaId: categoria.corpo.id, descricao: `${PREFIXO}Luz`, valor: 80, vencimento: '2001-03-10' })
  expect(conta.status).toBe(201)

  await abrirLista(page)
  const cartao = page.getByRole('article', { name: `${PREFIXO}Luz` })
  const editar = cartao.getByRole('button', { name: /^Editar / })
  await editar.click()
  await expect(cartao.getByLabel('Vencimento', { exact: true })).toBeFocused()
  await page.keyboard.press('Escape')
  await expect(editar).toBeFocused()
  await editar.click()
  await cartao.getByLabel('Vencimento', { exact: true }).fill('2001-04-20')
  expect(await semRolagemLateral(page)).toBe(true)
  await cartao.getByRole('button', { name: 'Salvar conta' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'atualizada.' })).toBeVisible()
  await expect(cartao.getByText('Vencimento em 20/04/2001')).toBeVisible()

  await page.getByRole('link', { name: 'Categorias de despesa' }).click()
  await page.getByRole('button', { name: `Editar a categoria ${PREFIXO}Categoria` }).click()
  await page.getByLabel('Novo nome').fill(`${PREFIXO}Energia`)
  expect(await semRolagemLateral(page)).toBe(true)
  await page.getByRole('button', { name: 'Salvar categoria' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'salva.' })).toBeVisible()
  await expect(page.getByRole('button', { name: `Editar a categoria ${PREFIXO}Energia` })).toBeFocused()
})
