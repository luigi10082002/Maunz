// O pedido como está e como ficaria com a alteração.
import type { Pedido } from '../api/cliente'
import { dia, emReais } from '../numeros'
import { DadosDoItem } from './DadosDoItem'

type Lado = { itens: Pedido['itens']; total: Pedido['total']; entrega?: string | null }

export function AntesEDepois({ antes, depois }: { antes: Lado; depois: Lado }) {
  return (
    <>
      {[
        { nome: 'Como está', ...antes },
        { nome: 'Como fica', ...depois },
      ].map((lado) => (
        <div key={lado.nome} className="cartao" role="group" aria-label={lado.nome}>
          <strong>{lado.nome}</strong>
          {lado.itens.map((i) => (
            <DadosDoItem key={i.id} item={i} />
          ))}
          <span>Total: {emReais(lado.total)}</span>
          {lado.entrega !== undefined && <span>Entrega prevista: {lado.entrega ? dia(lado.entrega) : 'sem data'}</span>}
        </div>
      ))}
    </>
  )
}
