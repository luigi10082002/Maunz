import { useFieldArray, useForm } from 'react-hook-form'
import { chamar, type Modelo } from '../../api/cliente'
import { AvisoDeSaida } from '../../componentes/Avisos'
import { Campo } from '../../componentes/Campo'
import { Gerais } from '../../componentes/Gerais'
import { useEnvio } from '../../componentes/useEnvio'
import { opcoesDoModelo, type PropsDaSecao } from './comum'
import { ConflitoDoModelo } from './Conflito'

type Valores = {
  incompatibilidades: { opcaoAId: string; opcaoBId: string; mensagem: string }[]
  dependencias: { opcaoId: string; requerOpcaoId: string }[]
}

export function Combinacoes({ modelo, salvou, atualizar, recarregar }: PropsDaSecao) {
  const form = useForm<Valores>({ defaultValues: { incompatibilidades: modelo.incompatibilidades, dependencias: modelo.dependencias } })
  const proibidas = useFieldArray({ control: form.control, name: 'incompatibilidades' })
  const requeridas = useFieldArray({ control: form.control, name: 'dependencias' })
  const envio = useEnvio(form)
  const { isDirty, errors } = form.formState
  const opcoes = opcoesDoModelo(modelo)
  const escolhas = [{ valor: '', texto: 'Escolha' }, ...opcoes]

  const salvar = envio.salvar(
    (v, falha) => {
      v.incompatibilidades.forEach((c, i) => {
        if (!c.opcaoAId) falha(`incompatibilidades.${i}.opcaoAId`, 'Escolha a primeira opção.')
        if (!c.opcaoBId) falha(`incompatibilidades.${i}.opcaoBId`, 'Escolha a segunda opção.')
      })
      v.dependencias.forEach((d, i) => {
        if (!d.opcaoId) falha(`dependencias.${i}.opcaoId`, 'Escolha a opção.')
        if (!d.requerOpcaoId) falha(`dependencias.${i}.requerOpcaoId`, 'Escolha a opção exigida.')
      })
      return { ...v, versao: Number(modelo.versao) }
    },
    async (t, corpo) => salvou(await chamar<Modelo>(t, 'PUT', `/api/v1/modelos/${modelo.id}/incompatibilidades`, corpo), 'Combinações salvas.'),
  )

  if (opcoes.length < 2) return <p>Cadastre ao menos duas opções nas partes para criar combinações.</p>

  return (
    <>
      {envio.conflito && <ConflitoDoModelo modelo={modelo} atualizar={atualizar} recarregar={recarregar} aoResolver={() => envio.setConflito(false)} falhou={(m) => envio.setGerais([m])} />}
      <Gerais mensagens={envio.gerais} />
      <form onSubmit={(e) => void salvar(e)} noValidate>
        <h2>Não podem ir juntas</h2>
        {proibidas.fields.map((campo, i) => (
          <fieldset key={campo.id} className="bloco">
            <legend>Combinação proibida {i + 1}</legend>
            <Campo campo={{ nome: `incompatibilidades.${i}.opcaoAId`, rotulo: 'Opção', tipo: 'lista', opcoes: escolhas }} registro={form.register(`incompatibilidades.${i}.opcaoAId`)} erro={errors.incompatibilidades?.[i]?.opcaoAId} />
            <Campo campo={{ nome: `incompatibilidades.${i}.opcaoBId`, rotulo: 'Não vai com', tipo: 'lista', opcoes: escolhas }} registro={form.register(`incompatibilidades.${i}.opcaoBId`)} erro={errors.incompatibilidades?.[i]?.opcaoBId} />
            <Campo campo={{ nome: `incompatibilidades.${i}.mensagem`, rotulo: 'Explicação para o cliente', maxLength: 200 }} registro={form.register(`incompatibilidades.${i}.mensagem`)} erro={errors.incompatibilidades?.[i]?.mensagem} />
            <button type="button" className="perigo" aria-label={`Remover combinação proibida ${i + 1}`} onClick={() => proibidas.remove(i)}>
              Remover
            </button>
          </fieldset>
        ))}
        <button type="button" className="secundario" onClick={() => proibidas.append({ opcaoAId: '', opcaoBId: '', mensagem: '' })}>
          Adicionar combinação proibida
        </button>

        <h2>Uma exige a outra</h2>
        {requeridas.fields.map((campo, i) => (
          <fieldset key={campo.id} className="bloco">
            <legend>Dependência {i + 1}</legend>
            <Campo campo={{ nome: `dependencias.${i}.opcaoId`, rotulo: 'Quem escolhe', tipo: 'lista', opcoes: escolhas }} registro={form.register(`dependencias.${i}.opcaoId`)} erro={errors.dependencias?.[i]?.opcaoId} />
            <Campo campo={{ nome: `dependencias.${i}.requerOpcaoId`, rotulo: 'Precisa escolher também', tipo: 'lista', opcoes: escolhas }} registro={form.register(`dependencias.${i}.requerOpcaoId`)} erro={errors.dependencias?.[i]?.requerOpcaoId} />
            <button type="button" className="perigo" aria-label={`Remover dependência ${i + 1}`} onClick={() => requeridas.remove(i)}>
              Remover
            </button>
          </fieldset>
        ))}
        <button type="button" className="secundario" onClick={() => requeridas.append({ opcaoId: '', requerOpcaoId: '' })}>
          Adicionar dependência
        </button>

        <div className="acoes">
          <button type="submit" disabled={envio.enviando || envio.conflito}>
            {envio.enviando ? 'Salvando...' : 'Salvar combinações'}
          </button>
        </div>
      </form>
      <AvisoDeSaida sujo={isDirty} />
    </>
  )
}
