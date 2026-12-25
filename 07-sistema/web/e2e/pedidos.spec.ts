import { execFileSync } from 'node:child_process'
import { expect, test, type Page } from '@playwright/test'
import { api, entrar, semRolagemLateral } from './apoio'

// Prefixo só destes testes: a limpeza apaga de verdade.
const PREFIXO = 'E2E Ped '
const CAPTURAS = process.env.CAPTURAS

function sql(comando: string) {
  return execFileSync('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'maunz', '-d', 'maunz', '-v', 'ON_ERROR_STOP=1', '-At', '-c', comando], { cwd: '..' }).toString().trim()
}

function limpar() {
  const modelos = `SELECT id FROM modelo WHERE nome LIKE '${PREFIXO}%'`
  const partes = `SELECT id FROM parte WHERE modelo_id IN (${modelos})`
  sql(`BEGIN;
    DELETE FROM pedido WHERE cliente_id IN (SELECT id FROM cliente WHERE nome LIKE '${PREFIXO}%');
    DELETE FROM opcao WHERE parte_id IN (${partes});
    DELETE FROM parte WHERE modelo_id IN (${modelos});
    DELETE FROM modelo WHERE nome LIKE '${PREFIXO}%';
    DELETE FROM papel WHERE nome LIKE '${PREFIXO}%';
    DELETE FROM cliente WHERE nome LIKE '${PREFIXO}%';
    COMMIT;`)
}

test.beforeEach(() => limpar())
test.afterEach(() => limpar())

/** Cliente e modelo publicado, com uma parte de duas opções. */
async function preparar(page: Page) {
  sql(`INSERT INTO papel (id, nome, gramatura, espessura_folha_mm) VALUES (gen_random_uuid(), '${PREFIXO}Sulfite', 90, 0.11)`)
  await api(page, 'POST', '/api/v1/clientes', { nome: `${PREFIXO}Ana`, telefone: '11999990000' })
  const papel = (await api(page, 'GET', `/api/v1/papeis?q=${encodeURIComponent(PREFIXO)}`)).corpo.itens[0]
  const medidas = { larguraCapaMm: 150, alturaCapaMm: 215, larguraMioloMm: 145, alturaMioloMm: 210, folhas: 96, espessuraCapaMm: 1.9, maximoFuros: 16, ladoFuroMm: 4, espacoFurosMm: 4, margemVerticalMm: 10, margemFuroMm: 3, comprimentoWireoMm: 210, sobraDobraMm: null }
  const dados = { nome: `${PREFIXO}Caderno`, papelId: papel.id, medidas, precoBase: 49.9 }
  const modelo = (await api(page, 'POST', '/api/v1/modelos', dados)).corpo
  const opcoes = [{ nome: 'Preto', valor: '#000000', padrao: true }, { nome: 'Azul', valor: '#2b4c7e', padrao: false, acrescimo: 6 }]
  const comPartes = (await api(page, 'PUT', `/api/v1/modelos/${modelo.id}/partes`, { versao: modelo.versao, partes: [{ codigo: 'elastico', nome: 'Elástico', permissao: 'lista', obrigatoria: true, opcoes }] })).corpo
  expect((await api(page, 'PATCH', `/api/v1/modelos/${modelo.id}`, { ...dados, publicado: true, versao: comPartes.versao })).status).toBe(200)
}

const conferir = async (page: Page, nome: string) => {
  expect(await semRolagemLateral(page)).toBe(true)
  if (CAPTURAS) await page.screenshot({ path: `${CAPTURAS}/${nome}-${test.info().project.name}.png`, fullPage: true })
}

// CA85 e CA86 (só rascunho se apaga; a recusa do enviado é provada nos testes da API).
test('lança um rascunho com dois itens, reabre e apaga', async ({ page }) => {
  await entrar(page, 'papeleiro.dev')
  await preparar(page)
  await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Pedidos' }).click()
  await page.getByRole('link', { name: 'Novo pedido' }).first().click()
  await page.getByRole('button', { name: 'Criar rascunho' }).click()
  await expect(page.getByText('Escolha o cliente.').last()).toBeVisible()
  await page.getByLabel(/^Cliente/).selectOption({ label: `${PREFIXO}Ana - 11999990000` })
  await page.getByRole('button', { name: 'Criar rascunho' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Rascunho criado.' })).toBeVisible()
  await page.reload()
  await expect(page.getByRole('heading', { name: 'Itens' })).toBeVisible()
  await expect(page.getByText('Rascunho criado.')).toHaveCount(0)
  const titulo = await page.getByRole('heading', { level: 1 }).innerText()

  const itens = page.getByRole('list', { name: 'Itens do pedido' }).getByRole('listitem')
  const adicionar = async (quantidade: string, opcao: RegExp, texto: string) => {
    await page.getByRole('link', { name: 'Adicionar item' }).click()
    await expect(page.getByLabel(/^Modelo/).locator('option', { hasText: PREFIXO })).toBeAttached()
    await page.getByLabel(/^Modelo/).selectOption({ index: await page.getByLabel(/^Modelo/).locator('option').evaluateAll((o, p) => o.findIndex((x) => x.textContent!.startsWith(p)), PREFIXO) })
    await page.getByLabel(/^Quantidade/).fill(quantidade)
    await page.getByRole('group', { name: 'Elástico' }).getByRole('radio', { name: opcao }).check()
    await page.getByLabel('Quero algo diferente').fill(texto)
    await page.getByRole('button', { name: 'Adicionar item' }).click()
  }
  await adicionar('2', /Azul/, 'Nome na capa')
  await expect(itens).toHaveCount(1)
  await expect(itens.first()).toBeFocused()
  await adicionar('1', /Preto/, '')
  await expect(itens).toHaveCount(2)
  await expect(itens.last()).toBeFocused()
  await expect(page.getByText('Total: R$ 161,70')).toBeVisible()
  await conferir(page, 'pedido')

  await page.reload()
  await expect(itens).toHaveCount(2)
  await expect(itens.first()).toContainText('2 x R$ 55,90 = R$ 111,80')
  await expect(itens.first()).toContainText('Azul')
  await expect(itens.first()).toContainText('Quero algo diferente: Nome na capa')
  await expect(itens.last()).toContainText('Preto')

  await page.getByRole('button', { name: 'Remover item 2' }).click()
  await expect(itens).toHaveCount(1)
  await expect(page.getByText('Total: R$ 111,80')).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Itens' })).toBeFocused()

  await page.getByRole('link', { name: 'Voltar para os pedidos' }).click()
  await page.getByLabel('Buscar por número ou cliente').fill(`${PREFIXO}Ana`)
  await expect(page.getByRole('link', { name: titulo })).toBeVisible()
  await expect(page.getByRole('heading', { level: 1, name: 'Pedidos' })).toBeVisible()
  await expect(page).toHaveTitle('Pedidos - Maunz')
  await page.reload() // carga direta da lista: um h1 só, inclusive depois do carregamento
  await expect(page.getByRole('heading', { level: 1 })).toHaveText(['Pedidos'])
  await expect(page).toHaveTitle('Pedidos - Maunz')
  await conferir(page, 'pedidos')
  await page.getByRole('link', { name: titulo }).click()

  await page.getByRole('button', { name: 'Apagar rascunho' }).click()
  const dialogo = page.getByRole('dialog')
  await dialogo.getByRole('button', { name: 'Apagar' }).click()
  await expect(page.getByRole('status').filter({ hasText: `${titulo} apagado.` })).toBeVisible()
  await page.getByLabel('Buscar por número ou cliente').fill(`${PREFIXO}Ana`)
  await expect(page.getByText(`Nada encontrado para “${PREFIXO}Ana”.`)).toBeVisible()
})

/** Rascunho com um item azul e um preto, lançado pela API. */
async function lancar(page: Page) {
  const modelo = (await api(page, 'GET', `/api/v1/modelos?q=${encodeURIComponent(PREFIXO)}`)).corpo.itens[0]
  const cliente = (await api(page, 'GET', `/api/v1/clientes?q=${encodeURIComponent(PREFIXO)}`)).corpo.itens[0]
  const opcoes = (await api(page, 'GET', `/api/v1/modelos/${modelo.id}`)).corpo.partes[0].opcoes
  const pedido = (await api(page, 'POST', '/api/v1/pedidos', { clienteId: cliente.id })).corpo
  const itens = ['Azul', 'Preto'].map((nome) => ({ modeloId: modelo.id, quantidade: 1, opcoes: [opcoes.find((o: { nome: string }) => o.nome === nome).id] }))
  expect((await api(page, 'PUT', `/api/v1/pedidos/${pedido.id}/itens`, { versao: pedido.versao, itens })).status).toBe(200)
  return pedido.id as string
}

test('opção desativada e modelo despublicado avisam no item e têm saída', async ({ page }) => {
  await entrar(page, 'papeleiro.dev')
  await preparar(page)
  const id = await lancar(page)
  const itens = page.getByRole('list', { name: 'Itens do pedido' }).getByRole('listitem')

  sql(`UPDATE opcao SET ativo = false, padrao = false WHERE nome = 'Azul' AND parte_id IN (SELECT id FROM parte WHERE modelo_id IN (SELECT id FROM modelo WHERE nome LIKE '${PREFIXO}%'))`)
  await page.goto(`/pedidos/${id}`)
  await expect(itens.first()).toContainText(`${PREFIXO}Caderno não vale mais: A opção Azul foi desativada na parte Elástico.`)
  await expect(page.getByText('Total: R$ 49,90')).toBeVisible()
  await expect(itens.first().getByRole('status')).toBeVisible()
  await conferir(page, 'pedido-opcao')
  await page.getByRole('link', { name: 'Trocar opções do item 1' }).click()
  await page.getByRole('button', { name: 'Salvar opções' }).click()
  await expect(page.getByText('Total: R$ 99,80')).toBeVisible()
  await expect(itens.first()).not.toContainText('não vale mais')

  sql(`UPDATE modelo SET publicado = false WHERE nome LIKE '${PREFIXO}%'`)
  await page.reload()
  for (const item of [itens.first(), itens.last()]) {
    await expect(item.getByRole('status')).toBeVisible()
    await expect(item.getByRole('status')).toContainText('Este modelo saiu do catálogo.')
    await expect(item.getByRole('button', { name: /Remover item/ })).toBeVisible()
  }
  await expect(page.getByText('Total: R$ 0,00')).toBeVisible()
  await expect(page.getByRole('link', { name: /Trocar opções|Personalizar item/ })).toHaveCount(0)
  await page.getByRole('button', { name: 'Remover item 1' }).click()
  await expect(itens).toHaveCount(1)
  await page.getByRole('button', { name: 'Remover item 1' }).click()
  await expect(page.getByText('Nenhum item ainda.')).toBeVisible()
})
