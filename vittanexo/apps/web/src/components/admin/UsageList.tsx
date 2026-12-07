import { Link } from 'react-router';
import clsx from 'clsx';
import { Users } from 'lucide-react';
import type { DashboardUsage } from '../../services/admin';
import { formatPercent, usageLevel, UsageLevel } from '../../lib/adminDashboard';
import { EmptyState } from '../EmptyState';

const VISIBLE = 8;

const barColors: Record<UsageLevel, string> = {
  normal: 'bg-brand-teal',
  warning: 'bg-state-warning',
  full: 'bg-state-error',
};

const percentColors: Record<UsageLevel, string> = {
  normal: 'text-text-primary',
  // O âmbar não atinge 4,5:1 como texto; a faixa de atenção fica na cor da barra.
  warning: 'text-text-primary',
  full: 'text-state-error',
};

const levelNotes: Record<UsageLevel, string> = {
  normal: '',
  warning: ' Perto do limite.',
  full: ' Limite atingido.',
};

/** Uso do limite de alunos dos Clientes ativos, do maior percentual para o menor (Requisito 7.5). */
export function UsageList({ usage }: { usage: DashboardUsage[] }) {
  if (usage.length === 0) {
    return <EmptyState icon={Users} title="Nenhum Cliente ativo" message="O uso do limite de alunos aparece quando houver Clientes ativos." />;
  }

  const visible = usage.slice(0, VISIBLE);
  const hidden = usage.length - visible.length;

  return (
    <div>
      <ul className="space-y-4">
        {visible.map((item) => {
          const level = usageLevel(item.percent);
          return (
            <li key={item.clientId}>
              <div className="flex items-baseline justify-between gap-3 text-body-sm">
                <Link
                  to={`/admin/clients/${item.clientId}`}
                  className="min-w-0 truncate font-semibold text-text-primary hover:text-text-link hover:underline"
                >
                  {item.tradeName}
                </Link>
                <span className="tabular shrink-0 text-text-secondary" aria-hidden="true">
                  {item.activeStudents} de {item.maxStudents}
                  <span className={clsx('ml-2 font-semibold', percentColors[level])}>{formatPercent(item.percent)}</span>
                </span>
              </div>
              <div className="mt-2 h-2 overflow-hidden rounded-pill bg-brand-ink/6" aria-hidden="true">
                <div
                  className={clsx('h-full rounded-pill transition-[width] duration-500 ease-calm', barColors[level])}
                  style={{ width: `${Math.min(item.percent, 100)}%` }}
                />
              </div>
              <span className="sr-only">
                {`${item.activeStudents} de ${item.maxStudents} alunos ativos, ${formatPercent(item.percent)} do limite.${levelNotes[level]}`}
              </span>
            </li>
          );
        })}
      </ul>
      {hidden > 0 && (
        <p className="mt-5 text-body-sm text-text-secondary">
          {hidden === 1 ? 'Mais 1 Cliente com uso menor.' : `Mais ${hidden} Clientes com uso menor.`}{' '}
          <Link to="/admin/clients" className="font-medium text-text-link hover:underline">
            Ver todos
          </Link>
        </p>
      )}
    </div>
  );
}
