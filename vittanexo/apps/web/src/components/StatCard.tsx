import { ReactNode } from 'react';
import clsx from 'clsx';
import { LucideIcon } from 'lucide-react';
import { Card } from './Card';

type Tone = 'ink' | 'teal' | 'coral' | 'success' | 'warning' | 'error' | 'info';

const tones: Record<Tone, string> = {
  ink: 'bg-brand-ink/[0.06] text-brand-ink',
  teal: 'bg-brand-mint/60 text-brand-teal',
  coral: 'bg-brand-coral/15 text-brand-ink',
  success: 'bg-state-success/10 text-state-success',
  warning: 'bg-state-warning/15 text-brand-ink',
  error: 'bg-state-error/10 text-state-error',
  info: 'bg-state-info/10 text-state-info',
};

interface StatCardProps {
  label: string;
  value: ReactNode;
  icon: LucideIcon;
  tone?: Tone;
  hint?: ReactNode;
  className?: string;
}

export function StatCard({ label, value, icon: Icon, tone = 'ink', hint, className }: StatCardProps) {
  return (
    <Card className={clsx('flex flex-col gap-4', className)}>
      <div className="flex items-center justify-between gap-3">
        <p className="text-body-sm font-medium text-text-secondary">{label}</p>
        <span className={clsx('flex h-9 w-9 items-center justify-center rounded-md', tones[tone])}>
          <Icon className="h-[18px] w-[18px]" strokeWidth={1.75} aria-hidden="true" />
        </span>
      </div>
      <div>
        <p className="tabular font-display text-metric text-text-primary">{value}</p>
        {hint && <p className="mt-1 text-caption text-text-secondary">{hint}</p>}
      </div>
    </Card>
  );
}
