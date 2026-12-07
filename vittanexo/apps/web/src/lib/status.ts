import type { BadgeTone } from '../components/Badge';

// Rótulos e tons de exibição dos status devolvidos pela API.
// Apenas apresentação: nenhuma regra de negócio é decidida aqui.

const SCHEDULING: Record<string, { label: string; tone: BadgeTone }> = {
  Scheduled: { label: 'Agendada', tone: 'info' },
  Completed: { label: 'Concluída', tone: 'success' },
  Cancelled: { label: 'Cancelada', tone: 'error' },
  Transferred: { label: 'Transferida', tone: 'warning' },
};

const PAYMENT: Record<string, { label: string; tone: BadgeTone }> = {
  Paid: { label: 'Pago', tone: 'success' },
  Pending: { label: 'Pendente', tone: 'warning' },
  Overdue: { label: 'Atrasado', tone: 'error' },
  Waived: { label: 'Isento', tone: 'info' },
};

export function schedulingStatus(status: string) {
  return SCHEDULING[status] ?? { label: status, tone: 'neutral' as BadgeTone };
}

export function paymentStatus(status: string) {
  return PAYMENT[status] ?? { label: status, tone: 'neutral' as BadgeTone };
}
