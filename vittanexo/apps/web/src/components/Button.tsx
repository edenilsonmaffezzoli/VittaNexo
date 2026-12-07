import { ButtonHTMLAttributes, forwardRef } from 'react';
import clsx from 'clsx';

type Variant = 'primary' | 'secondary' | 'tertiary' | 'danger';
// Aliases mantidos para compatibilidade com usos anteriores.
type LegacyVariant = 'outline-solid' | 'text';

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: Variant | LegacyVariant;
  size?: 'sm' | 'md' | 'lg';
  fullWidth?: boolean;
  loading?: boolean;
}

const variantClasses: Record<Variant, string> = {
  // Coral com rótulo marinho: 4,9:1 (WCAG AA). Branco sobre coral ficaria em 3,0:1.
  primary: 'bg-brand-coral text-brand-ink shadow-sm hover:bg-brand-coral/90 hover:shadow-md active:bg-brand-coral',
  secondary: 'bg-white text-brand-ink border border-brand-ink/25 hover:border-brand-ink/60 hover:bg-brand-ink/3',
  tertiary: 'text-text-link hover:bg-brand-mint/40',
  danger: 'bg-white text-state-error border border-state-error/40 hover:border-state-error hover:bg-state-error/5',
};

const sizeClasses = {
  sm: 'h-9 px-3.5 text-body-sm gap-1.5',
  md: 'h-11 px-5 text-body-sm gap-2',
  lg: 'h-12 px-6 text-body gap-2',
};

const resolve = (v: Variant | LegacyVariant): Variant => (v === 'outline-solid' ? 'secondary' : v === 'text' ? 'tertiary' : v);

export const Button = forwardRef<HTMLButtonElement, ButtonProps>(
  ({ className, variant = 'primary', size = 'md', fullWidth = false, loading = false, disabled, children, type = 'button', ...props }, ref) => (
    <button
      ref={ref}
      type={type}
      aria-busy={loading || undefined}
      disabled={disabled || loading}
      className={clsx(
        'relative inline-flex select-none items-center justify-center whitespace-nowrap rounded-md font-semibold',
        'transition-[background-color,border-color,box-shadow,transform] duration-150 ease-calm active:translate-y-px',
        'disabled:pointer-events-none disabled:opacity-50',
        variantClasses[resolve(variant)],
        sizeClasses[size],
        fullWidth && 'w-full',
        className,
      )}
      {...props}
    >
      {loading && (
        <svg className="h-4 w-4 animate-spin" viewBox="0 0 24 24" aria-hidden="true">
          <circle cx="12" cy="12" r="9" stroke="currentColor" strokeWidth="3" fill="none" opacity=".25" />
          <path d="M21 12a9 9 0 0 0-9-9" stroke="currentColor" strokeWidth="3" strokeLinecap="round" fill="none" />
        </svg>
      )}
      <span className={clsx('inline-flex items-center gap-[inherit]', loading && 'opacity-80')}>{children}</span>
    </button>
  ),
);

Button.displayName = 'Button';
