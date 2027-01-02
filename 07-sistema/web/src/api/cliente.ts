import { config } from '../config'
import type { components } from './esquema'

export type Eu = components['schemas']['EuResposta']
export type Painel = components['schemas']['PainelResposta']
export type Vendas = components['schemas']['VendasResposta']
export type PedidosDoPeriodo = components['schemas']['PedidosDoPeriodoResposta']
export type Consumo = components['schemas']['ConsumoResposta']
export type Cliente = components['schemas']['ClienteResposta']
export type Fornecedor = components['schemas']['FornecedorResposta']
export type Insumo = components['schemas']['InsumoResposta']
export type ModeloResumo = components['schemas']['ModeloResumo']
export type Modelo = components['schemas']['ModeloResposta']
export type Ficha = components['schemas']['FichaResposta']
export type Papel = components['schemas']['PapelResposta']
export type Fonte = components['schemas']['FonteResposta']
export type Papelaria = components['schemas']['PapelariaResposta']
export type FormaPagamento = components['schemas']['FormaPagamentoResposta']
export type Pedido = components['schemas']['PedidoResposta']
export type PedidoResumo = components['schemas']['PedidoResumo']
export type PedidoNaFila = components['schemas']['PedidoNaFilaResposta']
export type ItemEntrada = components['schemas']['ItemEntrada']
export type Resumo = components['schemas']['ResumoResposta']
export type Cobrancas = components['schemas']['CobrancasDoPedidoResposta']
export type Termos = components['schemas']['TermosResposta']
export type Comentario = components['schemas']['ComentarioResposta']
export type Solicitacao = components['schemas']['SolicitacaoResposta']
export type Cancelamento = components['schemas']['CancelamentoResposta']
export type FormaAceita = components['schemas']['FormaAceitaResposta']
export type CobrancaNaLista = components['schemas']['CobrancaNaListaResposta']
export type Cobranca = components['schemas']['CobrancaResposta']
export type Recebimento = components['schemas']['RecebimentoResposta']
export type RecebimentoRegistrado = components['schemas']['RecebimentoRegistradoResposta']
export type DevolucaoRegistrada = components['schemas']['DevolucaoRegistradaResposta']
export type ContaPagar = components['schemas']['ContaPagarResposta']
export type Pagamento = components['schemas']['PagamentoResposta']
export type PagamentoRegistrado = components['schemas']['PagamentoRegistradoResposta']
export type CategoriaDespesa = components['schemas']['CategoriaDespesaResposta']
export type Caixa = components['schemas']['CaixaResposta']
export type MovimentoCaixa = components['schemas']['MovimentoCaixaResposta']
export type LancamentoCaixa = components['schemas']['LancamentoCaixaResposta']
export type FluxoDeCaixa = components['schemas']['FluxoDeCaixaResposta']
export type Compra = components['schemas']['CompraResposta']
export type CompraResumo = components['schemas']['CompraResumoResposta']
export type CompraEntrada = components['schemas']['CompraEntrada']
export type Necessidades = components['schemas']['NecessidadesResposta']
export type Necessidade = components['schemas']['NecessidadeResposta']
export type Saldo = components['schemas']['SaldoResposta']
export type Movimento = components['schemas']['MovimentoResposta']
export type Inventario = components['schemas']['InventarioResposta']
/** Item do 409 do inventário: vem no Problem Details, fora do OpenAPI. */
export type SaldoMudado = { insumoId: string; nome: string; saldoVisto: number; saldoAtual: number }
export type PedidoDeDados = components['schemas']['PedidoDeDadosResposta']
export type PedidoNaFilaDeDados = components['schemas']['PedidoDeDadosNaFilaResposta']
export type Anonimizado = components['schemas']['AnonimizacaoResposta']
export type UsuarioNaLista = components['schemas']['UsuarioNaListaResposta']
export type RegistroDeAuditoria = components['schemas']['AuditoriaResposta']
export type Privacidade = components['schemas']['PrivacidadeResposta']

/** Falha da API em Problem Details; `erros` traz as mensagens por campo (422 e 409 de repetido). */
export class ErroDaApi extends Error {
  status: number
  erros: Record<string, string[]>
  /** O Problem Details inteiro, para o que vem além dos campos (os itens do 409 do inventário). */
  dados?: Record<string, unknown>
  constructor(status: number, mensagem: string, erros: Record<string, string[]> = {}, dados?: Record<string, unknown>) {
    super(mensagem)
    this.status = status
    this.erros = erros
    this.dados = dados
  }
}

