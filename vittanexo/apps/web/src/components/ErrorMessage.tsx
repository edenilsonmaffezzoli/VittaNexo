import { RefreshCw, WifiOff } from 'lucide-react';
import { Button } from './Button';

interface ErrorMessageProps {
  title?: string;
  message: string;
  onRetry?: () => void;
}

export function ErrorMessage({ title = 'Não foi possível carregar', message, onRetry }: ErrorMessageProps) {
  return (
    <div className="flex animate-fade-in items-center justify-center py-16" role="alert">
      <div className="flex max-w-sm flex-col items-center text-center">
        <span className="mb-5 flex h-14 w-14 items-center justify-center rounded-full bg-state-error/10 text-state-error">
          <WifiOff className="h-6 w-6" strokeWidth={1.75} aria-hidden="true" />
        </span>
        <h2 className="text-heading text-text-primary">{title}</h2>
        <p className="mt-2 text-body-sm text-text-secondary">{message}</p>
        {onRetry && (
          <Button variant="secondary" className="mt-6" onClick={onRetry}>
            <RefreshCw className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
            Tentar novamente
          </Button>
        )}
      </div>
    </div>
  );
}
