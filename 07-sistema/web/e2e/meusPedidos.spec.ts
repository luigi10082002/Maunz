import { execFileSync } from 'node:child_process'
import { expect, test, type Browser, type Page } from '@playwright/test'
import { api, entrar, semRolagemLateral } from './apoio'

// CA236 a CA238. Prefixo só destes testes: a limpeza apaga de verdade.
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
    DELETE FROM solicitacao WHERE pedido_id IN (SELECT * FROM apagar);
    DELETE FROM comentario WHERE pedido_id IN (SELECT * FROM apagar);
    DELETE FROM recebimento WHERE conta_id IN (SELECT id FROM conta_receber WHERE pedido_id IN (SELECT * FROM apagar));
    DELETE FROM conta_receber WHERE pedido_id IN (SELECT * FROM apagar);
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
  return { id: modelo.id as string, publicar, papeleiro: page, fechar: () => contexto.close() }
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

/** O cliente cria o pedido pela API; devolve o corpo. */
async function criar(page: Page, modeloId: string) {
  const cor = (await api(page, 'GET', `/api/v1/modelos/${modeloId}`)).corpo.partes[0].opcoes[0].id
  const criado = await api(page, 'POST', '/api/v1/pedidos', { itens: [{ modeloId, quantidade: 1, opcoes: [cor] }] })
  expect(criado.status).toBe(201)
  return criado.corpo
}

test('cliente_aceita_termos', async ({ page, browser }) => {
  test.slow() // o 3D desenhado por software é lento
  const erros: string[] = []
  page.on('pageerror', (e) => erros.push(e.message))
  const modelo = await preparar(browser)
  await entrar(page, 'cliente.dev')
  const novo = await criar(page, modelo.id)
  const enviado = await api(page, 'POST', `/api/v1/pedidos/${novo.id}/envio`, { conferencia: true, total: novo.total, versao: novo.versao })
  expect(enviado.status).toBe(200)
  const aceito = await api(modelo.papeleiro, 'POST', `/api/v1/pedidos/${novo.id}/aceite`, { prazoProducaoDias: 10, versao: enviado.corpo.versao })
  expect(aceito.status).toBe(200)

  await page.getByRole('link', { name: 'Meus pedidos' }).click()
  await page.getByRole('link', { name: `Ver o pedido ${novo.numero}` }).click()
  await expect(page.getByRole('heading', { name: `Pedido ${novo.numero}`, level: 1 })).toBeVisible()
  const pagamento = page.getByRole('region', { name: 'Pagamento e entrega' })
  await expect(pagamento).toContainText('Sinal')
  await expect(pagamento).toContainText('antes da produção')
  await expect(pagamento).toContainText('Formas aceitas')
  await expect(page.locator('.cena3d[data-pronto]')).toBeVisible()

  const regras = page.getByRole('region', { name: 'Regras de cancelamento' })
  await regras.getByRole('button', { name: 'Aceitar as regras' }).click()
  await expect(regras).toContainText(/Você aceitou em \d{2}\/\d{2}\/\d{4}/)

  // O aceite sobe a versão do pedido: a tela segue pedindo mudança sem 409.
  await page.getByRole('button', { name: 'Pedir alteração' }).click()
  await page.getByLabel('Quero algo diferente').fill('Outra fita')
  await page.getByRole('button', { name: 'Enviar à papelaria' }).click()
  await expect(page.getByRole('heading', { name: 'Seu pedido de alteração está com a papelaria' })).toBeVisible()

  // CA44: o aceite dado na tela libera o sinal.
  const cobrancas = (await api(modelo.papeleiro, 'GET', `/api/v1/pedidos/${novo.id}/cobrancas`)).corpo.cobrancas
  const sinal = cobrancas.find((c: { tipo: string }) => c.tipo === 'sinal')
  const hoje = new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Sao_Paulo' }).format(new Date())
  const recebido = await api(modelo.papeleiro, 'POST', `/api/v1/cobrancas/${sinal.id}/recebimentos`, { valor: sinal.valor, forma: 'pix', recebidoEm: hoje }, { 'Idempotency-Key': crypto.randomUUID() })
  expect(recebido.status, JSON.stringify(recebido.corpo)).toBe(201)
  expect(recebido.corpo.pedido.situacao).toBe('sinal_pago')

  await page.getByLabel('Escrever para a papelaria').fill('<b>Oi</b>')
  await page.getByRole('button', { name: 'Enviar comentário' }).click()
  await expect(page.getByRole('list', { name: 'Comentários' })).toContainText('<b>Oi</b>')
  expect(await semRolagemLateral(page)).toBe(true)
  await modelo.fechar()
  expect(erros).toEqual([])
})

/** Pedido enviado e aceito: fechado, aguardando o sinal. */
async function fechar(page: Page, papeleiro: Page, modeloId: string) {
  const novo = await criar(page, modeloId)
  const enviado = await api(page, 'POST', `/api/v1/pedidos/${novo.id}/envio`, { conferencia: true, total: novo.total, versao: novo.versao })
  expect(enviado.status).toBe(200)
  const aceito = await api(papeleiro, 'POST', `/api/v1/pedidos/${novo.id}/aceite`, { prazoProducaoDias: 10, versao: enviado.corpo.versao })
  expect(aceito.status).toBe(200)
  return aceito.corpo
}

