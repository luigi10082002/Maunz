import { execFileSync } from 'node:child_process'
import { readFileSync } from 'node:fs'
import { expect, test, type Page } from '@playwright/test'
import { api, entrar, semRolagemLateral } from './apoio'

// Prefixo só destes testes: a limpeza apaga de verdade.
const PREFIXO = 'E2E Relatorio '
const INSUMO = `${PREFIXO}Papel`

function limpar() {
  const insumos = `SELECT id FROM insumo WHERE nome LIKE '${PREFIXO}%'`
  // O livro do estoque só aceita inclusão: sai com os gatilhos desligados nesta transação.
  const comando = `BEGIN;
    SET LOCAL session_replication_role = replica;
    DELETE FROM movimento_estoque WHERE insumo_id IN (${insumos});
    DELETE FROM insumo WHERE nome LIKE '${PREFIXO}%';
    COMMIT;`
  execFileSync('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'maunz', '-d', 'maunz', '-v', 'ON_ERROR_STOP=1', '-c', comando], { cwd: '..' })
}

test.beforeEach(() => limpar())
test.afterEach(() => limpar())

/** Um insumo com perda hoje, para o consumo ter linha com dinheiro. */
async function preparar(page: Page) {
  const insumo = await api(page, 'POST', '/api/v1/insumos', { nome: INSUMO, unidade: 'folha', custoUnitario: 1.5, estoqueMinimo: 0 })
  expect(insumo.status).toBe(201)
  for (const [tipo, quantidade] of [['sobra', 2000], ['perda', 1000]] as const) {
    const movimento = await api(page, 'POST', `/api/v1/estoque/${insumo.corpo.id}/movimentos`, { tipo, quantidade, observacao: 'Teste' }, { 'Idempotency-Key': crypto.randomUUID() })
    expect(movimento.status).toBe(201)
  }
}

/** O que a tela escreve, como o CSV escreve: sem "R$", sem separar milhares e com os centavos. */
const normalizar = (texto: string) => {
  const t = texto.replace(/R\$\s/, '').replace(/\./g, '').trim()
  return /^-?\d+(,\d+)?$/.test(t) ? String(Number(t.replace(',', '.'))) : t
}

test('periodo_invalido', async ({ page }) => {
  await entrar(page, 'financeiro.dev', '/relatorios?de=2027-02-01&ate=2027-01-01')
  const ate = page.getByLabel('Até')
  await expect(ate).toHaveAttribute('aria-invalid', 'true')
  await expect(page.getByRole('alert')).toHaveText('O fim é antes do começo.')
  await ate.fill('2028-02-02')
  await expect(page.getByRole('alert')).toHaveText('O período passa de 366 dias.')
  await expect(page.getByRole('button', { name: 'Baixar CSV' })).toHaveCount(0)
  await ate.fill('2028-02-01')
  await expect(page.getByRole('button', { name: 'Baixar CSV' })).toBeVisible()
  await expect(ate).not.toHaveAttribute('aria-invalid')
  expect(await semRolagemLateral(page)).toBe(true)
})

test('csv_confere_com_tela', async ({ page }) => {
  await entrar(page, 'papeleiro.dev')
  await preparar(page)
  await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Relatórios' }).click()
  await page.getByRole('navigation', { name: 'Relatório' }).getByRole('link', { name: 'Consumo' }).click()
  const tabela = page.getByRole('table', { name: 'Consumo' })
  await expect(tabela.getByRole('cell', { name: INSUMO })).toBeVisible()
  expect(await semRolagemLateral(page)).toBe(true)

  const espera = page.waitForEvent('download')
  await page.getByRole('button', { name: 'Baixar CSV' }).click()
  const baixado = await espera
  expect(baixado.suggestedFilename()).toMatch(/^consumo_\d{4}-\d{2}-01_\d{4}-\d{2}-\d{2}\.csv$/)
  const texto = readFileSync(await baixado.path(), 'utf8')
  expect(texto.startsWith('﻿')).toBe(true)
  const [cabecalho, ...linhas] = texto.slice(1).trim().split('\r\n').map((l) => l.split(';'))
  expect(cabecalho).toEqual(['Insumo', 'Unidade', 'Produção', 'Perda', 'Custo da produção', 'Custo da perda', 'Custo'])
  expect(linhas.find((l) => l[0] === INSUMO)![6]).toBe('1500,00')

  const daTela = await tabela.locator('tbody tr').evaluateAll((trs) => trs.map((tr) => [...tr.querySelectorAll('td')].map((td) => td.textContent!)))
  expect(daTela.map((l) => l.map(normalizar))).toEqual(linhas.map((l) => l.map(normalizar)))
})

test('painel_leva_ao_relatorio_de_vendas', async ({ page }) => {
  await entrar(page, 'financeiro.dev')
  await page.getByRole('link', { name: 'Relatório de vendas do mês' }).click()
  await expect(page).toHaveURL(/\/relatorios\?relatorio=vendas&de=\d{4}-\d{2}-01&ate=/)
  await expect(page.getByRole('heading', { level: 2, name: 'Vendas' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Baixar CSV' })).toBeVisible()
  expect(await semRolagemLateral(page)).toBe(true)
})
