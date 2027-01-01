import { execFileSync } from 'node:child_process'
import { expect, test, type Browser } from '@playwright/test'
import { api, entrar, semRolagemLateral } from './apoio'

// CA236. Prefixo só destes testes: a limpeza apaga de verdade.
const PREFIXO = 'E2E Env '

function sql(comando: string) {
  return execFileSync('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', 'maunz', '-d', 'maunz', '-v', 'ON_ERROR_STOP=1', '-At', '-c', comando], { cwd: '..' }).toString().trim()
}

function limpar() {
  const modelos = `SELECT id FROM modelo WHERE nome LIKE '${PREFIXO}%'`
  const pedidos = `SELECT v.pedido_id FROM pedido_versao v JOIN item_versao i ON i.versao_id = v.id WHERE i.modelo_id IN (${modelos})`
  // Pedido enviado fica com histórico e aceite: só sai com os gatilhos desligados nesta transação.
  sql(`BEGIN;
    SET LOCAL session_replication_role = replica;
    CREATE TEMP TABLE apagar ON COMMIT DROP AS ${pedidos};
    DELETE FROM item_opcao WHERE item_id IN (SELECT i.id FROM item_versao i JOIN pedido_versao v ON v.id = i.versao_id WHERE v.pedido_id IN (SELECT * FROM apagar));
    DELETE FROM item_versao WHERE versao_id IN (SELECT id FROM pedido_versao WHERE pedido_id IN (SELECT * FROM apagar));
    DELETE FROM historico_status WHERE pedido_id IN (SELECT * FROM apagar);
    DELETE FROM notificacao WHERE pedido_id IN (SELECT * FROM apagar);
    DELETE FROM pedido_versao WHERE pedido_id IN (SELECT * FROM apagar);
    DELETE FROM pedido WHERE id IN (SELECT * FROM apagar);
    DELETE FROM opcao WHERE parte_id IN (SELECT id FROM parte WHERE modelo_id IN (${modelos}));
    DELETE FROM parte WHERE modelo_id IN (${modelos});
    DELETE FROM modelo WHERE nome LIKE '${PREFIXO}%';
    DELETE FROM papel WHERE nome LIKE '${PREFIXO}%';
    COMMIT;`)
}

test.beforeEach(() => limpar())
test.afterEach(() => limpar())

const dadosDoModelo = (papelId: string, precoBase: number) => ({
  nome: `${PREFIXO}Caderno`,
  papelId,
  precoBase,
  medidas: { larguraCapaMm: 145, alturaCapaMm: 215, larguraMioloMm: 140, alturaMioloMm: 210, folhas: 96, espessuraCapaMm: 1.9, maximoFuros: 16, ladoFuroMm: 8, espacoFurosMm: 2.5, margemVerticalMm: 20, margemFuroMm: 3, comprimentoWireoMm: 190, sobraDobraMm: null },
})

/** Modelo publicado, criado pelo papeleiro numa janela à parte; devolve como mudar o preço depois. */
async function preparar(browser: Browser) {
  const contexto = await browser.newContext()
  const page = await contexto.newPage()
  await entrar(page, 'papeleiro.dev')
  sql(`INSERT INTO papel (id, nome, gramatura, espessura_folha_mm) VALUES (gen_random_uuid(), '${PREFIXO}Sulfite', 90, 0.11)`)
  const papel = (await api(page, 'GET', `/api/v1/papeis?q=${encodeURIComponent(PREFIXO)}`)).corpo.itens[0]
  const modelo = (await api(page, 'POST', '/api/v1/modelos', dadosDoModelo(papel.id, 50))).corpo
  const partes = [{ codigo: 'cor', nome: 'Cor da capa', permissao: 'lista', obrigatoria: true, opcoes: [{ nome: 'Petróleo', valor: '#1f5560', padrao: true }] }]
  expect((await api(page, 'PUT', `/api/v1/modelos/${modelo.id}/partes`, { versao: modelo.versao, partes })).status).toBe(200)
  const publicar = async (preco: number) => {
    const atual = (await api(page, 'GET', `/api/v1/modelos/${modelo.id}`)).corpo
    expect((await api(page, 'PATCH', `/api/v1/modelos/${modelo.id}`, { ...dadosDoModelo(papel.id, preco), publicado: true, versao: atual.versao })).status).toBe(200)
  }
  await publicar(50)
  return { id: modelo.id as string, publicar, fechar: () => contexto.close() }
}

test('envio_preco_mudou', async ({ page, browser }) => {
  test.slow() // o 3D desenhado por software é lento
  const erros: string[] = []
  page.on('pageerror', (e) => erros.push(e.message))
  const modelo = await preparar(browser)
  await entrar(page, 'cliente.dev', `/catalogo/${modelo.id}`)
  await page.goto(`/catalogo/${modelo.id}`)
  await page.getByRole('tab', { name: 'Resumo' }).click()
  await page.getByRole('button', { name: 'Salvar rascunho' }).click()
  const resumo = page.getByRole('region', { name: /Resumo do pedido \d+/ })
  await expect(resumo.locator('dd.total')).toContainText('50,00')

  await modelo.publicar(60)
  await resumo.getByRole('checkbox').check()
  await resumo.getByRole('button', { name: 'Enviar pedido' }).click()
  await expect(resumo.getByRole('alert')).toContainText(/O preço mudou de .*50,00 para .*60,00/)
  await expect(resumo.getByRole('checkbox')).not.toBeChecked()
  expect(await semRolagemLateral(page)).toBe(true)
  await resumo.getByRole('checkbox').check()
  await resumo.getByRole('button', { name: 'Enviar pedido' }).click()
  await expect(page.getByRole('status').filter({ hasText: /Pedido \d+ enviado/ })).toBeVisible()
  await modelo.fechar()
  expect(erros).toEqual([])
})

test('meus_pedidos_proximo_passo', async ({ page, browser }) => {
  const modelo = await preparar(browser)
  await entrar(page, 'cliente.dev')
  const cor = (await api(page, 'GET', `/api/v1/modelos/${modelo.id}`)).corpo.partes[0].opcoes[0].id
  const criado = await api(page, 'POST', '/api/v1/pedidos', { itens: [{ modeloId: modelo.id, quantidade: 1, opcoes: [cor] }] })
  expect(criado.status).toBe(201)
  const numero = criado.corpo.numero

  await page.getByRole('link', { name: 'Meus pedidos' }).click()
  await page.getByLabel('Situação').selectOption('rascunho')
  const cartao = page.getByRole('listitem').filter({ hasText: `Pedido ${numero}` })
  await expect(cartao).toContainText('Confira o resumo e envie à papelaria.')
  expect(await semRolagemLateral(page)).toBe(true)
  await cartao.getByRole('link', { name: `Conferir e enviar o pedido ${numero}` }).click()
  await expect(page.getByRole('region', { name: `Resumo do pedido ${numero}` })).toContainText('Sinal')
  await page.getByRole('link', { name: 'Voltar para meus pedidos' }).click()
  await cartao.getByRole('button', { name: `Apagar rascunho ${numero}` }).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Apagar', exact: true }).click()
  await expect(page.getByRole('status').filter({ hasText: `Pedido ${numero} apagado.` })).toBeVisible()
  await expect(cartao).toHaveCount(0)
  await modelo.fechar()
})
