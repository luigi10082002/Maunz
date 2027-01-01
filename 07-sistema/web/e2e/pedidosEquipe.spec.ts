import { execFileSync } from 'node:child_process'
import { readFileSync } from 'node:fs'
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
    DELETE FROM item_consumo WHERE item_id IN (SELECT i.id FROM item_versao i JOIN pedido_versao v ON v.id = i.versao_id WHERE v.pedido_id IN (SELECT * FROM apagar));
    DELETE FROM solicitacao_arquivo WHERE solicitacao_id IN (SELECT id FROM solicitacao WHERE pedido_id IN (SELECT * FROM apagar));
    DELETE FROM solicitacao WHERE pedido_id IN (SELECT * FROM apagar);
    DELETE FROM compra_item_pedido WHERE pedido_id IN (SELECT * FROM apagar);
    DELETE FROM compra_item WHERE compra_id IN (SELECT id FROM compra WHERE fornecedor_id IN (SELECT id FROM fornecedor WHERE nome LIKE '${PREFIXO}%'));
    DELETE FROM compra WHERE fornecedor_id IN (SELECT id FROM fornecedor WHERE nome LIKE '${PREFIXO}%');
    DELETE FROM fornecedor WHERE nome LIKE '${PREFIXO}%';
    DELETE FROM insumo WHERE nome LIKE '${PREFIXO}%';
    DELETE FROM recebimento WHERE conta_id IN (SELECT id FROM conta_receber WHERE pedido_id IN (SELECT * FROM apagar));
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

const hojeNaPapelaria = () => new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Sao_Paulo' }).format(new Date())

async function comSinalPago(page: Page, novo?: Awaited<ReturnType<typeof rascunho>>) {
  const pedido = await enviar(page, novo ?? (await rascunho(page)))
  expect((await api(page, 'POST', `/api/v1/pedidos/${pedido.id}/aceite`, { prazoProducaoDias: 10, versao: pedido.versao })).status).toBe(200)
  const [sinal] = (await api(page, 'GET', `/api/v1/pedidos/${pedido.id}/cobrancas`)).corpo.cobrancas.filter((c: { tipo: string }) => c.tipo === 'sinal')
  const termos = (await api(page, 'GET', `/api/v1/pedidos/${pedido.id}/termos`)).corpo
  expect((await api(page, 'POST', `/api/v1/pedidos/${pedido.id}/termos/aceite`, { versao: termos.versao })).status).toBe(200)
  const pago = await api(page, 'POST', `/api/v1/cobrancas/${sinal.id}/recebimentos`, { valor: sinal.valor, forma: 'pix', recebidoEm: hojeNaPapelaria() }, { 'Idempotency-Key': crypto.randomUUID() })
  expect(pago.status, JSON.stringify(pago.corpo)).toBe(201)
  return pedido
}

/** Pedido com o sinal pago e uma compra enviada para ele. */
async function comCompra(page: Page) {
  const pedido = await comSinalPago(page)
  const fornecedor = (await api(page, 'POST', '/api/v1/fornecedores', { nome: `${PREFIXO}Loja` })).corpo
  const insumo = (await api(page, 'POST', '/api/v1/insumos', { nome: `${PREFIXO}Fita`, unidade: 'un', custoUnitario: 1, estoqueMinimo: 0 })).corpo
  const itens = [{ insumoId: insumo.id, embalagens: 2, precoTotal: 5, pedidos: [{ pedidoId: pedido.id, quantidade: 2 }] }]
  const compra = await api(page, 'POST', '/api/v1/compras', { fornecedorId: fornecedor.id, itens })
  expect(compra.status, JSON.stringify(compra.corpo)).toBe(201)
  expect((await api(page, 'POST', `/api/v1/compras/${compra.corpo.id}/envio`, { versao: compra.corpo.versao })).status).toBe(200)
  return (await api(page, 'GET', `/api/v1/pedidos/${pedido.id}`)).corpo
}

