import { useState } from 'react'
import { Link, useLocation, useNavigate, useParams, useSearchParams } from 'react-router'
import { buscarTodos, chamar, type Modelo, type ModeloResumo, type Papel } from '../api/cliente'
import { Espera } from '../componentes/Consulta'
import { useConsulta } from '../componentes/useConsulta'
import { ListaCadastro, type Coluna } from '../componentes/ListaCadastro'
import { emReais } from '../numeros'
import { Combinacoes } from './modelo/Combinacoes'
import { Dados } from './modelo/Dados'
import { Fichas } from './modelo/Fichas'
import { Partes } from './modelo/Partes'
import { Publicar } from './modelo/Publicar'
import type { PropsDaSecao } from './modelo/comum'

const colunas: Coluna<ModeloResumo>[] = [
  { titulo: 'Nome', valor: (m) => m.nome },
  { titulo: 'Situação', valor: (m) => (m.publicado ? 'Publicado' : 'Rascunho'), classe: (m) => (m.publicado ? 'selo publicado' : 'selo') },
  { titulo: 'Preço', valor: (m) => emReais(m.precoBase) },
]

export function ListaModelos() {
  return (
    <ListaCadastro<ModeloResumo>
      titulo="Modelos"
      recurso="/api/v1/modelos"
      rotaBase="/modelos"
      colunas={colunas}
      textoNovo="Cadastrar modelo"
      textoVazio="Nenhum modelo cadastrado"
      rotuloBusca="Buscar modelo"
    />
  )
}

export function TelaModelo() {
  const { id } = useParams()
  return id ? <Edicao key={id} id={id} /> : <Novo />
}

const usePapeis = () => useConsulta('papeis', (t, sinal) => buscarTodos<Papel>(t, '/api/v1/papeis', sinal))

const Voltar = () => (
  <p>
    <Link className="voltar" to="/modelos">← Voltar para a lista</Link>
  </p>
)

function Novo() {
  const papeis = usePapeis()
  const navegar = useNavigate()
  return (
    <section aria-labelledby="titulo-modelo">
      <Voltar />
      <h1 id="titulo-modelo">Modelo novo</h1>
      <p>O modelo nasce como rascunho. Depois de salvar, monte as partes e publique.</p>
      {papeis.dados ? (
        <Dados papeis={papeis.dados} salvou={(m) => navegar(`/modelos/${m.id}`, { state: { aviso: 'Modelo cadastrado.' } })} />
      ) : (
        <Espera erro={papeis.erro} repetir={papeis.repetir} />
      )}
    </section>
  )
}

const secoes = [
  { chave: 'dados', texto: 'Dados e medidas' },
  { chave: 'partes', texto: 'Partes' },
  { chave: 'combinacoes', texto: 'Combinações' },
  { chave: 'publicar', texto: 'Publicar' },
  { chave: 'ficha', texto: 'Ficha técnica' },
]

function Edicao({ id }: { id: string }) {
  const carga = useConsulta(`modelo-${id}`, async (t, sinal) => ({
    modelo: await chamar<Modelo>(t, 'GET', `/api/v1/modelos/${id}`, undefined, sinal),
    papeis: await buscarTodos<Papel>(t, '/api/v1/papeis', sinal),
  }))
  return (
    <section aria-labelledby="titulo-modelo">
      <Voltar />
      {carga.dados ? (
        <Secoes {...carga.dados} recarregar={carga.repetir} />
      ) : (
        <>
          <h1 id="titulo-modelo">Modelo</h1>
          <Espera erro={carga.erro} repetir={carga.repetir} />
        </>
      )}
    </section>
  )
}

function Secoes({ modelo: inicial, papeis, recarregar }: { modelo: Modelo; papeis: Papel[]; recarregar: () => void }) {
  const [modelo, setModelo] = useState(inicial)
  // Muda a cada salvamento: a seção é montada de novo com o que o servidor gravou (e os ids novos).
  const [recarga, setRecarga] = useState(0)
  const chegada = (useLocation().state as { aviso?: string } | null)?.aviso
  const [aviso, setAviso] = useState(chegada)
  const [params] = useSearchParams()
  const secao = secoes.find((s) => s.chave === params.get('secao'))?.chave ?? 'dados'

  const props: PropsDaSecao = {
    modelo,
    recarregar,
    atualizar: setModelo,
    salvou: (novo, mensagem) => {
      setModelo(novo)
      setRecarga((n) => n + 1)
      setAviso(mensagem)
    },
  }
  const chave = `${secao}-${recarga}`

  return (
    <>
      <h1 id="titulo-modelo">{modelo.nome}</h1>
      <p className={modelo.publicado ? 'selo publicado' : 'selo'}>{modelo.publicado ? 'Publicado' : 'Rascunho: os clientes ainda não veem'}</p>
      <nav aria-label="Seções do modelo" className="secoes">
        <ul>
          {secoes.map((s) => (
            <li key={s.chave}>
              <Link to={`?secao=${s.chave}`} replace aria-current={s.chave === secao ? 'page' : undefined} onClick={() => setAviso(undefined)}>
                {s.texto}
              </Link>
            </li>
          ))}
        </ul>
      </nav>
      {aviso && <p role="status" className="aviso-ok">{aviso}</p>}
      {secao === 'dados' && <Dados key={chave} papeis={papeis} {...props} />}
      {secao === 'partes' && <Partes key={chave} {...props} />}
      {secao === 'combinacoes' && <Combinacoes key={chave} {...props} />}
      {secao === 'publicar' && <Publicar key={chave} {...props} />}
      {secao === 'ficha' && <Fichas key={modelo.id} modelo={modelo} />}
    </>
  )
}
