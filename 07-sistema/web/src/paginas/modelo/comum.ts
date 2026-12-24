import { chamar, type Modelo } from '../../api/cliente'

export type PropsDaSecao = {
  modelo: Modelo
  /** Gravou: troca o modelo, monta a seção de novo e mostra o aviso. */
  salvou: (novo: Modelo, aviso: string) => void
  /** Só a versão mudou (a pessoa quis manter o que digitou). */
  atualizar: (novo: Modelo) => void
  recarregar: () => void
}

export const buscarModelo = (token: string, id: string) => chamar<Modelo>(token, 'GET', `/api/v1/modelos/${id}`)

/** As opções de todas as partes, como "Parte: opção", para as caixas de escolha. */
export const opcoesDoModelo = (m: Modelo) =>
  m.partes.flatMap((p) => p.opcoes.map((o) => ({ valor: o.id, texto: `${p.nome}: ${o.nome}${o.ativo ? '' : ' (desativada)'}` })))
