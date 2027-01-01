import { chamar, type Modelo, type Pedido } from '../api/cliente'
import { areasDeImagem, DPI_MINIMO, fotoAberta, lerFundos, qualidade } from '../personalizador/fotos'
import { useFotos } from '../personalizador/usarFotos'
import { useSessao } from '../sessao'
import { useConsulta } from './useConsulta'

const AVISOS = {
  borrada: (dpi: string) => `vai sair borrada, ${dpi} dpi (precisa de ${DPI_MINIMO}).`,
  atencao: (dpi: string) => `pode perder nitidez, ${dpi} dpi.`,
  boa: (dpi: string) => `qualidade boa, ${dpi} dpi.`,
}

/** A nitidez de cada foto do item no tamanho impresso, com a conta do servidor (CA100). */
export function QualidadeDasFotos({ item }: { item: Pedido['itens'][number] }) {
  const fundos = lerFundos(item.personalizacao.fundos)
  const faces = (['frente', 'verso'] as const).filter((f) => fundos[f])
  if (faces.length === 0) return null
  return <Avisos item={item} />
}

function Avisos({ item }: { item: Pedido['itens'][number] }) {
  const { token } = useSessao()
  const { dados, erro } = useConsulta(`modelo ${item.modeloId}`, (t, sinal) => chamar<Modelo>(t, 'GET', `/api/v1/modelos/${item.modeloId}`, undefined, sinal))
  const gravados = lerFundos(item.personalizacao.fundos)
  const guardada = (face: 'frente' | 'verso') => {
    const f = gravados[face]
    return f && !item.fotosRemovidas.includes(f.arquivoId) ? f : null
  }
  const fundos = { frente: guardada('frente'), verso: guardada('verso') }
  const { erros } = useFotos(dados, fundos, token)
  if (erro) return <span className="dica">Não deu para conferir a qualidade das fotos.</span>
  if (!dados) return <span className="dica">Conferindo as fotos...</span>
  return (
    <>
      {(['frente', 'verso'] as const).map((face) => {
        const fundo = gravados[face]
        if (!fundo) return null
        const nome = face === 'frente' ? 'Foto da frente' : 'Foto do verso'
        if (!fundos[face]) return <span key={face} className="dica">{nome}: já apagada no prazo de guarda.</span>
        const falha = erros[fundo.arquivoId]
        const foto = fotoAberta(fundo.arquivoId)
        const area = areasDeImagem(dados).find((a) => a.face === face)
        if (falha || !area) return <span key={face} className="dica">{nome}: {falha ?? 'o modelo não tem mais essa área.'}</span>
        if (!foto) return <span key={face} className="dica">{nome}: conferindo...</span>
        const { dpi, nivel } = qualidade(foto, area, fundo.zoom)
        return (
          <span key={face} className={`qualidade ${nivel}`} data-nivel={nivel}>
            {nome}: {AVISOS[nivel](dpi.toLocaleString('pt-BR', { maximumFractionDigits: 1 }))}
          </span>
        )
      })}
    </>
  )
}
