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
