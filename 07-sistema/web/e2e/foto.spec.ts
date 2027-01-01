import { execFileSync } from 'node:child_process'
import { expect, test, type Browser, type Page } from '@playwright/test'
import { api, entrar, semRolagemLateral } from './apoio'

// CA234 e CA235: foto de fundo com recorte. Prefixo só destes testes: a limpeza apaga de verdade.
const PREFIXO = 'E2E Foto '

function sql(comando: string) {
  return execFileSync('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'maunz', '-d', 'maunz', '-v', 'ON_ERROR_STOP=1', '-At', '-c', comando], { cwd: '..' }).toString().trim()
}

function limpar() {
  const modelos = `SELECT id FROM modelo WHERE nome LIKE '${PREFIXO}%'`
  const partes = `SELECT id FROM parte WHERE modelo_id IN (${modelos})`
  sql(`BEGIN;
    DELETE FROM pedido WHERE id IN (SELECT v.pedido_id FROM pedido_versao v JOIN item_versao i ON i.versao_id = v.id WHERE i.modelo_id IN (${modelos}));
    DELETE FROM opcao WHERE parte_id IN (${partes});
    DELETE FROM area_personalizavel WHERE parte_id IN (${partes});
    DELETE FROM parte WHERE modelo_id IN (${modelos});
    DELETE FROM modelo WHERE nome LIKE '${PREFIXO}%';
    DELETE FROM papel WHERE nome LIKE '${PREFIXO}%';
    COMMIT;`)
}

test.beforeEach(() => limpar())
test.afterEach(() => limpar())

/** Modelo publicado com área de imagem na frente (145 x 215 mm). */
async function preparar(browser: Browser) {
  const contexto = await browser.newContext()
  const page = await contexto.newPage()
  await entrar(page, 'papeleiro.dev')
  sql(`INSERT INTO papel (id, nome, gramatura, espessura_folha_mm) VALUES (gen_random_uuid(), '${PREFIXO}Sulfite', 90, 0.11)`)
  const papel = (await api(page, 'GET', `/api/v1/papeis?q=${encodeURIComponent(PREFIXO)}`)).corpo.itens[0]
  const medidas = { larguraCapaMm: 145, alturaCapaMm: 215, larguraMioloMm: 140, alturaMioloMm: 210, folhas: 96, espessuraCapaMm: 1.9, maximoFuros: 16, ladoFuroMm: 8, espacoFurosMm: 2.5, margemVerticalMm: 20, margemFuroMm: 3, comprimentoWireoMm: 190, sobraDobraMm: null }
  const dados = { nome: `${PREFIXO}Caderno`, papelId: papel.id, medidas, precoBase: 49.9 }
  const modelo = (await api(page, 'POST', '/api/v1/modelos', dados)).corpo
  const foto = {
    codigo: 'foto_frente', nome: 'Foto (frente)', permissao: 'livre', obrigatoria: false, opcoes: [],
    area: { face: 'frente', tipo: 'imagem', xMm: 0, yMm: 0, larguraMm: 145, alturaMm: 215, posicaoLivre: true, corLivre: false, quantidadeMaxima: 1, limiteCaracteres: null, fontes: [] },
  }
  const comPartes = await api(page, 'PUT', `/api/v1/modelos/${modelo.id}/partes`, { versao: modelo.versao, partes: [foto] })
  expect(comPartes.status).toBe(200)
  expect((await api(page, 'PATCH', `/api/v1/modelos/${modelo.id}`, { ...dados, publicado: true, versao: comPartes.corpo.versao })).status).toBe(200)
  await contexto.close()
  return modelo.id as string
}

/** Um PNG liso feito na hora, no tamanho pedido. */
async function imagem(page: Page, largura: number, altura: number) {
  const url = await page.evaluate(
    ([w, h]) => {
      const c = document.createElement('canvas')
      ;[c.width, c.height] = [w, h]
      const g = c.getContext('2d')!
      g.fillStyle = '#2b4c7e'
      g.fillRect(0, 0, w, h)
      g.fillStyle = '#d79b2e'
      g.fillRect(0, 0, w / 2, h / 2)
      return c.toDataURL('image/png')
    },
    [largura, altura],
  )
  return { name: 'teste.png', mimeType: 'image/png', buffer: Buffer.from(url.split(',')[1], 'base64') }
}

test('foto_enviada_recortada_e_reaberta', async ({ page, browser }) => {
  test.slow() // o 3D desenhado por software é lento
  const erros: string[] = []
  page.on('pageerror', (e) => erros.push(e.message))
  page.on('console', (m) => m.type() === 'error' && /Content Security Policy|CORS/.test(m.text()) && erros.push(m.text()))
  const id = await preparar(browser)

  await entrar(page, 'cliente.dev', `/catalogo/${id}`)
  await page.goto(`/catalogo/${id}`)
  // 1300 x 1900 px numa área de 145 x 215 mm: 224 dpi sem ampliar.
  await page.getByLabel(/^Escolher foto/).setInputFiles(await imagem(page, 1300, 1900))
  await expect(page.locator('.confirmar-foto .prazo-fotos')).toBeVisible()
  await page.getByRole('button', { name: 'Enviar foto' }).click()
  const aviso = page.locator('.qualidade')
  await expect(aviso).toHaveAttribute('data-nivel', 'atencao')
  await page.getByLabel('Zoom').fill('1.5')
  await expect(aviso).toHaveAttribute('data-nivel', 'borrada')
  await expect(aviso).toContainText('149,6 dpi')
  await page.getByLabel('Zoom').fill('1.1')
  await expect(aviso).toHaveAttribute('data-nivel', 'atencao')

  // Alvos de toque de 44 px: o rótulo e o controle.
  for (const rotulo of ['Trocar a foto', 'Zoom', 'Para os lados', 'Para cima e para baixo']) {
    for (const alvo of [page.locator('.foto-fundo label', { hasText: rotulo }), page.getByLabel(rotulo, { exact: true })]) {
      expect((await alvo.boundingBox())!.height, rotulo).toBeGreaterThanOrEqual(44)
    }
  }

  // Recorte pelo arrasto e pelo teclado.
  const recorte = page.locator('canvas.recorte')
  await recorte.evaluate((el) => window.scrollBy(0, el.getBoundingClientRect().top - window.innerHeight * 0.5))
  const caixa = (await recorte.boundingBox())!
  await page.mouse.move(caixa.x + caixa.width / 2, caixa.y + 40)
  await page.mouse.down()
  await page.mouse.move(caixa.x + caixa.width / 2 + 30, caixa.y + 40, { steps: 5 })
  await page.mouse.up()
  expect(Number(await page.getByLabel('Para os lados').inputValue())).toBeLessThan(0)
  await recorte.press('ArrowUp')
  expect(Number(await page.getByLabel('Para cima e para baixo').inputValue())).toBeGreaterThan(0)
  expect(await semRolagemLateral(page)).toBe(true)
  if (process.env.CAPTURAS) await page.screenshot({ path: `${process.env.CAPTURAS}/foto-${test.info().project.name}.png`, fullPage: true })

  await page.getByRole('tab', { name: 'Resumo' }).click()
  await page.getByRole('button', { name: 'Salvar rascunho' }).click()
  await expect(page.getByText(/Rascunho salvo/)).toBeVisible()
  const guardada = await page.evaluate(() => JSON.parse(localStorage.getItem(Object.keys(localStorage).find((k) => k.startsWith('maunz:catalogo:'))!)!))
  const pedido = (await api(page, 'GET', `/api/v1/pedidos/${guardada.pedidoId}`)).corpo
  const fundo = pedido.itens[0].personalizacao.fundos.frente
  expect(Number(fundo.zoom)).toBe(1.1)
  expect(Number(fundo.x)).toBeLessThan(0)

  // Reaberta, a foto vem do armazenamento pelo link temporário (CSP e CORS).
  await page.reload()
  await page.getByRole('tab', { name: 'Capa' }).click()
  await expect(page.locator('canvas.recorte')).toBeVisible()
  await expect(page.locator('.qualidade')).toHaveAttribute('data-nivel', 'atencao')
  expect(erros).toEqual([])
})
