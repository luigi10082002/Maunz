import type { Pedido } from '../api/cliente'
import { emReais } from '../numeros'

/** O que foi pedido numa peça. O texto do cliente sai sempre como texto. */
export function DadosDoItem({ item }: { item: Pedido['itens'][number] }) {
  const textos = item.personalizacao.itens?.map((t) => t.conteudo).join(' / ')
  const fundos = item.personalizacao.fundos
  return (
    <>
      <span>
        {item.quantidade} x {item.modelo}: {emReais(Number(item.quantidade) * Number(item.precoUnitario))}
      </span>
      {item.opcoes.length > 0 && <span>Opções: {item.opcoes.map((o) => o.nome).join(', ')}</span>}
      {textos && <span>Textos: {textos}</span>}
      {(fundos?.frente || fundos?.verso) && <span>Com foto de fundo</span>}
      {item.personalizacao.queroAlgoDiferente && <span className="texto-livre">Quero algo diferente: {item.personalizacao.queroAlgoDiferente}</span>}
    </>
  )
}
