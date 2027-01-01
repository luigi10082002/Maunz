import { emReais } from '../numeros'
import { lerAparencia } from './peca'
import { bloqueio, opcoesAtivas, partesDoCliente, type Escolhas, type Parte } from './regras'
import type { Modelo } from '../api/cliente'

type Props = {
  modelo: Modelo
  escolhas: Escolhas
  aoMarcar: (parteId: string, opcaoId: string) => void
  aoRecusar: (motivo: string) => void
  /** Só as partes desta etapa; sem isso, todas. */
  mostrar?: (parte: Parte) => boolean
  /** Há foto nas duas faces: cor e estampa não aparecem (RN32). */
  fotoNasDuas?: boolean
}

const COBERTAS = ['cor', 'capa', 'estampa']

const comSinal = (valor: number) => (valor === 0 ? '' : ` (${valor > 0 ? '+' : ''}${emReais(valor)})`)

/** Um grupo por parte que o cliente escolhe; o que não pode ser marcado continua à vista, com o motivo. */
export function Opcoes({ modelo, escolhas, aoMarcar, aoRecusar, mostrar = () => true, fotoNasDuas }: Props) {
  return partesDoCliente(modelo).filter(mostrar).map((parte) => (
    <fieldset key={parte.id} className="bloco">
      <legend>{parte.nome}</legend>
      {fotoNasDuas && COBERTAS.includes(parte.codigo.toLowerCase()) && <p className="dica">Não precisa: a foto cobre a frente e o verso.</p>}
      {!parte.obrigatoria && (
        <label className="marca-linha opcao">
          <input type="radio" name={`parte-${parte.id}`} checked={!escolhas[parte.id]} onChange={() => aoMarcar(parte.id, '')} />
          Nenhuma
        </label>
      )}
      {opcoesAtivas(parte).map((o) => {
        const motivo = bloqueio(modelo, escolhas, parte, o.id)
        const cor = lerAparencia(parte.codigo.toLowerCase(), o.valor).cor
        const idMotivo = `motivo-${o.id}`
        return (
          <div key={o.id}>
            <label className="marca-linha opcao">
              <input
                type="radio"
                name={`parte-${parte.id}`}
                checked={escolhas[parte.id] === o.id}
                aria-disabled={motivo ? true : undefined}
                aria-describedby={motivo ? idMotivo : undefined}
                onChange={() => (motivo ? aoRecusar(motivo) : aoMarcar(parte.id, o.id))}
              />
              {cor && <span className="amostra" style={{ background: cor }} aria-hidden="true" />}
              <span>
                {o.nome}
                {comSinal(Number(o.acrescimo))}
              </span>
            </label>
            {motivo && (
              <p id={idMotivo} className="dica motivo">
                {motivo}
              </p>
            )}
          </div>
        )
      })}
    </fieldset>
  ))
}
