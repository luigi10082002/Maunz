import { execFileSync } from 'node:child_process'
import { expect, test, type Browser, type Page } from '@playwright/test'
import { api, entrar, semRolagemLateral } from './apoio'

// CA231 e CA232. Prefixo só destes testes: a limpeza apaga de verdade.
const PREFIXO = 'E2E Mont '

function sql(comando: string) {
  return execFileSync('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'maunz', '-d', 'maunz', '-v', 'ON_ERROR_STOP=1', '-At', '-c', comando], { cwd: '..' }).toString().trim()
}

function limpar() {
  const modelos = `SELECT id FROM modelo WHERE nome LIKE '${PREFIXO}%'`
  const partes = `SELECT id FROM parte WHERE modelo_id IN (${modelos})`
  sql(`BEGIN;
    DELETE FROM pedido WHERE id IN (SELECT v.pedido_id FROM pedido_versao v JOIN item_versao i ON i.versao_id = v.id WHERE i.modelo_id IN (${modelos}));
    DELETE FROM opcao WHERE parte_id IN (${partes});
    DELETE FROM parte WHERE modelo_id IN (${modelos});
    DELETE FROM modelo WHERE nome LIKE '${PREFIXO}%';
    DELETE FROM papel WHERE nome LIKE '${PREFIXO}%';
    COMMIT;`)
}

test.beforeEach(() => limpar())
test.afterEach(() => limpar())

/** Modelo publicado com cor (capa) e elástico (extras), criado pelo papeleiro numa janela à parte. */
async function preparar(browser: Browser) {
  const contexto = await browser.newContext()
  const page = await contexto.newPage()
  await entrar(page, 'papeleiro.dev')
  sql(`INSERT INTO papel (id, nome, gramatura, espessura_folha_mm) VALUES (gen_random_uuid(), '${PREFIXO}Sulfite', 90, 0.11)`)
  const papel = (await api(page, 'GET', `/api/v1/papeis?q=${encodeURIComponent(PREFIXO)}`)).corpo.itens[0]
  const medidas = { larguraCapaMm: 145, alturaCapaMm: 215, larguraMioloMm: 140, alturaMioloMm: 210, folhas: 96, espessuraCapaMm: 1.9, maximoFuros: 16, ladoFuroMm: 8, espacoFurosMm: 2.5, margemVerticalMm: 20, margemFuroMm: 3, comprimentoWireoMm: 190, sobraDobraMm: null }
  const dados = { nome: `${PREFIXO}Caderno`, papelId: papel.id, medidas, precoBase: 49.9 }
  const modelo = (await api(page, 'POST', '/api/v1/modelos', dados)).corpo
  const op = (nome: string, valor: string, extra: object = {}) => ({ nome, valor, padrao: false, ...extra })
  const parte = (codigo: string, nome: string, opcoes: object[]) => ({ codigo, nome, permissao: 'lista', obrigatoria: true, opcoes })
  const partes = [
    parte('cor', 'Cor da capa', [op('Petróleo', '#1f5560', { padrao: true }), op('Mostarda', '#d79b2e', { acrescimo: 4 })]),
    parte('elastico', 'Elástico', [op('Sem elástico', 'sem', { padrao: true }), op('Azul-escuro', '#1f2f57', { acrescimo: 6 })]),
  ]
  const comPartes = await api(page, 'PUT', `/api/v1/modelos/${modelo.id}/partes`, { versao: modelo.versao, partes })
  expect(comPartes.status).toBe(200)
  expect((await api(page, 'PATCH', `/api/v1/modelos/${modelo.id}`, { ...dados, publicado: true, versao: comPartes.corpo.versao })).status).toBe(200)
  await contexto.close()
  return modelo.id as string
}

const cena = (page: Page) => page.locator('.cena3d')
const principal = (page: Page) => page.locator('.salvar button')

test('montagem_sem_login_vira_pedido', async ({ page, browser }) => {
  test.slow() // o 3D desenhado por software é lento
  const erros: string[] = []
  page.on('pageerror', (e) => erros.push(e.message))
  await preparar(browser)

  await page.goto('/')
  await page.getByRole('link', { name: 'Ver os modelos' }).click()
  await page.getByRole('link', { name: `Montar ${PREFIXO}Caderno` }).click()
  await expect(cena(page)).toHaveAttribute('data-pronto', 'true')
  await page.getByRole('radio', { name: /Mostarda/ }).check()
  await page.getByRole('tab', { name: 'Textos' }).click()
  await expect(page.getByRole('tabpanel')).toContainText('Este modelo não aceita texto na capa.')
  await page.getByRole('tab', { name: 'Extras' }).click()
  await page.getByRole('radio', { name: /Azul-escuro/ }).check()
  await expect(principal(page)).toHaveText('Continuar: Resumo')
  await principal(page).click()
  await page.getByLabel('Quantidade').fill('2')
  await page.getByLabel('Quero algo diferente').fill('Nome Ana na capa')
  expect(await semRolagemLateral(page)).toBe(true)

  // Fica no aparelho: recarregar não perde (CA14).
  await page.reload()
  await expect(page.getByLabel('Quero algo diferente')).toHaveValue('Nome Ana na capa')
  await page.getByRole('button', { name: 'Entrar e salvar' }).click()
  await page.locator('#username').fill('cliente.dev')
  await page.locator('#password').fill('dev123')
  await page.locator('#kc-login').click()

  // Volta à montagem e o rascunho é gravado sem outro toque.
  const salvo = page.getByText(/Rascunho salvo: pedido nº \d+/)
  await expect(salvo).toContainText('119,80') // (49,90 + 4 + 6) x 2
  const aviso = (await salvo.textContent())!
  const guardada = await page.evaluate(() => JSON.parse(localStorage.getItem(Object.keys(localStorage).find((k) => k.startsWith('maunz:catalogo:'))!)!))
  const pedido = (await api(page, 'GET', `/api/v1/pedidos/${guardada.pedidoId}`)).corpo
  expect(pedido.situacao).toBe('rascunho')
  expect(pedido.itens).toHaveLength(1)
  expect(Number(pedido.itens[0].quantidade)).toBe(2)
  expect(pedido.itens[0].opcoes.map((o: { nome: string }) => o.nome).sort()).toEqual(['Azul-escuro', 'Mostarda'])
  expect(pedido.itens[0].personalizacao.queroAlgoDiferente).toBe('Nome Ana na capa')

  // Salvar de novo troca o mesmo rascunho.
  await page.getByLabel('Quantidade').fill('1')
  await page.getByRole('button', { name: 'Salvar rascunho' }).click()
  await expect(salvo).toContainText('59,90')
  expect((await salvo.textContent())!.split(',')[0]).toBe(aviso.split(',')[0])
  await expect(page.getByRole('navigation', { name: 'Principal' }).getByRole('link')).toHaveText(['Modelos', 'Meus pedidos', 'Minha conta'])
  expect(erros).toEqual([])
})

test('personalizador_tempo', async ({ page, browser, isMobile }) => {
  test.skip(!isMobile, 'A meta é no celular.')
  test.slow()
  const id = await preparar(browser)
  // 4G simulado (o perfil do Lighthouse): 1,6 Mbit/s de descida, 750 kbit/s de subida, 150 ms.
  const rede = await page.context().newCDPSession(page)
  await rede.send('Network.emulateNetworkConditions', { offline: false, latency: 150, downloadThroughput: 200_000, uploadThroughput: 93_750 })
  const inicio = Date.now()
  await page.goto(`/catalogo/${id}`)
  await expect(page.getByRole('radio', { name: /Mostarda/ })).toBeVisible()
  const opcoes = Date.now() - inicio
  await expect(cena(page)).toHaveAttribute('data-pronto', 'true', { timeout: 60_000 })
  const pronto = Date.now() - inicio
  // RNF03 (3 s) é meta: a medida fica registrada e não reprova o teste.
  const medida = `opções em ${opcoes} ms, 3D pronto em ${pronto} ms`
  test.info().annotations.push({ type: 'personalizador-ms', description: medida })
  console.log(`[personalizador_tempo] ${medida}`)
})

test('three_fora_do_pacote_inicial', async ({ page, browser, request }) => {
  const html = await (await request.get('/')).text()
  test.skip(html.includes('/@vite/client'), 'Só no site compilado (vite preview).')
  test.slow()
  const id = await preparar(browser)
  const baixados: Promise<string>[] = []
  page.on('response', (r) => r.status() === 200 && r.url().endsWith('.js') && baixados.push(r.text()))
  const temThree = async () => (await Promise.all(baixados)).some((codigo) => codigo.includes('WebGLRenderer'))

  await page.goto('/catalogo')
  await expect(page.getByRole('link', { name: `Montar ${PREFIXO}Caderno` })).toBeVisible()
  expect(baixados.length).toBeGreaterThan(0)
  expect(await temThree()).toBe(false)
  await page.goto(`/catalogo/${id}`)
  await expect(cena(page)).toHaveAttribute('data-pronto', 'true')
  expect(await temThree()).toBe(true) // controle: o texto procurado é mesmo o do Three.js
})
