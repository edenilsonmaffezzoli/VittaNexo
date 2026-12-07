import { ReactNode } from 'react';
import type { MonthlyPayment } from '../services/api';
import { Badge } from './Badge';
import { formatCurrency, formatDate, formatMonth } from '../lib/format';
import { paymentStatus } from '../lib/status';

interface PaymentRowProps {
  payment: MonthlyPayment;
  /** Título da linha: competência (aluno) ou nome do aluno (administrador). */
  title?: ReactNode;
  showMethod?: boolean;
}

export function PaymentRow({ payment, title, showMethod = false }: PaymentRowProps) {
  const status = paymentStatus(payment.status);
  const isPaid = payment.status === 'Paid';
  return (
    <div className="grid grid-cols-1 gap-3 p-5 transition-colors hover:bg-surface-default/50 sm:grid-cols-[minmax(0,1.4fr)_minmax(0,1fr)_minmax(0,1fr)_auto] sm:items-center sm:gap-6">
      <div className="min-w-0">
        <p className="truncate font-semibold text-text-primary">{title ?? `${formatMonth(payment.month)}/${payment.year}`}</p>
        <p className="mt-0.5 text-body-sm text-text-secondary">Vencimento: dia {payment.dueDay}</p>
      </div>
      <div>
        <p className="text-caption text-text-secondary">Valor</p>
        <p className="tabular font-medium text-text-primary">{formatCurrency(payment.amount)}</p>
      </div>
      <div>
        {isPaid ? (
          <>
            <p className="text-caption text-text-secondary">Pago em {payment.paidAt ? formatDate(payment.paidAt) : '-'}</p>
            <p className="tabular font-medium text-state-success">{formatCurrency(payment.paidAmount || 0)}</p>
          </>
        ) : (
          <p className="text-caption text-text-secondary">Aguardando pagamento</p>
        )}
        {showMethod && payment.paymentMethod && <p className="mt-0.5 text-caption text-text-secondary">Forma: {payment.paymentMethod}</p>}
      </div>
      <div className="sm:justify-self-end">
        <Badge label={status.label} tone={status.tone} />
      </div>
    </div>
  );
}
