import { execFileSync } from 'node:child_process'
import { expect, test, type Page } from '@playwright/test'
import { api, entrar, semRolagemLateral } from './apoio'

// CA89 e CA233. Prefixo só destes testes: a limpeza apaga de verdade.
const PREFIXO = 'E2E Text '

function sql(comando: string) {
  return execFileSync('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'maunz', '-d', 'maunz', '-v', 'ON_ERROR_STOP=1', '-At', '-c', comando], { cwd: '..' }).toString().trim()
}

function limpar() {
  const modelos = `SELECT id FROM modelo WHERE nome LIKE '${PREFIXO}%'`
  const partes = `SELECT id FROM parte WHERE modelo_id IN (${modelos})`
  sql(`BEGIN;
    DELETE FROM pedido WHERE cliente_id IN (SELECT id FROM cliente WHERE nome LIKE '${PREFIXO}%');
    DELETE FROM pedido WHERE id IN (SELECT v.pedido_id FROM pedido_versao v JOIN item_versao i ON i.versao_id = v.id WHERE i.modelo_id IN (${modelos}));
    DELETE FROM opcao WHERE parte_id IN (${partes});
    DELETE FROM parte WHERE modelo_id IN (${modelos});
    DELETE FROM modelo WHERE nome LIKE '${PREFIXO}%';
    DELETE FROM papel WHERE nome LIKE '${PREFIXO}%';
    DELETE FROM cliente WHERE nome LIKE '${PREFIXO}%';
    COMMIT;`)
}

test.beforeEach(() => limpar())
test.afterEach(() => limpar())

/** Modelo publicado com cor e texto na frente e no verso, e um rascunho vazio. */
async function preparar(page: Page) {
  await entrar(page, 'papeleiro.dev')
  sql(`INSERT INTO papel (id, nome, gramatura, espessura_folha_mm) VALUES (gen_random_uuid(), '${PREFIXO}Sulfite', 90, 0.11)`)
  const papel = (await api(page, 'GET', `/api/v1/papeis?q=${encodeURIComponent(PREFIXO)}`)).corpo.itens[0]
  const fontes = (await api(page, 'GET', '/api/v1/fontes')).corpo.filter((f: { nome: string }) => ['Moderna', 'Manuscrita'].includes(f.nome)).map((f: { id: string }) => f.id)
  expect(fontes).toHaveLength(2)
  const medidas = { larguraCapaMm: 145, alturaCapaMm: 215, larguraMioloMm: 140, alturaMioloMm: 210, folhas: 96, espessuraCapaMm: 1.9, maximoFuros: 16, ladoFuroMm: 8, espacoFurosMm: 2.5, margemVerticalMm: 20, margemFuroMm: 3, comprimentoWireoMm: 190, sobraDobraMm: null }
  const dados = { nome: `${PREFIXO}Caderno`, papelId: papel.id, medidas, precoBase: 49.9 }
  const modelo = (await api(page, 'POST', '/api/v1/modelos', dados)).corpo
  const texto = (face: string, x: number) => ({
    codigo: `texto_${face}`, nome: `Texto (${face})`, permissao: 'livre', obrigatoria: false, opcoes: [],
    area: { face, tipo: 'texto', xMm: x, yMm: 6, larguraMm: 127, alturaMm: 203, posicaoLivre: true, corLivre: false, quantidadeMaxima: 3, limiteCaracteres: 30, fontes },
  })
  const cor = { codigo: 'cor', nome: 'Cor da capa', permissao: 'lista', obrigatoria: true, opcoes: [{ nome: 'Petróleo', valor: '#1f5560', padrao: true }] }
  const comPartes = await api(page, 'PUT', `/api/v1/modelos/${modelo.id}/partes`, { versao: modelo.versao, partes: [cor, texto('frente', 12), texto('verso', 6)] })
  expect(comPartes.status).toBe(200)
  expect((await api(page, 'PATCH', `/api/v1/modelos/${modelo.id}`, { ...dados, publicado: true, versao: comPartes.corpo.versao })).status).toBe(200)
  const cliente = (await api(page, 'POST', '/api/v1/clientes', { nome: `${PREFIXO}Ana`, telefone: '11999990000' })).corpo
  const pedido = (await api(page, 'POST', '/api/v1/pedidos', { clienteId: cliente.id })).corpo
  return { modelo: modelo.id as string, pedido: pedido.id as string }
}

const caixa = (page: Page, nome: string) => page.getByRole('button', { name: `Texto: ${nome}`, exact: true })
const centro = async (page: Page, nome: string) => ({ x: Number(await caixa(page, nome).getAttribute('data-x')), y: Number(await caixa(page, nome).getAttribute('data-y')) })

/** Arrasta a caixa o tanto pedido, em milímetros da face. */
async function arrastar(page: Page, nome: string, dx: number, dy: number) {
  // No celular a prévia fica presa no alto e o botão principal embaixo: o texto precisa estar entre os dois.
  await caixa(page, nome).evaluate((el) => window.scrollBy(0, el.getBoundingClientRect().top - window.innerHeight * 0.7))
  const face = (await page.locator('.face-textos').boundingBox())!
  const alvo = (await caixa(page, nome).boundingBox())!
  const porMm = face.width / 145
  const [x, y] = [alvo.x + alvo.width / 2, alvo.y + alvo.height / 2]
  await page.mouse.move(x, y)
  await page.mouse.down()
  await page.mouse.move(x + dx * porMm, y + dy * porMm, { steps: 5 })
  await page.mouse.up()
}

async function adicionar(page: Page, conteudo: string) {
  await page.getByRole('button', { name: 'Adicionar texto' }).click()
  await page.getByLabel('Texto', { exact: true }).fill(conteudo)
  await expect(caixa(page, conteudo)).toBeVisible()
}

// CA89, e de passagem CA03, CA18, CA22 a CA24.
test('textos_reabrem_iguais', async ({ page, browser }) => {
  test.slow() // o 3D desenhado por software é lento
  const erros: string[] = []
  page.on('pageerror', (e) => erros.push(e.message))
  const { pedido } = await preparar(page)
  await page.goto(`/pedidos/${pedido}/itens/novo`)
  const lista = page.getByLabel(/^Modelo/)
  await expect(lista.locator('option', { hasText: PREFIXO })).toBeAttached()
  await lista.selectOption({ index: await lista.locator('option').evaluateAll((o, p) => o.findIndex((x) => x.textContent!.startsWith(p)), PREFIXO) })

  await adicionar(page, 'Ana')
  await page.getByLabel('Letra', { exact: true }).selectOption({ label: 'Manuscrita' })
  await page.getByLabel('Negrito').check()
  await page.getByLabel('Cor da letra').selectOption({ label: 'Branco' })
  await page.getByRole('button', { name: 'Girar 5 graus para a direita' }).click()
  // CA03: para na borda da área segura.
  await arrastar(page, 'Ana', 300, 0)
  const borda = await centro(page, 'Ana')
  expect(borda.x).toBeLessThan(139)
  expect(borda.x).toBeGreaterThan(100)

  // CA18: apagar e desfazer devolve no mesmo lugar.
  await page.getByRole('button', { name: 'Apagar texto' }).click()
  await expect(caixa(page, 'Ana')).toHaveCount(0)
  await page.getByRole('button', { name: 'Desfazer' }).click()
  expect(await centro(page, 'Ana')).toEqual(borda)

  // CA22 a CA24: três na frente, e o quarto é recusado.
  await adicionar(page, 'Beatriz')
  await adicionar(page, 'Diário')
  await page.getByRole('button', { name: 'Adicionar texto' }).click()
  await expect(page.locator('.anuncio')).toHaveText('Esta face leva até 3 textos.')
  await expect(page.locator('.caixa-texto')).toHaveCount(3)
  await page.getByRole('button', { name: 'Verso', exact: true }).last().click()
  await adicionar(page, '2027')
  await page.getByLabel('Posição').selectOption({ label: 'Embaixo, à direita' })
  const noVerso = await centro(page, '2027')
  expect(await semRolagemLateral(page)).toBe(true)
  if (process.env.CAPTURAS) await page.screenshot({ path: `${process.env.CAPTURAS}/textos-${test.info().project.name}.png`, fullPage: true })
  await page.getByRole('button', { name: 'Adicionar item' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Item adicionado.' })).toBeVisible()

  const gravado = (await api(page, 'GET', `/api/v1/pedidos/${pedido}`)).corpo.itens[0]
  const textos = gravado.personalizacao.itens
  expect(textos.map((t: { conteudo: string }) => t.conteudo)).toEqual(['Ana', 'Beatriz', 'Diário', '2027'])
  // A posição automática vai resolvida, para a ficha.
  expect(textos[1].posicao).toMatchObject({ tipo: 'auto' })
  expect(Number(textos[1].posicao.yMm)).toBeGreaterThan(0)

  // Outro aparelho: outro contexto, sem nada guardado.
  const outro = await browser.newContext({ viewport: page.viewportSize() })
  const segunda = await outro.newPage()
  await entrar(segunda, 'papeleiro.dev')
  await segunda.goto(`/pedidos/${pedido}/itens/${gravado.id}`)
  await expect(segunda.locator('.caixa-texto')).toHaveCount(3)
  expect(await centro(segunda, 'Ana')).toEqual(borda)
  await caixa(segunda, 'Ana').focus()
  await segunda.keyboard.press('Enter')
  await expect(segunda.getByLabel('Letra', { exact: true }).locator('option:checked')).toHaveText('Manuscrita')
  await expect(segunda.getByLabel('Negrito')).toBeChecked()
  await expect(segunda.getByLabel('Cor da letra')).toHaveValue('#ffffff')
  await expect(segunda.getByRole('group', { name: 'Girar o texto' })).toContainText('5°')
  await segunda.getByRole('button', { name: 'Verso', exact: true }).last().click()
  expect(await centro(segunda, '2027')).toEqual(noVerso)
  await segunda.getByRole('button', { name: 'Salvar opções' }).click()
  await expect(segunda.getByRole('status').filter({ hasText: 'Item salvo.' })).toBeVisible()
  expect((await api(segunda, 'GET', `/api/v1/pedidos/${pedido}`)).corpo.itens[0].personalizacao.itens).toEqual(textos)
  await outro.close()
  expect(erros).toEqual([])
})

// CA233.
test('texto_por_teclado', async ({ page }) => {
  test.slow()
  const { modelo } = await preparar(page)
  await page.goto(`/catalogo/${modelo}`)
  await page.getByRole('tab', { name: 'Textos' }).click()
  await adicionar(page, 'Ana')
  const inicio = await centro(page, 'Ana')

  await arrastar(page, 'Ana', -5, 5)
  const arrastado = await centro(page, 'Ana')
  expect(arrastado.x).toBeCloseTo(inicio.x - 5, 0)
  expect(arrastado.y).toBeCloseTo(inicio.y + 5, 0)

  // Volta ao início e repete só com teclado e botões.
  await page.getByLabel('Posição').selectOption('auto')
  await caixa(page, 'Ana').focus()
  await page.keyboard.press('Shift+ArrowLeft')
  await page.keyboard.press('Shift+ArrowDown')
  const porTeclado = await centro(page, 'Ana')
  expect(porTeclado.x).toBeCloseTo(arrastado.x, 0)
  expect(porTeclado.y).toBeCloseTo(arrastado.y, 0)
  const anuncio = page.locator('.anuncio')
  await expect(anuncio).toHaveAttribute('aria-live', 'polite')
  await expect(anuncio).toContainText('mm da esquerda')

  await page.getByRole('button', { name: 'Mover para a direita' }).press('Enter')
  expect((await centro(page, 'Ana')).x).toBeCloseTo(porTeclado.x + 1, 1)
  await page.getByRole('button', { name: 'Girar 5 graus para a esquerda' }).press('Enter')
  await expect(anuncio).toHaveText('Giro de -5 graus.')
  await page.getByRole('button', { name: 'Aumentar a letra' }).press('Enter')
  await expect(anuncio).toHaveText('Letra de 13 mm.')

  // Alvos de toque e largura.
  for (const nome of ['Adicionar texto', 'Mover para cima', 'Aumentar a letra', 'Apagar texto']) expect((await page.getByRole('button', { name: nome }).boundingBox())!.height).toBeGreaterThanOrEqual(44)
  expect(await semRolagemLateral(page)).toBe(true)
})

// O cliente monta e salva pelo catálogo; o 422 do servidor aparece no campo.
test('texto_do_cliente_salva_e_mostra_o_422', async ({ page, browser }) => {
  test.slow()
  const { modelo } = await preparar(page)
  const contexto = await browser.newContext({ viewport: page.viewportSize() })
  const cliente = await contexto.newPage()
  await entrar(cliente, 'cliente.dev', `/catalogo/${modelo}`)
  await cliente.goto(`/catalogo/${modelo}`)
  await cliente.getByRole('tab', { name: 'Textos' }).click()
  await adicionar(cliente, 'Ana')
  await cliente.getByRole('tab', { name: 'Resumo' }).click()
  await cliente.route('**/api/v1/pedidos', (rota) => rota.request().method() !== 'POST' ? rota.continue() : rota.fulfill({
    status: 422, contentType: 'application/problem+json', headers: { 'Access-Control-Allow-Origin': '*' },
    body: JSON.stringify({ title: 'Confira os campos.', errors: { 'itens[0].personalizacao.itens[0].tamanhoMm': ['O tamanho da letra vai de 4 a 10 mm.'] } }),
  }), { times: 1 })
  await cliente.getByRole('button', { name: 'Salvar rascunho' }).click()
  await expect(cliente.getByRole('tab', { name: 'Textos' })).toHaveAttribute('aria-selected', 'true')
  await expect(cliente.getByRole('alert').filter({ hasText: 'Texto 1 (frente): O tamanho' })).toBeVisible()
  await caixa(cliente, 'Ana').focus()
  await cliente.keyboard.press('Enter')
  await expect(cliente.getByLabel('Tamanho da letra (mm)')).toHaveAttribute('aria-invalid', 'true')

  await cliente.getByRole('tab', { name: 'Resumo' }).click()
  await cliente.getByRole('button', { name: 'Salvar rascunho' }).click()
  await expect(cliente.getByText(/Rascunho salvo: pedido nº \d+/)).toBeVisible()
  const guardada = await cliente.evaluate(() => JSON.parse(localStorage.getItem(Object.keys(localStorage).find((k) => k.startsWith('maunz:catalogo:'))!)!))
  const pedido = (await api(cliente, 'GET', `/api/v1/pedidos/${guardada.pedidoId}`)).corpo
  expect(pedido.itens[0].personalizacao.itens[0]).toMatchObject({ conteudo: 'Ana', posicao: { tipo: 'auto' } })
  await contexto.close()
})

test('sem_status_vazio', async ({ page }) => {
  test.slow()
  const { modelo, pedido } = await preparar(page)
  const vazios = () => page.locator('[role="status"]').evaluateAll((els) => els.filter((e) => !e.textContent!.trim()).length)
  await page.goto(`/catalogo/${modelo}`)
  await expect(page.locator('.cena3d')).toHaveAttribute('data-pronto', 'true')
  for (const aba of ['Capa', 'Textos', 'Miolo', 'Extras', 'Resumo']) {
    await page.getByRole('tab', { name: aba }).click()
    expect(await vazios(), aba).toBe(0)
  }
  await page.goto(`/pedidos/${pedido}/itens/novo`)
  await expect(page.getByLabel(/^Modelo/)).toBeVisible()
  expect(await vazios()).toBe(0)
})
