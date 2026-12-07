import { Link } from 'react-router';
import { ChevronRight, CircleCheck } from 'lucide-react';
import type { DashboardOverdue } from '../../services/admin';
import { formatCurrency } from '../../lib/format';
import { formatDays } from '../../lib/adminDashboard';
import { EmptyState } from '../EmptyState';

/**
 * Clientes com situação financeira Atrasado, com o valor atrasado e os dias de atraso da
 * mensalidade mais antiga. Cada linha abre o detalhe do Cliente (Requisitos 7.6 e 7.7).
 */
export function OverdueTable({ overdue }: { overdue: DashboardOverdue[] }) {
  if (overdue.length === 0) {
    return <EmptyState icon={CircleCheck} title="Nenhum cliente em atraso" message="Nenhum Cliente ativo tem mensalidade da plataforma vencida e não paga." />;
  }

  return (
    <div className="-mx-5 overflow-x-auto sm:-mx-6">
      <table className="w-full text-body-sm">
        <thead>
          <tr className="border-y border-border-subtle/70 bg-surface-default/60 text-left text-caption uppercase tracking-wider text-text-secondary">
            <th scope="col" className="px-5 py-3 font-medium sm:px-6">Cliente</th>
            <th scope="col" className="px-3 py-3 text-right font-medium">Valor atrasado</th>
            <th scope="col" className="py-3 pl-3 pr-5 text-right font-medium sm:pr-6">Atraso</th>
          </tr>
        </thead>
        <tbody className="divide-y divide-border-subtle/70">
          {overdue.map((item) => (
            <tr key={item.clientId} className="relative transition-colors hover:bg-surface-default/60">
              <td className="px-5 py-4 sm:px-6">
                {/* O link cobre a linha inteira (after:inset-0) para a linha toda ser clicável. */}
                <Link
                  to={`/admin/clients/${item.clientId}`}
                  className="font-semibold text-text-primary after:absolute after:inset-0 after:content-[''] hover:text-text-link"
                >
                  {item.tradeName}
                </Link>
              </td>
              <td className="tabular whitespace-nowrap px-3 py-4 text-right font-semibold text-state-error">{formatCurrency(item.amount)}</td>
              <td className="tabular whitespace-nowrap py-4 pl-3 pr-5 text-right text-text-secondary sm:pr-6">
                <span className="inline-flex items-center gap-1">
                  {formatDays(item.daysOverdue)}
                  <ChevronRight className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
                </span>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
