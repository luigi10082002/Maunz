import { classeDoSelo, nomeDaSituacao } from './situacoes'

/** Situação do pedido: sempre com o nome, nunca só a cor. */
export function SeloSituacao({ situacao }: { situacao: string }) {
  return <p className={classeDoSelo(situacao)}>{nomeDaSituacao(situacao)}</p>
}
