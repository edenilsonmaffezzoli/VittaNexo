import { ReactNode } from 'react';
import clsx from 'clsx';
import { AlertTriangle, CheckCircle2, Info, XCircle } from 'lucide-react';

type Tone = 'info' | 'success' | 'warning' | 'error';

const config: Record<Tone, { box: string; icon: typeof Info; iconColor: string }> = {
  info: { box: 'bg-state-info/[0.07] border-state-info/25', icon: Info, iconColor: 'text-state-info' },
  success: { box: 'bg-state-success/[0.07] border-state-success/25', icon: CheckCircle2, iconColor: 'text-state-success' },
  warning: { box: 'bg-state-warning/10 border-state-warning/30', icon: AlertTriangle, iconColor: 'text-state-warning' },
  error: { box: 'bg-state-error/[0.07] border-state-error/25', icon: XCircle, iconColor: 'text-state-error' },
};

interface AlertProps {
  tone?: Tone;
  title?: string;
  children?: ReactNode;
  action?: ReactNode;
  className?: string;
}

// Estados combinam cor, ícone e mensagem (brand kit). O texto fica em marinho para manter contraste.
export function Alert({ tone = 'info', title, children, action, className }: AlertProps) {
  const c = config[tone];
  const Icon = c.icon;
  return (
    <div
      role={tone === 'error' || tone === 'warning' ? 'alert' : 'status'}
      className={clsx('flex gap-3 rounded-md border p-4 text-body-sm text-text-primary', c.box, className)}
    >
      <Icon className={clsx('mt-0.5 h-5 w-5 shrink-0', c.iconColor)} strokeWidth={1.75} aria-hidden="true" />
      <div className="min-w-0 flex-1">
        {title && <p className="font-semibold">{title}</p>}
        {children && <div className={clsx(title && 'mt-0.5', 'text-text-primary/85')}>{children}</div>}
      </div>
      {action && <div className="shrink-0 self-center">{action}</div>}
    </div>
  );
}
