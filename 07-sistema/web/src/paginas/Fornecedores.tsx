import type { Fornecedor } from '../api/cliente'
import type { CampoConfig } from '../componentes/Campo'
import { FormularioCadastro } from '../componentes/FormularioCadastro'
import { ListaCadastro, type Coluna } from '../componentes/ListaCadastro'

const colunas: Coluna<Fornecedor>[] = [
  { titulo: 'Nome', valor: (f) => f.nome },
  { titulo: 'Contato', valor: (f) => f.contato ?? '' },
  { titulo: 'Telefone', valor: (f) => f.telefone ?? '' },
  { titulo: 'Prazo de entrega', valor: (f) => (f.prazoEntregaDias == null ? '' : `${f.prazoEntregaDias} dia${f.prazoEntregaDias === 1 ? '' : 's'}`) },
  { titulo: 'Pagamento', valor: (f) => f.condicaoPagamento ?? '' },
]

const campos: CampoConfig[] = [
  { nome: 'nome', rotulo: 'Nome', obrigatorio: true, maxLength: 120 },
  { nome: 'contato', rotulo: 'Pessoa de contato', maxLength: 120, autoComplete: 'off' },
  { nome: 'telefone', rotulo: 'Telefone ou WhatsApp', tipo: 'tel', maxLength: 20 },
  { nome: 'email', rotulo: 'E-mail', tipo: 'email', maxLength: 254 },
  { nome: 'prazoEntregaDias', rotulo: 'Prazo de entrega (em dias)', inputMode: 'numeric', validar: (v) => (v === '' || /^\d{1,9}$/.test(v) ? undefined : 'Use um número inteiro de dias, como 7.') },
  { nome: 'condicaoPagamento', rotulo: 'Condição de pagamento', maxLength: 120, dica: 'Por exemplo: à vista, 30 dias, 30/60 (uma conta por prazo).' },
  { nome: 'observacao', rotulo: 'Observação', tipo: 'area' },
]

export function ListaFornecedores() {
  return (
    <ListaCadastro<Fornecedor>
      titulo="Fornecedores"
      recurso="/api/v1/fornecedores"
      rotaBase="/fornecedores"
      colunas={colunas}
      textoNovo="Cadastrar fornecedor"
      textoVazio="Nenhum fornecedor cadastrado"
      rotuloBusca="Buscar fornecedor"
    />
  )
}

export function FormularioFornecedor() {
  return (
    <FormularioCadastro<Fornecedor>
      recurso="/api/v1/fornecedores"
      rotaLista="/fornecedores"
      singular="fornecedor"
      artigo="o"
      campos={campos}
      vazio={{ nome: '', contato: '', telefone: '', email: '', prazoEntregaDias: '', condicaoPagamento: '', observacao: '' }}
      deResposta={(f) => ({
        nome: f.nome,
        contato: f.contato ?? '',
        telefone: f.telefone ?? '',
        email: f.email ?? '',
        prazoEntregaDias: f.prazoEntregaDias == null ? '' : String(f.prazoEntregaDias),
        condicaoPagamento: f.condicaoPagamento ?? '',
        observacao: f.observacao ?? '',
      })}
      paraCorpo={(v) => ({ ...v, prazoEntregaDias: v.prazoEntregaDias.trim() === '' ? null : Number(v.prazoEntregaDias) })}
      avisoAoExcluir="Ele deixa de aparecer na lista, mas continua aparecendo nos insumos em que já está ligado."
    />
  )
}
