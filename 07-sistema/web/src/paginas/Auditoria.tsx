import { useEffect } from 'react'
import { useSearchParams } from 'react-router'
import { buscarTodos, chamar, type Pagina, type RegistroDeAuditoria, type UsuarioNaLista } from '../api/cliente'
import { Carregando, Falha } from '../componentes/Estados'
import { Paginacao } from '../componentes/Paginacao'
import { useConsulta } from '../componentes/useConsulta'

const TAMANHO = 20
const acoes: Record<string, string> = { criou: 'Criou', alterou: 'Alterou', excluiu: 'Excluiu' }
// Os nomes das tabelas que o servidor audita.
const entidades: Record<string, string> = {
  arquivo: 'Arquivo', cliente: 'Cliente', compra: 'Compra', conta_pagar: 'Conta a pagar', conta_receber: 'Cobrança', pagamento: 'Pagamento',
  recebimento: 'Recebimento', devolucao: 'Devolução', lancamento_caixa: 'Lançamento de caixa', categoria_despesa: 'Categoria de despesa',
  forma_pagamento: 'Forma de pagamento', fornecedor: 'Fornecedor', insumo: 'Insumo', modelo: 'Modelo', ficha_tecnica: 'Ficha técnica',
  papel: 'Papel', papelaria: 'Papelaria', pedido: 'Pedido', pedido_titular: 'Pedido de dados', usuario: 'Usuário',
}
const filtros = ['de', 'ate', 'usuarioId', 'acao', 'tabela'] as const
const quando = (instante: string) => new Date(instante).toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'medium' })

function campos(alteracoes: unknown) {
  const lista = (alteracoes as { campos?: string[] } | null)?.campos
  return lista?.length ? lista.join(', ') : '—'
}

export function Auditoria() {
  useEffect(() => {
    document.title = 'Auditoria - Maunz'
  }, [])
  const [params, setParams] = useSearchParams()
  const valor = (nome: string) => params.get(nome) ?? ''
  const pagina = Math.max(1, Number(valor('pagina')) || 1)
  const busca = new URLSearchParams({ pagina: String(pagina), tamanho: String(TAMANHO) })
  for (const nome of filtros) if (valor(nome)) busca.set(nome, valor(nome))
  const caminho = `/api/v1/auditoria?${busca}`
  const usuarios = useConsulta('usuarios da auditoria', (t, sinal) => buscarTodos<UsuarioNaLista>(t, '/api/v1/usuarios', sinal))
  const invertido = valor('de') && valor('ate') && valor('ate') < valor('de')

  function trocar(nome: string, novo: string) {
    const outros = new URLSearchParams(params)
    if (novo) outros.set(nome, novo)
    else outros.delete(nome)
    if (nome !== 'pagina') outros.delete('pagina')
    setParams(outros, { replace: true })
  }

  const data = (nome: string, rotulo: string, erro?: string) => (
    <div className="campo">
      <label htmlFor={`filtro-${nome}`}>{rotulo}</label>
      <input id={`filtro-${nome}`} type="date" value={valor(nome)} aria-invalid={erro ? true : undefined} aria-describedby={erro ? `filtro-${nome}-erro` : undefined} onChange={(e) => trocar(nome, e.target.value)} />
      {erro && <p id={`filtro-${nome}-erro`} className="erro" role="alert">{erro}</p>}
    </div>
  )

  const lista = (nome: string, rotulo: string, todas: string, opcoes: [string, string][]) => (
    <div className="campo">
      <label htmlFor={`filtro-${nome}`}>{rotulo}</label>
      <select id={`filtro-${nome}`} value={valor(nome)} onChange={(e) => trocar(nome, e.target.value)}>
        <option value="">{todas}</option>
        {opcoes.map(([v, texto]) => <option key={v} value={v}>{texto}</option>)}
      </select>
    </div>
  )

  return (
    <>
      <h1>Auditoria</h1>
      <div className="filtros">
        {data('de', 'De')}
        {data('ate', 'Até', invertido ? 'O fim é antes do começo.' : undefined)}
        {lista('usuarioId', 'Usuário', 'Todos', (usuarios.dados ?? []).map((u) => [u.id, u.nome]))}
        {lista('acao', 'Ação', 'Todas', Object.entries(acoes))}
        {lista('tabela', 'Entidade', 'Todas', Object.entries(entidades).sort((a, b) => a[1].localeCompare(b[1], 'pt-BR')))}
      </div>
      {!invertido && <Registros caminho={caminho} usuarios={usuarios.dados ?? []} pagina={pagina} ir={(n) => trocar('pagina', String(n))} />}
    </>
  )
}

function Registros({ caminho, usuarios, pagina, ir }: { caminho: string; usuarios: UsuarioNaLista[]; pagina: number; ir: (pagina: number) => void }) {
  const { dados, erro, repetir } = useConsulta(caminho, (t, sinal) => chamar<Pagina<RegistroDeAuditoria>>(t, 'GET', caminho, undefined, sinal))
  if (erro) return <Falha mensagem={Object.values(erro.erros).flat().join(' ') || erro.message} repetir={repetir} />
  if (!dados) return <Carregando />
  if (dados.itens.length === 0) return <p>Nenhum registro com este filtro.</p>
  const nome = (id: string | null) => (id === null ? 'Sistema' : (usuarios.find((u) => u.id === id)?.nome ?? id))
  return (
    <>
      <table className="relatorio" aria-label="Auditoria">
        <thead>
          <tr><th scope="col">Quando</th><th scope="col">Quem</th><th scope="col">Ação</th><th scope="col">Entidade</th><th scope="col">Registro</th><th scope="col">Campos</th></tr>
        </thead>
        <tbody>
          {dados.itens.map((r) => (
            <tr key={r.id}>
              <td data-rotulo="Quando">{quando(r.criadoEm)}</td>
              <td data-rotulo="Quem">{nome(r.usuarioId)}</td>
              <td data-rotulo="Ação">{acoes[r.acao] ?? r.acao}</td>
              <td data-rotulo="Entidade">{entidades[r.tabela] ?? r.tabela}</td>
              <td data-rotulo="Registro">{r.registroId}</td>
              <td data-rotulo="Campos">{campos(r.alteracoes)}</td>
            </tr>
          ))}
        </tbody>
      </table>
      <Paginacao pagina={pagina} paginas={Math.ceil(Number(dados.total) / TAMANHO)} ir={ir} />
    </>
  )
}
