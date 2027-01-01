export const situacoes: Record<string, string> = {
  rascunho: 'Rascunho',
  enviado: 'Enviado',
  aguardando_sinal: 'Aguardando sinal',
  sinal_pago: 'Sinal pago',
  em_producao: 'Em produção',
  pronto: 'Pronto',
  entregue: 'Entregue',
  cancelado: 'Cancelado',
}

export const nomeDaSituacao = (situacao: string) => situacoes[situacao] ?? situacao
export const classeDoSelo = (situacao: string) => `selo situacao-${situacao}`

const PROXIMO_PASSO: Record<string, string> = {
  rascunho: 'Confira o resumo e envie à papelaria.',
  enviado: 'Aguarde: a papelaria está avaliando.',
  aguardando_sinal: 'Pague o sinal à papelaria para a produção começar.',
  sinal_pago: 'Aguarde o início da produção.',
  em_producao: 'Aguarde: seu pedido está sendo feito.',
  pronto: 'Retire na papelaria e acerte o saldo.',
  entregue: 'Nada a fazer: pedido entregue.',
  cancelado: 'Nada a fazer: pedido cancelado.',
}

export const proximoPasso = (situacao: string, devolucao?: string | null) =>
  devolucao ? 'A papelaria devolveu o pedido. Veja o comentário, confira e envie de novo.' : PROXIMO_PASSO[situacao]