export type Pagina<T> = { itens: T[]; total: number; pagina: number; tamanho: number }

function mensagemPadrao(status: number): string {
  if (status === 401) return 'Sua sessão acabou. Entre de novo.'
  if (status === 403) return 'Você não tem acesso a isso.'
  if (status === 404) return 'Não encontramos este cadastro.'
  return 'Algo deu errado. Tente de novo.'
}

/** 429 e 503: quanto esperar, pelo Retry-After (segundos). Nada é repetido sozinho: quem decide é a pessoa. */
function mensagemDeEspera(status: number, retryAfter: string | null): string {
  const motivo = status === 429 ? 'Muitas tentativas seguidas.' : 'O sistema está ocupado.'
  const segundos = Number(retryAfter)
  if (!(segundos > 0)) return `${motivo} Espere um pouco e tente de novo.`
  const [quanto, unidade] = segundos > 90 ? [Math.ceil(segundos / 60), 'minuto'] : [Math.ceil(segundos), 'segundo']
  return `${motivo} Espere ${quanto} ${unidade}${quanto === 1 ? '' : 's'} e tente de novo.`
}

/** Aviso para a tela: o login não vale mais e é preciso entrar de novo. */
export const SESSAO_ACABOU = 'maunz:sessao-acabou'
export const avisarSessaoAcabou = () => window.dispatchEvent(new Event(SESSAO_ACABOU))

/**
 * Chama a API com o token (vazio nas rotas públicas); devolve o JSON (ou nada, no 204) e lança ErroDaApi nas falhas.
 * `chave` vai no Idempotency-Key, para o que não pode ser gravado duas vezes.
 */
export async function chamar<T>(token: string, metodo: string, caminho: string, corpo?: unknown, sinal?: AbortSignal, chave?: string): Promise<T> {
  const resposta = await pedir(token, metodo, caminho, corpo, sinal, chave)
  return resposta.status === 204 ? (undefined as T) : resposta.json()
}

/** Um arquivo protegido pelo token, que um link comum não abriria. */
export const baixar = async (token: string, caminho: string, metodo = 'GET') => (await pedir(token, metodo, caminho)).blob()

async function pedir(token: string, metodo: string, caminho: string, corpo?: unknown, sinal?: AbortSignal, chave?: string): Promise<Response> {
  let resposta: Response
  const formulario = corpo instanceof FormData // o navegador põe o Content-Type com o separador
  try {
    resposta = await fetch(`${config.apiUrl}${caminho}`, {
      method: metodo,
      signal: sinal,
      headers: { ...(token ? { Authorization: `Bearer ${token}` } : {}), ...(corpo === undefined || formulario ? {} : { 'Content-Type': 'application/json' }), ...(chave ? { 'Idempotency-Key': chave } : {}) },
      body: corpo === undefined ? undefined : formulario ? corpo : JSON.stringify(corpo),
    })
  } catch (erro) {
    if (erro instanceof DOMException && erro.name === 'AbortError') throw erro
    throw new ErroDaApi(0, 'Não conseguimos falar com o servidor. Confira a internet e tente de novo.')
  }
  if (!resposta.ok) {
    if (resposta.status === 401) avisarSessaoAcabou()
    const problema = await resposta.json().catch(() => null)
    const erros = problema?.errors as Record<string, string[]> | undefined
    const util = resposta.status === 409 || resposta.status === 422
    const espera = resposta.status === 429 || resposta.status === 503
    const mensagem = espera ? mensagemDeEspera(resposta.status, resposta.headers.get('Retry-After')) : util && problema?.title ? problema.title : mensagemPadrao(resposta.status)
    throw new ErroDaApi(resposta.status, mensagem, erros, problema ?? undefined)
  }
  return resposta
}

export const obterEu = (token: string) => chamar<Eu>(token, 'GET', '/api/v1/eu')

/** Todas as páginas de uma lista, para as caixas de escolha. */
export async function buscarTodos<T>(token: string, caminho: string, sinal?: AbortSignal): Promise<T[]> {
  const todos: T[] = []
  for (let pagina = 1; ; pagina++) {
    const resposta = await chamar<Pagina<T>>(token, 'GET', `${caminho}${caminho.includes('?') ? '&' : '?'}pagina=${pagina}&tamanho=100`, undefined, sinal)
    todos.push(...resposta.itens)
    if (resposta.itens.length === 0 || todos.length >= Number(resposta.total)) return todos
  }
}
