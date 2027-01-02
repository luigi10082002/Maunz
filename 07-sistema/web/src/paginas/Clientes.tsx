import { useNavigate } from 'react-router'
import { chamar, type Cliente } from '../api/cliente'
import type { CampoConfig } from '../componentes/Campo'
import { FormularioCadastro } from '../componentes/FormularioCadastro'
import { DadosDoTitular } from '../componentes/DadosDoTitular'
import { ListaCadastro, type Coluna } from '../componentes/ListaCadastro'

const colunas: Coluna<Cliente>[] = [
  { titulo: 'Nome', valor: (c) => c.nome },
  { titulo: 'Telefone', valor: (c) => c.telefone ?? '' },
  { titulo: 'E-mail', valor: (c) => c.email ?? '' },
]

const campos: CampoConfig[] = [
  { nome: 'nome', rotulo: 'Nome', obrigatorio: true, maxLength: 120, autoComplete: 'name' },
  { nome: 'telefone', rotulo: 'Telefone', tipo: 'tel', maxLength: 20, autoComplete: 'tel', dica: 'Informe o telefone ou o e-mail.' },
  { nome: 'email', rotulo: 'E-mail', tipo: 'email', maxLength: 254, autoComplete: 'email' },
  { nome: 'cpf', rotulo: 'CPF', maxLength: 14, inputMode: 'numeric', dica: 'Com ou sem pontos, se a pessoa quiser informar.' },
  { nome: 'observacao', rotulo: 'Observação', tipo: 'area' },
]

export function ListaClientes() {
  return (
    <ListaCadastro<Cliente>
      titulo="Clientes"
      recurso="/api/v1/clientes"
      rotaBase="/clientes"
      colunas={colunas}
      textoNovo="Cadastrar cliente"
      textoVazio="Nenhum cliente cadastrado"
      rotuloBusca="Buscar cliente"
    />
  )
}

export function FormularioCliente() {
  const navegar = useNavigate()
  return (
    <FormularioCadastro<Cliente>
      recurso="/api/v1/clientes"
      rotaLista="/clientes"
      singular="cliente"
      artigo="o"
      campos={campos}
      vazio={{ nome: '', telefone: '', email: '', cpf: '', observacao: '' }}
      deResposta={(c) => ({ nome: c.nome, telefone: c.telefone ?? '', email: c.email ?? '', cpf: c.cpf ?? '', observacao: c.observacao ?? '' })}
      paraCorpo={(v) => v}
      // Sem conta, a papelaria gera a cópia e anonimiza a pedido do cliente (RN75).
      extra={({ registro, versao }) => (
        <section className="secao" aria-labelledby="titulo-lgpd">
          <h2 id="titulo-lgpd">Dados do titular (LGPD)</h2>
          <DadosDoTitular
            clienteId={registro.id}
            nome={registro.nome}
            versao={versao}
            reler={(t) => chamar<Cliente>(t, 'GET', `/api/v1/clientes/${registro.id}`).then((c) => ({ nome: c.nome, versao: Number(c.versao) }))}
            aoMudar={() => navegar('/clientes', { state: { aviso: 'Dados do cliente anonimizados.' } })}
          />
        </section>
      )}
    />
  )
}
