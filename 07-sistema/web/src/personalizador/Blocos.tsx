// O que o personalizador do cliente e o do papeleiro mostram igual: a prévia, as medidas e o preço.
import type { Modelo } from '../api/cliente'
import { emReais } from '../numeros'
import type { FundoNaArte } from './fotos'
import { medidas, montarPeca } from './peca'
import { preco, selecionadas, type Escolhas } from './regras'
import type { Bloco } from './textos'
import { Visor } from './Visor'

type Props = { modelo: Modelo; escolhas: Escolhas }

const pecaDe = (modelo: Modelo, escolhas: Escolhas) => montarPeca(modelo, Number(modelo.papel.espessuraFolhaMm), selecionadas(modelo, escolhas))

export function Previa({ modelo, escolhas, textos, fundos }: Props & { textos?: Bloco[]; fundos?: FundoNaArte[] }) {
  const tem = selecionadas(modelo, escolhas)
  const escritos = textos?.length ? ` Textos: ${textos.map((b) => b.conteudo).join('; ')}.` : ''
  const fotos = fundos?.length ? ` Foto de fundo: ${fundos.map((f) => f.face).join(' e ')}.` : ''
  return <Visor peca={{ ...pecaDe(modelo, escolhas), textos, fundos }} descricao={`Prévia de ${modelo.nome}. ${tem.map((s) => `${s.parte.nome}: ${s.opcao.nome}`).join('; ')}.${escritos}${fotos}`} />
}

/** Medidas que saem das escolhas; a ficha usa as que o servidor calcula. */
export function Medidas({ modelo, escolhas }: Props) {
  const peca = pecaDe(modelo, escolhas)
  const m = medidas(peca)
  const numero = (v: number) => v.toLocaleString('pt-BR', { maximumFractionDigits: 1 })
  return (
    <p className="dica">
      Grossura: {numero(m.grossura)} mm{peca.elastico && `. Elástico: corte de cerca de ${numero(m.corteElastico / 10)} cm`}. Cores e brilho mudam na peça impressa.
    </p>
  )
}

export function Preco({ modelo, escolhas, quantidade }: Props & { quantidade: number }) {
  const p = preco(modelo, escolhas)
  return (
    <section className="bloco preco" aria-label="Preço">
      <p>Preço base: {emReais(p.base)}</p>
      {p.acrescimos.map((a) => (
        <p key={a.nome}>{a.nome}: +{emReais(a.valor)}</p>
      ))}
      {p.descontos.map((a) => (
        <p key={a.nome} className="desconto">Desconto ({a.nome}): {emReais(a.valor)}</p>
      ))}
      <p className="total">Preço unitário: {emReais(p.unitario)}</p>
      {quantidade > 1 && <p>Total do item ({quantidade}): {emReais(p.unitario * quantidade)}</p>}
    </section>
  )
}