// CA241.
test('alerta_compra_antes_da_resposta e propor_preco_e_prazo', async ({ page }) => {
  test.slow() // o 3D desenhado por software é lento
  const erros: string[] = []
  page.on('pageerror', (e) => erros.push(e.message))
  await entrar(page, 'papeleiro.dev')
  const pedido = await comCompra(page)
  const [item] = pedido.itens
  const pedida = { id: item.id, modeloId: item.modeloId, quantidade: 3, opcoes: [item.opcoes[0].opcaoId], personalizacao: item.personalizacao }
  const aberta = await api(page, 'POST', `/api/v1/pedidos/${pedido.id}/solicitacoes`, { descricao: '<b>Mais um</b>', versao: pedido.versao, itens: [pedida] })
  expect(aberta.status, JSON.stringify(aberta.corpo)).toBe(201)

  await page.goto(`/pedidos/${pedido.id}`)
  const secao = page.getByRole('region', { name: 'O cliente pediu uma alteração' })
  await expect(secao.getByText('<b>Mais um</b>')).toBeVisible()
  const alerta = secao.getByRole('alert').filter({ hasText: 'Já houve compra' })
  await expect(alerta).toBeVisible()
  const enviarProposta = secao.getByRole('button', { name: 'Enviar proposta ao cliente' })
  expect((await alerta.boundingBox())!.y).toBeLessThan((await enviarProposta.boundingBox())!.y)
  await expect(secao.getByRole('region', { name: 'Como fica' })).toContainText(`3 x ${PREFIXO}Caderno`)
  await expect(secao).toContainText('Diferença: + R$')

  // O personalizador abre com os itens pedidos.
  await secao.getByRole('button', { name: 'Propor outros itens' }).click()
  await expect(secao.getByLabel('Quantidade', { exact: true })).toHaveValue('3')
  await secao.getByLabel('Quantidade', { exact: true }).fill('4')
  await secao.getByRole('button', { name: 'Usar na proposta' }).click()
  await secao.getByLabel('Novo total (R$)').fill('180,00')
  await secao.getByLabel('Nova entrega').fill('2030-01-10')
  await conferir(page, 'solicitacao')
  await enviarProposta.click()
  await page.getByRole('dialog').getByRole('button', { name: 'Sim, enviar' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Proposta enviada ao cliente.' })).toBeVisible()
  await expect(secao).toContainText('Esperando o cliente')
  await expect(secao).toContainText('10/01/2030')
  await expect(secao.getByRole('region', { name: 'Como fica' })).toContainText(`4 x ${PREFIXO}Caderno`)
  await conferir(page, 'proposta')
  const [proposta] = (await api(page, 'GET', `/api/v1/pedidos/${pedido.id}/solicitacoes`)).corpo
  expect([proposta.situacao, proposta.novoTotal, proposta.novaEntrega]).toEqual(['aguardando_cliente', 180, '2030-01-10'])
  expect(erros).toEqual([])
})

// CA242.
test('fila_ordem_na_tela, ficha_baixa_pdf e iniciar_confirma_baixa', async ({ page }) => {
  const erros: string[] = []
  page.on('pageerror', (e) => erros.push(e.message))
  await entrar(page, 'papeleiro.dev')
  const base = await rascunho(page)
  const primeiro = await comSinalPago(page, base)
  // Mais um pedido do mesmo cliente e modelo: os nomes do preparo não se repetem.
  const { clienteId, itens } = (await api(page, 'GET', `/api/v1/pedidos/${base.id}`)).corpo
  const copia = await api(page, 'POST', '/api/v1/pedidos', { clienteId, canal: 'whatsapp', itens: [{ modeloId: itens[0].modeloId, quantidade: 1, opcoes: [itens[0].opcoes[0].opcaoId] }] })
  const segundo = await comSinalPago(page, copia.corpo)

  await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Produção' }).click()
  const fila = page.getByRole('list', { name: 'Fila de produção' })
  const cartao = (numero: number) => fila.getByRole('article', { name: `Pedido ${numero}`, exact: true })
  const posicoes = async () => {
    const nomes = await fila.getByRole('article').evaluateAll((c) => c.map((e) => e.getAttribute('aria-label')))
    return [primeiro, segundo].map((p) => nomes.indexOf(`Pedido ${p.numero}`))
  }
  await expect(cartao(segundo.numero)).toBeVisible()
  let [a, b] = await posicoes()
  expect(a).toBeLessThan(b)
  await cartao(segundo.numero).getByLabel(/Prioridade/).selectOption('5')
  await expect(page.getByRole('status').filter({ hasText: 'Prioridade' })).toBeVisible()
  await expect(cartao(segundo.numero)).toBeVisible()
  ;[a, b] = await posicoes()
  expect(b).toBeLessThan(a)
  await conferir(page, 'producao')

  const doPedido = cartao(segundo.numero)
  const [arquivo] = await Promise.all([page.waitForEvent('download'), doPedido.getByRole('button', { name: 'Baixar ficha' }).click()])
  expect(arquivo.suggestedFilename()).toBe(`ficha-pedido-${segundo.numero}.pdf`)
  expect(readFileSync(await arquivo.path()).subarray(0, 5).toString()).toBe('%PDF-')
  const [aba] = await Promise.all([page.waitForEvent('popup'), doPedido.getByRole('button', { name: 'Imprimir ficha' }).click()])
  await aba.close()

  await doPedido.getByRole('button', { name: 'Remarcar entrega' }).click()
  await page.getByLabel('Nova data de entrega').fill('2020-01-01')
  await page.getByRole('button', { name: 'Remarcar', exact: true }).click()
  await expect(page.getByRole('dialog').getByRole('alert')).toContainText('passado')
  await page.getByLabel('Nova data de entrega').fill('2030-01-10')
  await conferir(page, 'remarcar')
  await page.getByRole('button', { name: 'Remarcar', exact: true }).click()
  await expect(cartao(segundo.numero)).toContainText('10/01/2030')

  await cartao(segundo.numero).getByRole('button', { name: 'Iniciar produção' }).click()
  await expect(page.getByRole('dialog')).toContainText('estoque')
  expect((await api(page, 'GET', `/api/v1/pedidos/${segundo.id}`)).corpo.situacao).toBe('sinal_pago')
  await page.getByRole('dialog').getByRole('button', { name: 'Iniciar produção' }).click()
  await expect(page.getByRole('alert').filter({ hasText: 'não tem consumo' })).toBeVisible()
  await expect(cartao(segundo.numero)).toContainText('Em produção')

  await cartao(segundo.numero).getByRole('button', { name: 'Marcar como pronto' }).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Marcar como pronto' }).click()
  await cartao(segundo.numero).getByRole('button', { name: 'Registrar entrega' }).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Registrar entrega' }).click()
  await expect(cartao(segundo.numero).getByRole('alert')).toContainText('faltam R$')

  // No pedido, a mesma remarcação.
  await page.goto(`/pedidos/${primeiro.id}`)
  await page.getByRole('button', { name: 'Remarcar entrega' }).click()
  await page.getByLabel('Nova data de entrega').fill('2030-02-01')
  await page.getByRole('button', { name: 'Remarcar', exact: true }).click()
  await expect(page.getByRole('region', { name: 'Entrega e cobranças' })).toContainText('01/02/2030')
  await conferir(page, 'pedido-remarcado')
  expect(erros).toEqual([])
})

/** Pedido aceito, com os termos aceitos e nada pago. */
async function aceito(page: Page) {
  const pedido = await enviar(page, await rascunho(page))
  expect((await api(page, 'POST', `/api/v1/pedidos/${pedido.id}/aceite`, { prazoProducaoDias: 10, versao: pedido.versao })).status).toBe(200)
  const termos = (await api(page, 'GET', `/api/v1/pedidos/${pedido.id}/termos`)).corpo
  expect((await api(page, 'POST', `/api/v1/pedidos/${pedido.id}/termos/aceite`, { versao: termos.versao })).status).toBe(200)
  return pedido
}

const recebimentos = (pedido: { id: string }) =>
  sql(`SELECT count(*), count(*) FILTER (WHERE r.estornado_em IS NOT NULL) FROM recebimento r JOIN conta_receber c ON c.id = r.conta_id WHERE c.pedido_id = '${pedido.id}'`)

// CA243.
test('toque_duplo_um_recebimento', async ({ page }) => {
  await entrar(page, 'papeleiro.dev')
  const pedido = await aceito(page)
  await page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Cobranças' }).click()
  await page.getByRole('link', { name: `Sinal do pedido ${pedido.numero}` }).click()
  await page.getByRole('button', { name: 'Registrar recebimento do sinal' }).click()
  await page.getByLabel('Valor recebido (R$)').fill('10,00')
  await page.getByLabel('Forma de pagamento').selectOption('pix')
  await page.getByRole('button', { name: 'Registrar', exact: true }).dblclick()
  // Menos que o sinal: o servidor pede confirmação, e o toque duplo nela também grava uma vez só.
  await page.getByRole('dialog').getByRole('button', { name: 'Registrar assim' }).dblclick()
  await expect(page.getByText('registrado.')).toBeVisible()
  await expect(page.getByRole('list', { name: 'Recebimentos do sinal' }).getByRole('listitem')).toHaveCount(1)
  await expect(page.getByRole('region', { name: 'Saldo do pedido' })).toContainText('10,00')
  expect(recebimentos(pedido)).toBe('1|0')
  await conferir(page, 'cobrancas-pagamentos')
  await page.getByRole('link', { name: 'Voltar para as cobranças' }).click()
  await expect(page.getByRole('link', { name: `Sinal do pedido ${pedido.numero}` })).toBeVisible()
  await conferir(page, 'cobrancas-lista')
})

// CA243.
test('estorno_pede_motivo', async ({ page }) => {
  await entrar(page, 'papeleiro.dev')
  const pedido = await comSinalPago(page)
  await page.goto(`/cobrancas/${pedido.id}`)
  await page.getByRole('button', { name: /^Estornar/ }).click()
  const dialogo = page.getByRole('dialog')
  await dialogo.getByRole('button', { name: 'Estornar' }).click()
  await expect(dialogo.getByText('Informe o motivo do estorno.')).toBeVisible()
  expect(recebimentos(pedido)).toBe('1|0')
  await dialogo.getByLabel('Motivo do estorno').fill('Lançado no pedido errado')
  await dialogo.getByRole('button', { name: 'Estornar' }).click()
  await expect(page.getByText('Estornado: não conta.')).toBeVisible()
  await expect(page.getByText('Situação do pedido: Aguardando sinal')).toBeVisible()
  expect(recebimentos(pedido)).toBe('1|1')
})
