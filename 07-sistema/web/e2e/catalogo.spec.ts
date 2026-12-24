import { execFileSync } from 'node:child_process'
import { expect, test, type Page } from '@playwright/test'
import { cmParaMm, lerNumero, mmParaCm } from '../src/numeros'
import { api, entrar, semRolagemLateral } from './apoio'

// Prefixo só destes testes: a limpeza apaga de verdade (a API só exclui sem apagar).
const PREFIXO = 'E2E Cat '
const CAPTURAS = process.env.CAPTURAS

function sql(comando: string) {
  return execFileSync('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'maunz', '-d', 'maunz', '-v', 'ON_ERROR_STOP=1', '-At', '-c', comando], { cwd: '..' }).toString().trim()
}

function limpar() {
  const modelos = `SELECT id FROM modelo WHERE nome LIKE '${PREFIXO}%'`
  const partes = `SELECT id FROM parte WHERE modelo_id IN (${modelos})`
  const opcoes = `SELECT id FROM opcao WHERE parte_id IN (${partes})`
  const insumos = `SELECT id FROM insumo WHERE nome LIKE '${PREFIXO}%'`
  const fornecedores = `SELECT id FROM fornecedor WHERE nome LIKE '${PREFIXO}%'`
  sql(`BEGIN;
    DELETE FROM ficha_tecnica_item WHERE ficha_id IN (SELECT id FROM ficha_tecnica WHERE modelo_id IN (${modelos}));
    DELETE FROM ficha_tecnica WHERE modelo_id IN (${modelos});
    DELETE FROM incompatibilidade WHERE opcao_a_id IN (${opcoes});
    DELETE FROM dependencia WHERE opcao_id IN (${opcoes});
    DELETE FROM opcao WHERE parte_id IN (${partes});
    DELETE FROM area_personalizavel WHERE parte_id IN (${partes});
    DELETE FROM parte WHERE modelo_id IN (${modelos});
    DELETE FROM modelo WHERE nome LIKE '${PREFIXO}%';
    DELETE FROM insumo_fornecedor WHERE insumo_id IN (${insumos}) OR fornecedor_id IN (${fornecedores});
    DELETE FROM insumo WHERE nome LIKE '${PREFIXO}%';
    DELETE FROM fornecedor WHERE nome LIKE '${PREFIXO}%';
    DELETE FROM papel WHERE nome LIKE '${PREFIXO}%';
    COMMIT;`)
}

test.beforeEach(() => limpar())
test.afterEach(() => limpar())

const criarPapel = () => sql(`INSERT INTO papel (id, nome, gramatura, espessura_folha_mm) VALUES (gen_random_uuid(), '${PREFIXO}Sulfite', 90, 0.11)`)
const semRolar = async (page: Page) => expect(await semRolagemLateral(page)).toBe(true)
const captura = async (page: Page, nome: string) => {
  if (CAPTURAS) await page.screenshot({ path: `${CAPTURAS}/${nome}-${test.info().project.name}.png`, fullPage: true })
}

/** Modelo publicável montado pela API, para os testes de ficha. */
async function prepararModelo(page: Page) {
  criarPapel()
  const papel = (await api(page, 'GET', `/api/v1/papeis?q=${encodeURIComponent(PREFIXO)}`)).corpo.itens.find((p: { nome: string }) => p.nome === `${PREFIXO}Sulfite`)
  const medidas = { larguraCapaMm: 150, alturaCapaMm: 215, larguraMioloMm: 145, alturaMioloMm: 210, folhas: 96, espessuraCapaMm: 1.9, maximoFuros: 16, ladoFuroMm: 4, espacoFurosMm: 4, margemVerticalMm: 10, margemFuroMm: 3, comprimentoWireoMm: 210, sobraDobraMm: null }
  const modelo = (await api(page, 'POST', '/api/v1/modelos', { nome: `${PREFIXO}Caderno A5`, papelId: papel.id, medidas, precoBase: 49.9 })).corpo
  const opcoes = [{ nome: 'Preto', valor: '#000000', padrao: true }, { nome: 'Azul', valor: '#2b4c7e', padrao: false }]
  return (await api(page, 'PUT', `/api/v1/modelos/${modelo.id}/partes`, { versao: modelo.versao, partes: [{ codigo: 'elastico', nome: 'Elástico', permissao: 'lista', obrigatoria: true, opcoes }] })).corpo
}

test('números no formato brasileiro e conversão entre cm e mm', () => {
  expect(lerNumero('1.234,5', 4)).toBe(1234.5)
  expect(lerNumero('0,1250', 4)).toBe(0.125)
  expect(lerNumero('', 2)).toBeNull()
  for (const ruim of ['2.5', 'abc', '1,23456', '0.125']) expect(lerNumero(ruim, 4)).toBeUndefined()
  expect(cmParaMm('14,8')).toBe(148)
  expect(cmParaMm('0,19')).toBe(1.9)
  expect(cmParaMm('21,005')).toBe(210.05)
  expect(cmParaMm('1,2345')).toBeUndefined()
  expect(mmParaCm(1.9)).toBe('0,19')
  expect(mmParaCm(210.05)).toBe('21,005')
  expect(mmParaCm(null)).toBe('')
})

test('insumo com dois fornecedores e um principal', async ({ page }) => {
  await entrar(page, 'estoque.dev', '/insumos/novo')
  for (const nome of ['Norte', 'Sul']) await api(page, 'POST', '/api/v1/fornecedores', { nome: `${PREFIXO}${nome}` })
  await page.getByLabel('Nome').fill(`${PREFIXO}Elástico`)
  await page.getByLabel(/^Unidade/).selectOption({ label: 'Metro' })
  await page.getByLabel('Custo por unidade').fill('2.5')
  await page.getByRole('button', { name: 'Salvar', exact: true }).click()
  await expect(page.getByText('O ponto não separa os decimais. Use vírgula para os centavos, como 2,50.')).toBeVisible()
  await expect(page.getByLabel('Custo por unidade')).toBeFocused()
  await page.getByLabel('Custo por unidade').fill('0,1250')
  await page.getByLabel('Estoque mínimo').fill('12,5')
  await page.getByRole('button', { name: 'Salvar', exact: true }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Insumo cadastrado.' })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Fornecedores deste insumo' })).toBeVisible()

  const adicionar = page.getByRole('button', { name: 'Adicionar fornecedor' })
  await adicionar.click()
  await adicionar.click()
  const primeiro = page.getByRole('group', { name: 'Fornecedor 1' })
  const segundo = page.getByRole('group', { name: 'Fornecedor 2' })
  await primeiro.getByRole('combobox').selectOption({ label: `${PREFIXO}Norte` })
  await primeiro.getByLabel('Último custo').fill('0,1100')
  await segundo.getByRole('combobox').selectOption({ label: `${PREFIXO}Sul` })
  await segundo.getByLabel('Código no fornecedor').fill('EL-7')
  await segundo.getByLabel('Principal').check()
  await expect(primeiro.getByLabel('Principal')).not.toBeChecked()
  await page.getByRole('button', { name: 'Salvar fornecedores' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Fornecedores salvos.' })).toBeVisible()
  await semRolar(page)

  const id = page.url().split('/').pop()
  const gravado = (await api(page, 'GET', `/api/v1/insumos/${id}`)).corpo
  expect(gravado).toMatchObject({ custoUnitario: 0.125, estoqueMinimo: 12.5, unidade: 'm' })
  expect(gravado.fornecedores.map((f: { preferido: boolean }) => f.preferido)).toEqual([false, true])
  expect(gravado.fornecedores[1].codigoFornecedor).toBe('EL-7')

  // o salvamento dos dados usa a versão nova, sem conflito falso
  await page.getByLabel('Estoque mínimo').fill('13')
  await page.getByRole('button', { name: 'Salvar', exact: true }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Insumo salvo.' })).toBeVisible()

  // outra pessoa salva no meio: mesmo aviso de conflito dos outros cadastros
  await page.goto(`/insumos/${id}`)
  await page.getByRole('group', { name: 'Fornecedor 1' }).getByLabel('Código no fornecedor').fill('N-1')
  const atual = (await api(page, 'GET', `/api/v1/insumos/${id}`)).corpo
  await api(page, 'PATCH', `/api/v1/insumos/${id}`, { ...atual, estoqueMinimo: 20 })
  await page.getByRole('button', { name: 'Salvar fornecedores' }).click()
  await expect(page.getByRole('alert').filter({ hasText: 'Alguém alterou este insumo' })).toBeVisible()
  await page.getByRole('button', { name: 'Manter o que digitei' }).click()
  await page.getByRole('button', { name: 'Salvar fornecedores' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Fornecedores salvos.' })).toBeVisible()
})

test('modelo: parte com duas opções, publicar incompleto mostra o que falta', async ({ page }) => {
  await entrar(page, 'papeleiro.dev', '/modelos/novo')
  criarPapel()
  await page.reload()
  await page.getByLabel('Nome').fill(`${PREFIXO}Caderno`)
  await page.getByLabel('Papel do miolo').selectOption({ label: `${PREFIXO}Sulfite (90 g)` })
  await page.getByLabel('Preço base').fill('49,90')
  const medidas: [string, string][] = [['Largura da capa', '15'], ['Altura da capa', '21,5'], ['Largura do miolo', '14,8'], ['Altura do miolo', '21'], ['Espessura da capa', '0,19'],
    ['Lado do furo', '0,4'], ['Espaço entre furos', '0,4'], ['Margem de cima', '1'], ['Margem do furo', '0,3'], ['Comprimento do wire-o', '21'], ['Folhas do miolo', '96'], ['Máximo de furos', '16']]
  for (const [rotulo, valor] of medidas) await page.getByLabel(rotulo).fill(valor)
  await page.getByRole('button', { name: 'Salvar', exact: true }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Modelo cadastrado.' })).toBeVisible()
  await expect(page.getByText('Rascunho: os clientes ainda não veem')).toBeVisible()
  const id = new URL(page.url()).pathname.split('/').pop()
  expect((await api(page, 'GET', `/api/v1/modelos/${id}`)).corpo.medidas).toMatchObject({ larguraCapaMm: 150, alturaCapaMm: 215, espessuraCapaMm: 1.9 })
  await expect(page.getByLabel('Altura da capa')).toHaveValue('21,5')
  await semRolar(page)
  await captura(page, 'modelo-dados')

  const secoes = page.getByRole('navigation', { name: 'Seções do modelo' })
  await secoes.getByRole('link', { name: 'Partes' }).click()
  await page.getByRole('button', { name: 'Adicionar parte' }).click()
  await page.getByLabel('Nome da parte').fill('Elástico')
  for (const [n, nome, cor] of [[1, 'Preto', '#000000'], [2, 'Azul', '#2b4c7e']] as const) {
    await page.getByRole('button', { name: 'Adicionar opção na parte 1' }).click()
    const opcao = page.getByRole('group', { name: `Opção ${n}` })
    await opcao.getByLabel('Nome da opção').fill(nome)
    await opcao.getByLabel('Como aparece no 3D').fill(cor)
  }
  // o foco segue o item movido; no topo, vai para o outro botão
  await page.getByRole('button', { name: 'Subir opção 2 da parte 1' }).press('Enter')
  await expect(page.getByRole('group', { name: 'Opção 1' }).getByLabel('Nome da opção')).toHaveValue('Azul')
  await expect(page.getByRole('button', { name: 'Descer opção 1 da parte 1' })).toBeFocused()
  await page.getByLabel('Escolher a cor da opção 1 da parte 1').fill('#112233')
  await expect(page.getByRole('group', { name: 'Opção 1' }).getByLabel('Como aparece no 3D')).toHaveValue('#112233')

  // mover a parte leva as opções junto e o foco
  await page.getByRole('button', { name: 'Adicionar parte' }).click()
  const parte2 = page.getByRole('group', { name: 'Parte 2' })
  await parte2.getByLabel('Nome da parte').fill('Capa')
  await parte2.getByLabel('O que o cliente pode fazer').selectOption('fixa')
  await page.getByRole('button', { name: 'Subir parte 2' }).click()
  await expect(page.getByRole('button', { name: 'Descer parte 1' })).toBeFocused()
  const parte1 = page.getByRole('group', { name: 'Parte 1' })
  await expect(parte1.getByLabel('Nome da parte')).toHaveValue('Capa')
  await expect(parte1.getByLabel('Nome da opção')).toHaveCount(0)
  await expect(parte2.getByLabel('Nome da parte')).toHaveValue('Elástico')
  await expect(parte2.getByLabel('Nome da opção')).toHaveCount(2)
  await page.getByRole('button', { name: 'Descer parte 1' }).press('Enter')
  await expect(page.getByRole('button', { name: 'Subir parte 2' })).toBeFocused()
  await expect(parte1.getByLabel('Nome da opção')).toHaveCount(2)
  await expect(parte1.getByLabel('Nome da opção').first()).toHaveValue('Azul')
  await page.getByRole('button', { name: 'Remover parte 2' }).click()

  // sair da seção com alterações pede confirmação
  await secoes.getByRole('link', { name: 'Publicar' }).click()
  const saida = page.getByRole('dialog', { name: 'Sair sem salvar?' })
  await saida.getByRole('button', { name: 'Continuar editando' }).click()
  await page.getByRole('button', { name: 'Salvar partes' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Partes salvas.' })).toBeVisible()
  await semRolar(page)
  await captura(page, 'modelo-partes')

  await secoes.getByRole('link', { name: 'Publicar' }).click()
  await page.getByRole('button', { name: 'Publicar' }).click()
  const falta = page.getByRole('alert').filter({ hasText: 'Ainda falta' })
  await expect(falta.getByRole('listitem')).toHaveText(['A parte "Elástico" precisa de uma opção padrão ativa.'])

  await secoes.getByRole('link', { name: 'Partes' }).click()
  await page.getByRole('group', { name: 'Opção 1' }).getByLabel('Opção padrão').check()
  await page.getByRole('button', { name: 'Salvar partes' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Partes salvas.' })).toBeVisible()

  await secoes.getByRole('link', { name: 'Combinações' }).click()
  await page.getByRole('button', { name: 'Adicionar combinação proibida' }).click()
  const proibida = page.getByRole('group', { name: 'Combinação proibida 1' })
  await proibida.getByLabel('Opção').selectOption({ label: 'Elástico: Azul' })
  await proibida.getByLabel('Não vai com').selectOption({ label: 'Elástico: Preto' })
  await page.getByRole('button', { name: 'Salvar combinações' }).click()
  await expect(proibida.getByText('Explique a incompatibilidade ao cliente.')).toBeVisible()
  await proibida.getByLabel('Explicação para o cliente').fill('Só uma cor.')
  await page.getByRole('button', { name: 'Salvar combinações' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Combinações salvas.' })).toBeVisible()

  await secoes.getByRole('link', { name: 'Publicar' }).click()
  await page.getByRole('button', { name: 'Publicar' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Modelo publicado.' })).toBeVisible()
  await page.getByRole('link', { name: 'Voltar para a lista' }).click()
  await page.getByLabel('Buscar modelo').fill(PREFIXO)
  await expect(page.getByText(/Publicado/).first()).toBeVisible()
  await semRolar(page)
})

test('ficha técnica: criar, tornar vigente e criar outra a partir dela', async ({ page }) => {
  await entrar(page, 'papeleiro.dev')
  const modelo = await prepararModelo(page)
  await api(page, 'POST', '/api/v1/insumos', { nome: `${PREFIXO}Elástico`, unidade: 'm' })
  await api(page, 'POST', '/api/v1/insumos', { nome: `${PREFIXO}Papel`, unidade: 'folha' })
  await page.goto(`/modelos/${modelo.id}?secao=ficha`)
  await page.getByRole('button', { name: 'Criar ficha' }).click()
  const item1 = page.getByRole('group', { name: 'Item 1' })
  await item1.getByLabel('Insumo').selectOption({ label: `${PREFIXO}Papel (folha)` })
  await item1.getByLabel('Quantidade').fill('96')
  await page.getByRole('button', { name: 'Adicionar item' }).click()
  const item2 = page.getByRole('group', { name: 'Item 2' })
  await item2.getByLabel('Insumo').selectOption({ label: `${PREFIXO}Elástico (m)` })
  await item2.getByLabel('Quando entra').selectOption({ label: 'Só com Elástico: Preto' })
  await item2.getByLabel('Consumo').selectOption({ label: 'Corte do elástico' })
  await expect(item2.getByLabel('Quantidade')).toHaveCount(0)
  await semRolar(page)
  await captura(page, 'ficha-edicao')
  await page.getByRole('button', { name: 'Salvar ficha' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Ficha 1 salva.' })).toBeVisible()

  const ficha1 = page.getByRole('article', { name: 'Ficha 1' })
  await ficha1.getByRole('button', { name: 'Tornar vigente' }).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Tornar vigente' }).click()
  await expect(ficha1.getByText('Vigente', { exact: true })).toBeVisible()
  await expect(ficha1).toContainText('Corte do elástico, só com Elástico: Preto')

  await ficha1.getByRole('button', { name: 'Criar nova ficha a partir desta' }).click()
  await expect(page.getByRole('heading', { name: 'Nova ficha a partir da 1' })).toBeVisible()
  const papel = page.getByRole('group').filter({ has: page.getByLabel('Quantidade') })
  await expect(papel.getByLabel('Quantidade')).toHaveValue('96')
  await papel.getByLabel('Quantidade').fill('100,5')
  await page.getByRole('button', { name: 'Salvar ficha' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Ficha 2 salva.' })).toBeVisible()
  await expect(page.getByRole('article', { name: 'Ficha 2' })).toContainText('100,5 folha')
  await expect(ficha1).toContainText('96 folha')
  await semRolar(page)
  await captura(page, 'ficha-tecnica')
})

test('sem papel cadastrado, o modelo novo explica; falha na carga oferece tentar de novo', async ({ page }) => {
  await entrar(page, 'papeleiro.dev')
  await page.route('**/api/v1/papeis?*', (r) => r.abort())
  await page.goto('/modelos/novo')
  await expect(page.getByRole('button', { name: 'Tentar de novo' })).toBeVisible()
  await page.unroute('**/api/v1/papeis?*')
  await page.route('**/api/v1/papeis?*', (r) => r.fulfill({ json: { itens: [], total: 0, pagina: 1, tamanho: 100 }, headers: { 'access-control-allow-origin': '*' } }))
  await page.getByRole('button', { name: 'Tentar de novo' }).click()
  await expect(page.getByText('Nenhum papel cadastrado.')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Salvar' })).toBeDisabled()
})

/** Mexe no login guardado, como se o tempo tivesse passado. */
const envelhecer = (page: Page, segundos: number, renovacao?: string) =>
  page.evaluate(
    ([s, r]) => {
      const chave = Object.keys(sessionStorage).find((k) => k.startsWith('oidc.user:'))!
      const pessoa = JSON.parse(sessionStorage.getItem(chave)!)
      pessoa.expires_at = Math.floor(Date.now() / 1000) + s
      if (r) pessoa.refresh_token = r
      sessionStorage.setItem(chave, JSON.stringify(pessoa))
    },
    [segundos, renovacao] as const,
  )

const renovou = (page: Page) => page.waitForResponse((r) => r.url().endsWith('/protocol/openid-connect/token') && !!r.request().postData()?.includes('grant_type=refresh_token'))

test('a sessão se renova sozinha antes de vencer', async ({ page }) => {
  await entrar(page, 'papeleiro.dev', '/insumos')
  await envelhecer(page, 20)
  const espera = renovou(page)
  await page.reload()
  expect((await espera).status()).toBe(200)
  await expect(page.getByRole('heading', { name: 'Insumos' })).toBeVisible()
})

test('renovação que falha no meio do formulário não perde o digitado', async ({ page }) => {
  await entrar(page, 'papeleiro.dev', '/insumos/novo')
  await page.getByLabel('Nome').fill(`${PREFIXO}Sessão`)
  await page.getByLabel(/^Unidade/).selectOption({ label: 'Unidade' })
  await envelhecer(page, -10, 'invalido')
  await page.getByRole('button', { name: 'Salvar' }).click()
  const aviso = page.getByRole('dialog', { name: 'Sua sessão acabou' })
  await expect(aviso).toBeVisible()
  const janela = page.waitForEvent('popup')
  await aviso.getByRole('button', { name: 'Entrar de novo' }).click()
  const popup = await janela
  // o Keycloak ainda lembra do navegador; se não lembrar, pede a senha
  const usuario = popup.locator('#username')
  if (await usuario.isVisible({ timeout: 3000 }).catch(() => false)) {
    await usuario.fill('papeleiro.dev')
    await popup.locator('#password').fill('dev123')
    await popup.locator('#kc-login').click()
  }
  await expect(aviso).toBeHidden()
  await expect(page.getByLabel('Nome')).toHaveValue(`${PREFIXO}Sessão`)
  await page.getByRole('button', { name: 'Salvar' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Insumo cadastrado.' })).toBeVisible()
})

test('papel do miolo: cadastra, edita e usa num modelo novo', async ({ page }) => {
  await entrar(page, 'papeleiro.dev', '/papeis/novo')
  await page.getByLabel('Nome').fill(`${PREFIXO}Pólen`)
  await page.getByLabel('Gramatura').fill('80')
  await page.getByLabel('Espessura da folha').fill('0.12')
  await page.getByRole('button', { name: 'Salvar' }).click()
  await expect(page.getByText('O ponto não separa os decimais.')).toBeVisible()
  await page.getByLabel('Espessura da folha').fill('0,12')
  await page.getByRole('button', { name: 'Salvar' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Papel cadastrado.' })).toBeVisible()
  await page.getByLabel('Buscar papel').fill(PREFIXO)
  await page.getByRole('link', { name: `${PREFIXO}Pólen` }).click()
  await expect(page.getByRole('button', { name: 'Excluir' })).toHaveCount(0)
  await page.getByLabel('Espessura da folha').fill('0,125')
  await page.getByRole('button', { name: 'Salvar' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Papel salvo.' })).toBeVisible()
  await semRolar(page)

  await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Modelos' }).click()
  await page.getByRole('link', { name: 'Cadastrar modelo' }).first().click()
  await page.getByLabel('Papel do miolo').selectOption({ label: `${PREFIXO}Pólen (80 g)` })
})
