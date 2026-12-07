import clsx from 'clsx';

export type BadgeTone = 'success' | 'warning' | 'error' | 'info' | 'neutral' | 'brand';
type LegacyTone = 'default';

interface BadgeProps {
  label: string;
  /** Tom do status. Aceita "variant" por compatibilidade. */
  tone?: BadgeTone;
  variant?: BadgeTone | LegacyTone;
  className?: string;
}

// Fundo com a cor oficial em baixa opacidade, ponto na cor do estado e texto marinho.
// O texto não usa a cor de estado porque o âmbar (#B97818) não atinge 4,5:1 sobre fundo claro.
const tones: Record<BadgeTone, { bg: string; dot: string }> = {
  success: { bg: 'bg-state-success/10', dot: 'bg-state-success' },
  warning: { bg: 'bg-state-warning/15', dot: 'bg-state-warning' },
  error: { bg: 'bg-state-error/10', dot: 'bg-state-error' },
  info: { bg: 'bg-state-info/10', dot: 'bg-state-info' },
  neutral: { bg: 'bg-brand-ink/[0.06]', dot: 'bg-text-secondary' },
  brand: { bg: 'bg-brand-mint/60', dot: 'bg-brand-teal' },
};

export function Badge({ label, tone, variant, className }: BadgeProps) {
  const resolved: BadgeTone = tone ?? (variant === 'default' || !variant ? 'neutral' : variant);
  const t = tones[resolved];
  return (
    <span
      className={clsx(
        'inline-flex h-6 shrink-0 items-center gap-1.5 whitespace-nowrap rounded-pill px-2.5 text-caption font-medium text-brand-ink',
        t.bg,
        className,
      )}
    >
      <span className={clsx('h-1.5 w-1.5 rounded-full', t.dot)} aria-hidden="true" />
      {label}
    </span>
  );
}
