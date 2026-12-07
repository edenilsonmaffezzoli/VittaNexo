import clsx from 'clsx';
import { AnimatedSymbol } from './Logo';

interface LoadingProps {
  message?: string;
  size?: 'sm' | 'md' | 'lg';
  /** Tela cheia com o símbolo da marca. Usar só na abertura da aplicação. */
  fullScreen?: boolean;
}

export function Loading({ message = 'Carregando...', size = 'md', fullScreen = false }: LoadingProps) {
  if (fullScreen) {
    return (
      <div className="fixed inset-0 z-50 flex items-center justify-center bg-surface-default" role="status" aria-live="polite">
        <div className="flex animate-fade-in flex-col items-center gap-4">
          <AnimatedSymbol size={72} />
          {message && <p className="text-body-sm text-text-secondary">{message}</p>}
        </div>
      </div>
    );
  }

  const dims = { sm: 'h-4 w-4', md: 'h-6 w-6', lg: 'h-8 w-8' }[size];
  return (
    <div className="flex items-center justify-center gap-3 p-6 text-text-secondary" role="status" aria-live="polite">
      <svg className={clsx('animate-spin text-brand-teal', dims)} viewBox="0 0 24 24" aria-hidden="true">
        <circle cx="12" cy="12" r="9" stroke="currentColor" strokeWidth="3" fill="none" opacity=".2" />
        <path d="M21 12a9 9 0 0 0-9-9" stroke="currentColor" strokeWidth="3" strokeLinecap="round" fill="none" />
      </svg>
      {message && <span className="text-body-sm">{message}</span>}
    </div>
  );
}
