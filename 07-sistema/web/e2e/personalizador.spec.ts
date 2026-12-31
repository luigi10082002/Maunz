import { execFileSync } from 'node:child_process'
import { expect, test, type Page } from '@playwright/test'
import { lerAparencia } from '../src/personalizador/peca'
import { api, entrar, semRolagemLateral } from './apoio'

// Prefixo só destes testes: a limpeza apaga de verdade.
const PREFIXO = 'E2E Pers '
const CAPTURAS = process.env.CAPTURAS

function sql(comando: string) {
  return execFileSync('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'maunz', '-d', 'maunz', '-v', 'ON_ERROR_STOP=1', '-At', '-c', comando], { cwd: '..' }).toString().trim()
}

function limpar() {
  const modelos = `SELECT id FROM modelo WHERE nome LIKE '${PREFIXO}%'`
  const partes = `SELECT id FROM parte WHERE modelo_id IN (${modelos})`
  const opcoes = `SELECT id FROM opcao WHERE parte_id IN (${partes})`
  sql(`BEGIN;
    DELETE FROM pedido WHERE cliente_id IN (SELECT id FROM cliente WHERE nome LIKE '${PREFIXO}%');
    DELETE FROM incompatibilidade WHERE opcao_a_id IN (${opcoes});
    DELETE FROM dependencia WHERE opcao_id IN (${opcoes});
    DELETE FROM opcao WHERE parte_id IN (${partes});
    DELETE FROM parte WHERE modelo_id IN (${modelos});
    DELETE FROM modelo WHERE nome LIKE '${PREFIXO}%';
    DELETE FROM papel WHERE nome LIKE '${PREFIXO}%';
    DELETE FROM cliente WHERE nome LIKE '${PREFIXO}%';
    COMMIT;`)
}

test.beforeEach(() => limpar())
test.afterEach(() => limpar())

const op = (nome: string, valor: unknown, extra: object = {}) => ({ nome, valor, padrao: false, ...extra })

/** Modelo publicado com capa, acabamento (com desconto), elástico, tag e wire-o, e um rascunho vazio. */
async function preparar(page: Page) {
  sql(`INSERT INTO papel (id, nome, gramatura, espessura_folha_mm) VALUES (gen_random_uuid(), '${PREFIXO}Sulfite', 75, 0.1)`)
  const papel = (await api(page, 'GET', `/api/v1/papeis?q=${encodeURIComponent(PREFIXO)}`)).corpo.itens[0]
  const medidas = { larguraCapaMm: 145, alturaCapaMm: 215, larguraMioloMm: 140, alturaMioloMm: 210, folhas: 96, espessuraCapaMm: 1.9, maximoFuros: 16, ladoFuroMm: 8, espacoFurosMm: 2.5, margemVerticalMm: 20, margemFuroMm: 3, comprimentoWireoMm: 190, sobraDobraMm: null }
  const dados = { nome: `${PREFIXO}Caderno`, papelId: papel.id, medidas, precoBase: 49.9 }
  const modelo = (await api(page, 'POST', '/api/v1/modelos', dados)).corpo
  const parte = (codigo: string, nome: string, obrigatoria: boolean, opcoes: object[]) => ({ codigo, nome, permissao: 'lista', obrigatoria, opcoes })
  const partes = [
    parte('cor', 'Cor da capa', true, [op('Petróleo', '#1f5560', { padrao: true }), op('Mostarda', '#d79b2e', { acrescimo: 4 }), op('Retirada', '#ff0000', { ativo: false })]),
    parte('acabamento', 'Acabamento', true, [op('Brilhante', 'brilho', { padrao: true }), op('Fosco', 'fosco', { acrescimo: -2 })]),
    parte('elastico', 'Elástico', true, [op('Sem elástico', 'sem', { padrao: true }), op('Azul-escuro', '#1f2f57', { acrescimo: 6 })]),
    parte('tag', 'Tag', true, [op('Sem tag', 'sem', { padrao: true }), op('Espelhada', 'com', { acrescimo: 3 })]),
    parte('wireo', 'Wire-o', true, [op('1 1/8"', '28,6', { padrao: true }), op('5/8"', '15,9')]),
  ]
  const comPartes = await api(page, 'PUT', `/api/v1/modelos/${modelo.id}/partes`, { versao: modelo.versao, partes })
  expect(comPartes.status).toBe(200)
  const id = (parteCodigo: string, nome: string) => comPartes.corpo.partes.find((p: { codigo: string }) => p.codigo === parteCodigo).opcoes.find((o: { nome: string }) => o.nome === nome).id
  const combinacoes = await api(page, 'PUT', `/api/v1/modelos/${modelo.id}/incompatibilidades`, {
    versao: comPartes.corpo.versao,
    incompatibilidades: [{ opcaoAId: id('tag', 'Espelhada'), opcaoBId: id('acabamento', 'Fosco'), mensagem: 'A tag espelhada não vai com o fosco.' }],
    dependencias: [{ opcaoId: id('tag', 'Espelhada'), requerOpcaoId: id('elastico', 'Azul-escuro') }],
  })
  expect(combinacoes.status).toBe(200)
  expect((await api(page, 'PATCH', `/api/v1/modelos/${modelo.id}`, { ...dados, publicado: true, versao: combinacoes.corpo.versao })).status).toBe(200)
  const cliente = (await api(page, 'POST', '/api/v1/clientes', { nome: `${PREFIXO}Ana`, telefone: '11999990000' })).corpo
  return (await api(page, 'POST', '/api/v1/pedidos', { clienteId: cliente.id })).corpo.id as string
}

async function escolherModelo(page: Page) {
  const lista = page.getByLabel(/^Modelo/)
  await expect(lista.locator('option', { hasText: PREFIXO })).toBeAttached()
  await lista.selectOption({ index: await lista.locator('option').evaluateAll((o, p) => o.findIndex((x) => x.textContent!.startsWith(p)), PREFIXO) })
}

const cena = (page: Page) => page.locator('.cena3d')
const parte = (page: Page, nome: string) => page.getByRole('group', { name: nome, exact: true })
/** A foto do 3D depois que ele para de se mexer. */
async function foto(page: Page) {
  let anterior = ''
  await expect(async () => {
    const atual = (await cena(page).screenshot()).toString('base64')
    const parado = atual === anterior
    anterior = atual
    expect(parado).toBe(true)
  }).toPass()
  return anterior
}
const conferir = async (page: Page, nome: string) => {
  expect(await semRolagemLateral(page)).toBe(true)
  if (CAPTURAS) await page.screenshot({ path: `${CAPTURAS}/${nome}-${test.info().project.name}.png` })
}

test('forma curta de um valor antigo ainda é entendida', () => {
  expect(lerAparencia('cor', '#000000')).toEqual({ cor: '#000000' })
  expect(lerAparencia('wireo', '28,6')).toEqual({ diametroMm: 28.6 })
  expect(lerAparencia('acabamento', 'fosco')).toEqual({ acabamento: 'fosco' })
  expect(lerAparencia('cor', { cor: '#fff' })).toEqual({ cor: '#fff' })
})

// CA87, CA88, CA25, CA26, CA29, RN29, desconto, salvar e reabrir.
test('personaliza, respeita as combinações, salva no rascunho e reabre', async ({ page }) => {
  test.slow() // o 3D desenhado por software é lento
  const erros: string[] = []
  page.on('pageerror', (e) => erros.push(e.message))
  await entrar(page, 'papeleiro.dev')
  const id = await preparar(page)
  await page.goto(`/pedidos/${id}`)
  await page.getByRole('link', { name: 'Adicionar item' }).click()
  const inicio = Date.now()
  await escolherModelo(page)
  await expect(cena(page)).toHaveAttribute('data-pronto', 'true')
  test.info().annotations.push({ type: '3d-ms', description: String(Date.now() - inicio) })
  console.log(`[${test.info().project.name}] 3D em ${Date.now() - inicio} ms`)
  expect(await cena(page).locator('canvas').evaluate((c: HTMLCanvasElement) => !!c.getContext('webgl2'))).toBe(true)

  // CA87: só as ativas, e o preço soma os acréscimos.
  await expect(parte(page, 'Cor da capa').getByRole('radio')).toHaveCount(2)
  await expect(page.getByRole('radio', { name: /Retirada/ })).toHaveCount(0)
  const preco = page.getByRole('region', { name: 'Preço' })
  await expect(preco).toContainText('Preço unitário: R$ 49,90')
  await expect(page.getByText(/^Grossura: 13,4 mm/)).toBeVisible()
  await expect(cena(page)).toHaveAttribute('aria-label', /Cor da capa: Petróleo/)
  const petroleo = await foto(page)
  await page.getByRole('radio', { name: /Mostarda/ }).check()
  await expect(preco).toContainText('Preço unitário: R$ 53,90')
  await expect(cena(page)).toHaveAttribute('aria-label', /Cor da capa: Mostarda/)
  expect(await foto(page)).not.toBe(petroleo)

  // Alvo de toque: o rótulo inteiro marca a opção e tem ao menos 44 px.
  const alturas = await page.locator('label.opcao').evaluateAll((rotulos) => rotulos.map((r) => r.getBoundingClientRect().height))
  expect(alturas.length).toBeGreaterThan(5)
  expect(Math.min(...alturas)).toBeGreaterThanOrEqual(44)

  // CA25: a tag fica indisponível, com o motivo.
  const tag = page.getByRole('radio', { name: /Espelhada/ })
  await expect(tag).toHaveAttribute('aria-disabled', 'true')
  await expect(tag).toHaveAccessibleDescription('Indisponível: precisa de Elástico (Azul-escuro).')
  await tag.click({ force: true })
  await expect(tag).not.toBeChecked()

  // CA88: combinação incompatível bloqueada com a mensagem cadastrada.
  await page.getByRole('radio', { name: /Azul-escuro/ }).check()
  await tag.check()
  await expect(tag).toBeChecked()
  const fosco = page.getByRole('radio', { name: /Fosco/ })
  await expect(fosco).toHaveAccessibleDescription('Indisponível com Espelhada: A tag espelhada não vai com o fosco.')
  await fosco.click({ force: true })
  await expect(fosco).not.toBeChecked()
  await expect(page.getByRole('status').filter({ hasText: 'A tag espelhada não vai com o fosco.' })).toBeVisible()

  // RN29 / CA26: tirar o elástico tira a tag, com aviso.
  await page.getByRole('radio', { name: 'Sem elástico' }).check()
  await expect(tag).not.toBeChecked()
  await expect(page.getByRole('radio', { name: 'Sem elástico' })).toBeFocused()
  await expect(page.getByRole('status').filter({ hasText: 'Saiu Tag (Espelhada), porque depende do que você mudou.' })).toBeVisible()

  // Desconto.
  await fosco.check()
  await expect(preco).toContainText('Desconto (Acabamento: Fosco): -R$ 2,00')
  await expect(preco).toContainText('Preço unitário: R$ 51,90')

  // CA29: o arame menor aparece no 3D.
  await page.getByRole('button', { name: 'Wire-o' }).click()
  const grosso = await foto(page)
  await page.getByRole('radio', { name: '5/8"' }).check()
  expect(await foto(page)).not.toBe(grosso)

  // Gira pelo mouse ou pelo toque, e abre.
  await page.getByRole('button', { name: 'Aberto' }).click()
  const antes = await foto(page)
  const area = (await cena(page).boundingBox())!
  await page.mouse.move(area.x + area.width * 0.3, area.y + area.height / 2)
  await page.mouse.down()
  await page.mouse.move(area.x + area.width * 0.7, area.y + area.height / 2, { steps: 8 })
  await page.mouse.up()
  expect(await foto(page)).not.toBe(antes)
  await page.getByRole('button', { name: 'Frente' }).click()

  await page.getByLabel(/^Quantidade/).fill('2')
  await conferir(page, 'personalizador')
  await page.getByRole('button', { name: 'Adicionar item' }).click()

  const itens = page.getByRole('list', { name: 'Itens do pedido' }).getByRole('listitem')
  await expect(page.getByRole('status').filter({ hasText: 'Item adicionado.' })).toBeVisible()
  await expect(itens.first()).toBeFocused()
  await expect(itens.first()).toContainText('2 x R$ 51,90 = R$ 103,80')

  // Reabre com o que foi salvo.
  await page.reload()
  await page.getByRole('link', { name: 'Personalizar item 1' }).click()
  await expect(page.getByRole('radio', { name: /Mostarda/ })).toBeChecked()
  await expect(fosco).toBeChecked()
  await expect(page.getByRole('radio', { name: '5/8"' })).toBeChecked()
  await expect(page.getByLabel(/^Quantidade/)).toHaveValue('2')

  // CA14: o que ainda não foi salvo volta depois de recarregar.
  await page.getByRole('radio', { name: /Petróleo/ }).check()
  await page.reload()
  await expect(page.getByRole('radio', { name: /Petróleo/ })).toBeChecked()
  await expect(page.getByText('Recuperamos o que você tinha montado.')).toBeVisible()
  await page.getByRole('button', { name: 'Salvar opções' }).click()
  await expect(itens.first()).toContainText('2 x R$ 47,90 = R$ 95,80')

  // Sair da tela solta o 3D.
  await expect(page.locator('canvas')).toHaveCount(0)
  expect(erros).toEqual([])
})

// CA13: sem WebGL, a capa plana aparece e o item é salvo.
test('sem 3D, mostra a capa plana e salva o item', async ({ page }) => {
  await page.addInitScript(() => {
    const original = HTMLCanvasElement.prototype.getContext
    HTMLCanvasElement.prototype.getContext = function (this: HTMLCanvasElement, tipo: string, ...resto: unknown[]) {
      return tipo.startsWith('webgl') ? null : (original as (...a: unknown[]) => unknown).call(this, tipo, ...resto)
    } as typeof original
  })
  await entrar(page, 'papeleiro.dev')
  const id = await preparar(page)
  await page.goto(`/pedidos/${id}/itens/novo`)
  await escolherModelo(page)
  await expect(page.getByRole('status').filter({ hasText: 'O 3D não abriu neste aparelho.' })).toBeVisible()
  await expect(page.getByRole('img', { name: /Prévia de/ })).toBeVisible()
  await conferir(page, 'sem3d')
  await page.getByRole('button', { name: 'Adicionar item' }).click()
  await expect(page.getByRole('list', { name: 'Itens do pedido' }).getByRole('listitem')).toHaveCount(1)
})

// CA227: a CSP só vem no `vite preview` (o CI roda assim); no `npm run dev` o teste é pulado.
test('csp_sem_violacao', async ({ page }) => {
  test.slow()
  const violacoes: string[] = []
  page.on('console', (m) => /Content Security Policy|CSP-VIOLACAO/.test(m.text()) && page.url().startsWith('http://localhost:5173') && violacoes.push(m.text()))
  await page.addInitScript(() => {
    if (location.port === '5173') document.addEventListener('securitypolicyviolation', (e) => console.error(`CSP-VIOLACAO ${e.violatedDirective} ${e.blockedURI}`))
  })
  const csp = (await page.request.get('/')).headers()['content-security-policy']
  test.skip(!csp && !process.env.CI, 'rode o site com o vite preview')
  expect(csp).toContain("script-src 'self';")
  expect(csp).not.toContain('unsafe-eval')

  await entrar(page, 'papeleiro.dev')
  const id = await preparar(page)
  await page.goto('/clientes')
  await expect(page.getByText(`${PREFIXO}Ana`)).toBeVisible()
  if (test.info().project.name === 'computador') await expect(page.locator('.ag-root-wrapper')).toBeVisible()
  await page.goto(`/pedidos/${id}/itens/novo`)
  await escolherModelo(page)
  await expect(cena(page)).toHaveAttribute('data-pronto', 'true')
  expect(violacoes).toEqual([])
})
