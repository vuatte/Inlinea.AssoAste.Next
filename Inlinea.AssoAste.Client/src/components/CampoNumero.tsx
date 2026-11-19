import { NumberField } from '@base-ui/react/number-field'
import { Minus, Plus } from 'lucide-react'
import { cn } from '@/lib/utils'

/**
 * Campo numerico con pulsanti ± (equivalente di el-input-number): formato italiano, arrotondato a `decimali`.
 * Vuoto → NaN, così la validazione del form lo blocca e non arriva al Backend.
 */
export function CampoNumero({ id, value, onChange, min, max, step = 1, decimali = 0, className, ...aria }: {
  id?: string
  value: number
  onChange: (n: number) => void
  min?: number
  max?: number
  step?: number
  decimali?: number
  className?: string
  'aria-label'?: string
  'aria-invalid'?: boolean
}) {
  const pulsante = 'flex w-8 shrink-0 items-center justify-center text-muted-foreground hover:bg-muted hover:text-foreground disabled:pointer-events-none disabled:opacity-50 [&_svg]:size-3.5'
  return (
    <NumberField.Root
      id={id} value={Number.isNaN(value) ? null : value} onValueChange={v => onChange(v ?? Number.NaN)}
      min={min} max={max} step={step} locale="it-IT"
      format={{ minimumFractionDigits: decimali, maximumFractionDigits: decimali }}
      className={className}
    >
      <NumberField.Group className="flex h-8 w-full overflow-hidden rounded-lg border border-input focus-within:border-ring focus-within:ring-3 focus-within:ring-ring/50 dark:bg-input/30">
        <NumberField.Decrement className={cn(pulsante, 'border-r')} aria-label="Diminuisci"><Minus /></NumberField.Decrement>
        <NumberField.Input className="min-w-0 flex-1 bg-transparent px-2 text-right text-sm tabular-nums outline-none" {...aria} />
        <NumberField.Increment className={cn(pulsante, 'border-l')} aria-label="Aumenta"><Plus /></NumberField.Increment>
      </NumberField.Group>
    </NumberField.Root>
  )
}