test('proposta_antes_e_depois', async ({ page, browser }) => {
  test.slow() // o 3D desenhado por software é lento
  const erros: string[] = []
  page.on('pageerror', (e) => erros.push(e.message))
  const modelo = await preparar(browser)
  await entrar(page, 'cliente.dev')
  const pedido = await fechar(page, modelo.papeleiro, modelo.id)

  // Pelo personalizador: o que mudou vai descrito para a papelaria.
  await page.goto(`/meus-pedidos/${pedido.id}`)
  await page.getByRole('button', { name: 'Pedir alteração' }).click()
  await page.getByRole('link', { name: 'Mudar no personalizador' }).click()
  await page.getByLabel('Quantidade').fill('2')
  expect(await semRolagemLateral(page)).toBe(true)
  await page.getByRole('button', { name: 'Enviar à papelaria' }).click()
  await expect(page.getByRole('heading', { name: 'Seu pedido de alteração está com a papelaria' })).toBeVisible()
  await expect(page.getByText('Quantidade: de 1 para 2')).toBeVisible()
  // O item montado vai junto: o antes e o depois aparecem já na espera.
  await expect(page.getByRole('group', { name: 'Como fica' })).toContainText(`2 x ${PREFIXO}Caderno`)

  const [aberta] = (await api(page, 'GET', `/api/v1/pedidos/${pedido.id}/solicitacoes`)).corpo
  const resposta = await api(modelo.papeleiro, 'POST', `/api/v1/solicitacoes/${aberta.id}/resposta`, { decisao: 'aceitar', resposta: 'Tem acréscimo.', novoTotal: 95, versao: aberta.versaoPedido })
  expect(resposta.status).toBe(200)

  await page.reload()
  const antes = page.getByRole('group', { name: 'Como está' })
  const depois = page.getByRole('group', { name: 'Como fica' })
  await expect(antes).toContainText('50,00')
  await expect(depois).toContainText('95,00')
  await expect(depois).toContainText(`2 x ${PREFIXO}Caderno`)
  await expect(depois).toContainText(`${PREFIXO}Caderno`)
  await expect(depois).toContainText('Entrega prevista')
  expect(await semRolagemLateral(page)).toBe(true)
  await page.getByRole('button', { name: 'Confirmar a proposta' }).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Sim, confirmar' }).click()
  await expect(page.getByText('Proposta confirmada. O pedido foi atualizado.')).toBeVisible()
  await expect(page.getByRole('region', { name: 'O que você pediu' })).toContainText('Total: R$\u00a095,00')
  await modelo.fechar()
  expect(erros).toEqual([])
})

test('retirar_sem_resposta', async ({ page, browser }) => {
  test.slow() // o 3D desenhado por software é lento
  const erros: string[] = []
  page.on('pageerror', (e) => erros.push(e.message))
  const modelo = await preparar(browser)
  await entrar(page, 'cliente.dev')
  const pedido = await fechar(page, modelo.papeleiro, modelo.id)

  await page.goto(`/meus-pedidos/${pedido.id}`)
  await page.getByRole('button', { name: 'Pedir alteração' }).click()
  await page.getByLabel('Quero algo diferente').fill('<b>Fita</b> no lugar do elástico')
  await page.getByRole('button', { name: 'Enviar à papelaria' }).click()
  await expect(page.getByText('Você escreveu: <b>Fita</b> no lugar do elástico')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Cancelar o pedido' })).toHaveCount(0)
  await page.getByRole('button', { name: 'Retirar a solicitação' }).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Retirar', exact: true }).click()
  await expect(page.getByText('Solicitação retirada.')).toBeVisible()

  // Pedido fechado: o cancelamento vira solicitação e também pode ser retirado.
  await page.getByLabel('Motivo do cancelamento').fill('Desisti')
  await page.getByRole('button', { name: 'Cancelar o pedido' }).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Sim, cancelar' }).click()
  await expect(page.getByRole('heading', { name: 'Seu pedido de cancelamento está com a papelaria' })).toBeVisible()
  expect(await semRolagemLateral(page)).toBe(true)
  await modelo.fechar()
  expect(erros).toEqual([])
})

test('pedido_de_outro_404', async ({ page, browser }) => {
  const modelo = await preparar(browser)
  const cadastro = await api(modelo.papeleiro, 'POST', '/api/v1/clientes', { nome: `${PREFIXO}Outra pessoa`, telefone: '11999990000' })
  expect(cadastro.status).toBe(201)
  const alheio = await api(modelo.papeleiro, 'POST', '/api/v1/pedidos', { clienteId: cadastro.corpo.id, canal: 'balcao' })
  expect(alheio.status).toBe(201)
  // Sem item do modelo de teste, a limpeza por modelo não alcança este pedido.
  try {
    await entrar(page, 'cliente.dev')
    for (const parte of ['', '/cobrancas', '/termos', '/comentarios']) expect((await api(page, 'GET', `/api/v1/pedidos/${alheio.corpo.id}${parte}`)).status).toBe(404)
    await page.goto(`/meus-pedidos/${alheio.corpo.id}`)
    await expect(page.getByText('Não encontramos este pedido.')).toBeVisible()
  } finally {
    await api(modelo.papeleiro, 'DELETE', `/api/v1/pedidos/${alheio.corpo.id}`)
    sql(`DELETE FROM cliente WHERE nome LIKE '${PREFIXO}%'`)
    await modelo.fechar()
  }
})
