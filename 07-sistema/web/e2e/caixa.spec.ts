import { execFileSync } from 'node:child_process'
import { expect, test, type Page } from '@playwright/test'
import { api, entrar, semRolagemLateral } from './apoio'

// Prefixo só destes testes: a limpeza apaga de verdade.
const PREFIXO = 'E2E Caixa '
// Um mês bem antigo: só tem o que é destes testes.
const DE = '2002-02-01'
const ATE = '2002-02-28'

function limpar() {
  // O lançamento não se apaga: sai com os gatilhos desligados nesta transação. O estorno leva a data do original.
  const comando = `BEGIN;
    SET LOCAL session_replication_role = replica;
    DELETE FROM lancamento_caixa WHERE data BETWEEN '${DE}' AND '${ATE}';
    COMMIT;`
  execFileSync('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'maunz', '-d', 'maunz', '-v', 'ON_ERROR_STOP=1', '-c', comando], { cwd: '..' })
}

test.beforeEach(() => limpar())
test.afterEach(() => limpar())

async function preparar(page: Page) {
  await entrar(page, 'financeiro.dev', '/caixa')
  for (const [data, valor, nome] of [['2002-02-01', 0.1, 'A'], ['2002-02-03', 0.2, 'B'], ['2002-02-04', -0.3, 'C'], ['2002-02-25', 1234.57, 'D']] as const) {
    const r = await api(page, 'POST', '/api/v1/caixa/lancamentos', { data, valor, descricao: `${PREFIXO}${nome}` }, { 'Idempotency-Key': crypto.randomUUID() })
    expect(r.status).toBe(201)
  }
}

/** Navega por dentro do app: recarregar pode voltar à tela de entrada. */
async function abrirPeriodo(page: Page) {
  await page.evaluate((caminho) => {
    history.pushState(null, '', caminho)
    dispatchEvent(new PopStateEvent('popstate'))
  }, `/caixa?de=${DE}&ate=${ATE}`)
  await expect(page.getByRole('region', { name: 'Semana de 01/02 a 03/02' })).toBeVisible()
}

const emReais = (valor: number) => valor.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' })
const texto = async (valores: string[]) => valores.map((v) => v.replace(/\s/g, ' '))

test('caixa_do_mes', async ({ page }) => {
  await preparar(page)
  await abrirPeriodo(page)
  const servidor = (await api(page, 'GET', `/api/v1/caixa?de=${DE}&ate=${ATE}`)).corpo
  const resumo = await page.getByLabel('Resumo do período').getByRole('definition').allTextContents()
  expect(await texto(resumo)).toEqual(
    await texto([servidor.saldoAnterior, servidor.entradas, -servidor.saidas || 0, servidor.avulsos, servidor.saldoFinal].map(emReais)),
  )
  await expect(page.getByRole('row')).toHaveCount(servidor.linhas.length + 3) // três semanas, cada uma com cabeçalho
  expect(await semRolagemLateral(page)).toBe(true)
})

test('fluxo_por_semana_centavos', async ({ page }) => {
  await preparar(page)
  await abrirPeriodo(page)
  const resultados = []
  for (const nome of ['01/02 a 03/02', '04/02 a 10/02', '25/02 a 28/02']) {
    const valores = await page.getByRole('region', { name: `Semana de ${nome}` }).getByRole('definition').allTextContents()
    resultados.push(valores[0].replace(/\s/g, ' '))
  }
  expect(resultados).toEqual(await texto([0.3, -0.3, 1234.57].map(emReais)))
  await expect(page.getByText('Total das semanas').locator('+ dd')).toHaveText(emReais(1234.57))

  await page.getByRole('link', { name: 'Fluxo previsto' }).click()
  await expect(page.getByLabel('Resumo do fluxo')).toBeVisible()
  expect(await semRolagemLateral(page)).toBe(true)
})

test('lancamento_e_estorno', async ({ page }) => {
  await preparar(page)
  await abrirPeriodo(page)
  await page.getByRole('button', { name: 'Novo lançamento' }).click()
  const form = page.getByRole('form', { name: 'Novo lançamento' })
  await form.getByLabel('Tipo').selectOption('saida')
  await form.getByLabel('Valor (R$)').fill('5,00')
  await form.getByLabel('Data').fill('2002-02-27')
  await form.getByLabel('Descrição').fill(`${PREFIXO}Retirada`)
  expect(await semRolagemLateral(page)).toBe(true)
  await form.getByRole('button', { name: 'Registrar lançamento' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'registrado.' })).toBeVisible()
  await page.getByRole('button', { name: `Estornar ${PREFIXO}Retirada` }).click()
  await page.getByRole('dialog').getByLabel('Motivo do estorno').fill('valor errado')
  await page.getByRole('dialog').getByRole('button', { name: 'Estornar' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'estornado.' })).toBeVisible()
  await expect(page.getByRole('cell', { name: `${PREFIXO}Retirada` })).toHaveCount(0)
})
