import { ReactNode } from 'react';
import { Inbox, LucideIcon } from 'lucide-react';
import { Button } from './Button';

interface EmptyStateProps {
  icon?: LucideIcon;
  title: string;
  message?: string;
  actionLabel?: string;
  onAction?: () => void;
  children?: ReactNode;
}

export function EmptyState({ icon: Icon = Inbox, title, message, actionLabel, onAction, children }: EmptyStateProps) {
  return (
    <div className="flex animate-fade-in flex-col items-center justify-center px-6 py-14 text-center">
      <span className="relative mb-5 flex h-16 w-16 items-center justify-center rounded-full bg-brand-mint/50 text-brand-teal">
        <span className="absolute inset-[-6px] rounded-full border border-brand-mint" aria-hidden="true" />
        <Icon className="h-7 w-7" strokeWidth={1.75} aria-hidden="true" />
      </span>
      <h3 className="text-heading text-text-primary">{title}</h3>
      {message && <p className="mt-2 max-w-sm text-body-sm text-text-secondary">{message}</p>}
      {actionLabel && onAction && (
        <Button className="mt-6" onClick={onAction}>
          {actionLabel}
        </Button>
      )}
      {children}
    </div>
  );
}
