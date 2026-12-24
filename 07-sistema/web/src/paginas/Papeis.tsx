import { useParams } from 'react-router'
import type { Papel } from '../api/cliente'
import type { CampoConfig } from '../componentes/Campo'
import { FormularioCadastro } from '../componentes/FormularioCadastro'
import { ListaCadastro, type Coluna } from '../componentes/ListaCadastro'
import { avisoDeNumero, lerNumero, paraCampo } from '../numeros'

const colunas: Coluna<Papel>[] = [
  { titulo: 'Nome', valor: (p) => p.nome },
  { titulo: 'Gramatura', valor: (p) => `${p.gramatura} g` },
  { titulo: 'Espessura da folha', valor: (p) => `${paraCampo(p.espessuraFolhaMm)} mm` },
]

const campos: CampoConfig[] = [
  { nome: 'nome', rotulo: 'Nome', obrigatorio: true, maxLength: 80 },
  { nome: 'gramatura', rotulo: 'Gramatura (g/m²)', obrigatorio: true, inputMode: 'numeric', validar: (v) => (lerNumero(v, 0) === undefined ? 'Use um número inteiro, como 90.' : undefined) },
  {
    nome: 'espessuraFolhaMm',
    rotulo: 'Espessura da folha (mm)',
    obrigatorio: true,
    inputMode: 'decimal',
    dica: 'Grossura de uma folha só. O papel comum de 90 g tem perto de 0,11 mm.',
    validar: (v) => (lerNumero(v, 3) === undefined ? avisoDeNumero(v, '0,11') : undefined),
  },
]

export function ListaPapeis() {
  return (
    <ListaCadastro<Papel>
      titulo="Papéis do miolo"
      recurso="/api/v1/papeis"
      rotaBase="/papeis"
      colunas={colunas}
      textoNovo="Cadastrar papel"
      textoVazio="Nenhum papel cadastrado"
      rotuloBusca="Buscar papel"
    />
  )
}

export function FormularioPapel() {
  const { id } = useParams()
  return (
    <FormularioCadastro<Papel>
      key={id ?? 'novo'}
      recurso="/api/v1/papeis"
      rotaLista="/papeis"
      singular="papel"
      artigo="o"
      campos={campos}
      vazio={{ nome: '', gramatura: '', espessuraFolhaMm: '' }}
      deResposta={(p) => ({ nome: p.nome, gramatura: paraCampo(p.gramatura), espessuraFolhaMm: paraCampo(p.espessuraFolhaMm) })}
      paraCorpo={(v) => ({ nome: v.nome, gramatura: lerNumero(v.gramatura, 0), espessuraFolhaMm: lerNumero(v.espessuraFolhaMm, 3) })}
      semExcluir
    />
  )
}
