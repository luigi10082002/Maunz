import { execFileSync } from 'node:child_process'
import { expect, test, type Page } from '@playwright/test'
import { api, entrar, semRolagemLateral } from './apoio'

// Prefixo só destes testes: a limpeza apaga de verdade.
const PREFIXO = 'E2E Aval '
const CAPTURAS = process.env.CAPTURAS

function sql(comando: string) {
  return execFileSync('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'maunz', '-d', 'maunz', '-v', 'ON_ERROR_STOP=1', '-At', '-c', comando], { cwd: '..' }).toString().trim()
}

function limpar() {
  const modelos = `SELECT id FROM modelo WHERE nome LIKE '${PREFIXO}%'`
  const pedidos = `SELECT id FROM pedido WHERE cliente_id IN (SELECT id FROM cliente WHERE nome LIKE '${PREFIXO}%')`
  // Pedido enviado fica com histórico e aceite: só sai com os gatilhos desligados nesta transação.
  sql(`BEGIN;
    SET LOCAL session_replication_role = replica;
    CREATE TEMP TABLE apagar ON COMMIT DROP AS ${pedidos};
    DELETE FROM item_arquivo WHERE item_id IN (SELECT i.id FROM item_versao i JOIN pedido_versao v ON v.id = i.versao_id WHERE v.pedido_id IN (SELECT * FROM apagar));
    DELETE FROM item_opcao WHERE item_id IN (SELECT i.id FROM item_versao i JOIN pedido_versao v ON v.id = i.versao_id WHERE v.pedido_id IN (SELECT * FROM apagar));
    DELETE FROM item_versao WHERE versao_id IN (SELECT id FROM pedido_versao WHERE pedido_id IN (SELECT * FROM apagar));
    DELETE FROM historico_status WHERE pedido_id IN (SELECT * FROM apagar);
    DELETE FROM notificacao WHERE pedido_id IN (SELECT * FROM apagar);
    DELETE FROM comentario WHERE pedido_id IN (SELECT * FROM apagar);
    DELETE FROM conta_receber WHERE pedido_id IN (SELECT * FROM apagar);
    DELETE FROM pedido_versao WHERE pedido_id IN (SELECT * FROM apagar);
    DELETE FROM pedido WHERE id IN (SELECT * FROM apagar);
    DELETE FROM area_personalizavel WHERE parte_id IN (SELECT id FROM parte WHERE modelo_id IN (${modelos}));
    DELETE FROM opcao WHERE parte_id IN (SELECT id FROM parte WHERE modelo_id IN (${modelos}));
    DELETE FROM parte WHERE modelo_id IN (${modelos});
    DELETE FROM modelo WHERE nome LIKE '${PREFIXO}%';
    DELETE FROM papel WHERE nome LIKE '${PREFIXO}%';
    DELETE FROM cliente WHERE nome LIKE '${PREFIXO}%';
    COMMIT;`)
}

test.beforeEach(() => limpar())
test.afterEach(() => limpar())

/** Rascunho de balcão, pela API; com foto, o modelo ganha uma área de imagem na frente. */
async function rascunho(page: Page, comFoto = false) {
  sql(`INSERT INTO papel (id, nome, gramatura, espessura_folha_mm) VALUES (gen_random_uuid(), '${PREFIXO}Sulfite', 90, 0.11)`)
  const cliente = (await api(page, 'POST', '/api/v1/clientes', { nome: `${PREFIXO}Ana`, telefone: '11999990000' })).corpo
  const papel = (await api(page, 'GET', `/api/v1/papeis?q=${encodeURIComponent(PREFIXO)}`)).corpo.itens[0]
  const medidas = { larguraCapaMm: 150, alturaCapaMm: 215, larguraMioloMm: 145, alturaMioloMm: 210, folhas: 96, espessuraCapaMm: 1.9, maximoFuros: 16, ladoFuroMm: 4, espacoFurosMm: 4, margemVerticalMm: 10, margemFuroMm: 3, comprimentoWireoMm: 210, sobraDobraMm: null }
  const dados = { nome: `${PREFIXO}Caderno`, papelId: papel.id, medidas, precoBase: 49.9 }
  const modelo = (await api(page, 'POST', '/api/v1/modelos', dados)).corpo
  const opcoes = [{ nome: 'Preto', valor: '#000000', padrao: true }]
  const comPartes = (await api(page, 'PUT', `/api/v1/modelos/${modelo.id}/partes`, { versao: modelo.versao, partes: [{ codigo: 'elastico', nome: 'Elástico', permissao: 'lista', obrigatoria: true, opcoes }, ...(comFoto ? [FOTO] : [])] })).corpo
  expect((await api(page, 'PATCH', `/api/v1/modelos/${modelo.id}`, { ...dados, publicado: true, versao: comPartes.versao })).status).toBe(200)
  const novo = (await api(page, 'POST', '/api/v1/pedidos', { clienteId: cliente.id, canal: 'whatsapp', itens: [{ modeloId: modelo.id, quantidade: 2, opcoes: [comPartes.partes[0].opcoes[0].id] }] })).corpo
  return novo as { id: string; versao: number; total: number; itens: { id: string }[] }
}

async function enviar(page: Page, novo: { id: string; versao: number; total: number }) {
  const enviado = await api(page, 'POST', `/api/v1/pedidos/${novo.id}/envio`, { conferencia: true, total: novo.total, versao: novo.versao })
  expect(enviado.status).toBe(200)
  return enviado.corpo as { id: string; numero: number; versao: number; total: number }
}

const FOTO = {
  codigo: 'foto_frente', nome: 'Foto (frente)', permissao: 'livre', obrigatoria: false, opcoes: [],
  area: { face: 'frente', tipo: 'imagem', xMm: 0, yMm: 0, larguraMm: 145, alturaMm: 215, posicaoLivre: true, corLivre: false, quantidadeMaxima: 1, limiteCaracteres: null, fontes: [] },
}

/** Um PNG liso de 1300 x 1900 px: 224 dpi em 145 x 215 mm, o bastante para enviar, mas com aviso. */
async function imagemPequena(page: Page) {
  const url = await page.evaluate(() => {
    const c = document.createElement('canvas')
    ;[c.width, c.height] = [1300, 1900]
    const g = c.getContext('2d')!
    g.fillStyle = '#2b4c7e'
    g.fillRect(0, 0, c.width, c.height)
    return c.toDataURL('image/png')
  })
  return { name: 'teste.png', mimeType: 'image/png', buffer: Buffer.from(url.split(',')[1], 'base64') }
}

const conferir = async (page: Page, nome: string) => {
  expect(await semRolagemLateral(page)).toBe(true)
  if (CAPTURAS) await page.screenshot({ path: `${CAPTURAS}/${nome}-${test.info().project.name}.png`, fullPage: true })
}

// CA240.
test('fila_por_situacao e aceite_409_recarrega', async ({ page }) => {
  await entrar(page, 'papeleiro.dev')
  const pedido = await enviar(page, await rascunho(page))
  await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Pedidos' }).click()
  await page.getByLabel('Buscar por número ou cliente').fill(PREFIXO)
  const linha = page.getByRole('link', { name: new RegExp(`Pedido ${pedido.numero}\\b`) })
  await page.getByLabel('Situação').selectOption('cancelado')
  await expect(page.getByText('Nada encontrado com esses filtros.')).toBeVisible()
  await page.getByLabel('Situação').selectOption('enviado')
  await expect(linha).toBeVisible()
  await conferir(page, 'fila')
  await linha.click()

  await page.getByLabel(/Prazo de produção/).fill('10')
  // Outra pessoa devolve e reenvia enquanto a tela está aberta.
  const devolvido = (await api(page, 'POST', `/api/v1/pedidos/${pedido.id}/devolucao`, { comentario: 'Rever', versao: pedido.versao })).corpo
  expect((await api(page, 'POST', `/api/v1/pedidos/${pedido.id}/envio`, { conferencia: true, total: devolvido.total, versao: devolvido.versao })).status).toBe(200)
  await page.getByRole('button', { name: 'Aceitar o pedido' }).click()
  await expect(page.getByRole('alert')).toContainText('Nada foi feito')
  expect((await api(page, 'GET', `/api/v1/pedidos/${pedido.id}`)).corpo.situacao).toBe('enviado')
  await expect(page.getByLabel(/Prazo de produção/)).toHaveValue('10')
  await conferir(page, 'avaliar')

  await page.getByRole('button', { name: 'Aceitar o pedido' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'aceito' })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Entrega e cobranças' })).toBeVisible()

  await page.getByRole('button', { name: 'Cancelar o pedido' }).click()
  await page.getByRole('button', { name: 'Confirmar cancelamento' }).click()
  await expect(page.getByText('Informe o motivo.')).toBeVisible()
  await page.getByLabel('Motivo do cancelamento').fill('Desistiu')
  await page.getByRole('button', { name: 'Confirmar cancelamento' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'cancelado' })).toBeVisible()
  await conferir(page, 'cancelado')
})

test('avisa a foto de baixa qualidade na visão da equipe', async ({ page }) => {
  test.slow() // o 3D desenhado por software é lento
  await entrar(page, 'papeleiro.dev')
  const novo = await rascunho(page, true)
  await page.goto(`/pedidos/${novo.id}/itens/${novo.itens[0].id}`)
  await page.getByLabel(/^Escolher foto/).setInputFiles(await imagemPequena(page))
  await page.getByRole('button', { name: 'Enviar foto' }).click()
  await expect(page.locator('.qualidade')).toHaveAttribute('data-nivel', 'atencao')
  await page.getByRole('button', { name: 'Salvar opções' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Item salvo.' })).toBeVisible()
  const salvo = (await api(page, 'GET', `/api/v1/pedidos/${novo.id}`)).corpo
  await enviar(page, salvo)
  await page.reload()
  await expect(page.getByText(/Foto da frente: pode perder nitidez/)).toBeVisible()
  await conferir(page, 'foto-equipe')
})
