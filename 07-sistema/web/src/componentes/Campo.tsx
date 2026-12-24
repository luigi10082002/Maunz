import type { ReactNode } from 'react'
import type { FieldError, UseFormRegisterReturn } from 'react-hook-form'

export type CampoConfig = {
  nome: string
  rotulo: string
  tipo?: 'text' | 'email' | 'tel' | 'area' | 'lista'
  /** Escolhas do tipo "lista". */
  opcoes?: { valor: string; texto: string }[]
  obrigatorio?: boolean
  maxLength?: number
  dica?: string
  autoComplete?: string
  inputMode?: 'numeric' | 'decimal' | 'tel' | 'email' | 'text'
  /** Conferência antes de enviar, para o que a API recusaria sem apontar o campo. Devolve a mensagem ou nada. */
  validar?: (valor: string) => string | undefined
}

type Props = { campo: CampoConfig; registro: UseFormRegisterReturn; erro?: FieldError; aoLado?: ReactNode }

/** Rótulo, entrada e mensagem de erro ligados por aria-describedby. */
export function Campo({ campo, registro, erro, aoLado }: Props) {
  const id = `campo-${campo.nome}`
  const idErro = `${id}-erro`
  const idDica = `${id}-dica`
  const descritores = [campo.dica ? idDica : '', erro ? idErro : ''].filter(Boolean).join(' ') || undefined
  const comum = { id, ...registro, 'aria-invalid': erro ? true : undefined, 'aria-describedby': descritores, maxLength: campo.maxLength }
  return (
    <div className="campo">
      <label htmlFor={id}>
        {campo.rotulo}
        {campo.obrigatorio ? <span className="obrigatorio"> (obrigatório)</span> : null}
      </label>
      {campo.dica && (
        <p id={idDica} className="dica">
          {campo.dica}
        </p>
      )}
      {aoLado ? (
        <div className="com-lado">
          <Entrada campo={campo} comum={comum} />
          {aoLado}
        </div>
      ) : (
        <Entrada campo={campo} comum={comum} />
      )}
      {erro && (
        <p id={idErro} className="erro">
          {erro.message}
        </p>
      )}
    </div>
  )
}

function Entrada({ campo, comum }: { campo: CampoConfig; comum: UseFormRegisterReturn & { id: string } }) {
  if (campo.tipo === 'lista')
    return (
      <select {...comum}>
        {campo.opcoes?.map((o) => (
          <option key={o.valor} value={o.valor}>
            {o.texto}
          </option>
        ))}
      </select>
    )
  if (campo.tipo === 'area') return <textarea rows={3} {...comum} />
  return <input type={campo.tipo ?? 'text'} autoComplete={campo.autoComplete ?? 'off'} inputMode={campo.inputMode} {...comum} />
}
