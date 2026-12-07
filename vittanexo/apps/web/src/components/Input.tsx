import { InputHTMLAttributes, ReactNode, forwardRef, useId, useState } from 'react';
import clsx from 'clsx';
import { AlertCircle, Eye, EyeOff } from 'lucide-react';
import { fieldClasses } from '../lib/fieldClasses';

interface InputProps extends InputHTMLAttributes<HTMLInputElement> {
  label: string;
  error?: string;
  hint?: string;
  leading?: ReactNode;
}

export function FieldMessage({ id, error, hint }: { id: string; error?: string; hint?: string }) {
  if (!error && !hint) return null;
  return (
    <p id={id} className={clsx('mt-1.5 flex items-start gap-1.5 text-caption', error ? 'text-state-error' : 'text-text-secondary')}>
      {error && <AlertCircle className="mt-px h-3.5 w-3.5 shrink-0" aria-hidden="true" />}
      {error || hint}
    </p>
  );
}

export const Input = forwardRef<HTMLInputElement, InputProps>(
  ({ className, label, error, hint, leading, type = 'text', id, ...props }, ref) => {
    const autoId = useId();
    const inputId = id ?? autoId;
    const messageId = `${inputId}-msg`;
    const [showPassword, setShowPassword] = useState(false);
    const isPassword = type === 'password';

    return (
      <div className="w-full">
        <label htmlFor={inputId} className="mb-1.5 block text-body-sm font-medium text-text-primary">
          {label}
        </label>
        <div className="relative">
          {leading && (
            <span className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 text-text-secondary">{leading}</span>
          )}
          <input
            ref={ref}
            id={inputId}
            type={isPassword && showPassword ? 'text' : type}
            aria-invalid={error ? true : undefined}
            aria-describedby={error || hint ? messageId : undefined}
            className={clsx(fieldClasses(!!error), leading && 'pl-10', isPassword && 'pr-11', className)}
            {...props}
          />
          {isPassword && (
            <button
              type="button"
              onClick={() => setShowPassword(!showPassword)}
              aria-label={showPassword ? 'Ocultar senha' : 'Mostrar senha'}
              className="absolute right-1.5 top-1/2 flex h-8 w-8 -translate-y-1/2 items-center justify-center rounded-sm text-text-secondary transition-colors hover:bg-brand-ink/5 hover:text-text-primary"
            >
              {showPassword ? <EyeOff className="h-[18px] w-[18px]" strokeWidth={1.75} /> : <Eye className="h-[18px] w-[18px]" strokeWidth={1.75} />}
            </button>
          )}
        </div>
        <FieldMessage id={messageId} error={error} hint={hint} />
      </div>
    );
  },
);

Input.displayName = 'Input';
