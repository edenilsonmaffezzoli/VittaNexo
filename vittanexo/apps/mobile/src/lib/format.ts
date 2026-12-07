import type { BadgeTone } from '../components/Badge';

// Formatação de apresentação. A interpretação das datas é a mesma usada antes (new Date(valor da API)).

export const MONTHS = [
  'Janeiro', 'Fevereiro', 'Março', 'Abril', 'Maio', 'Junho',
  'Julho', 'Agosto', 'Setembro', 'Outubro', 'Novembro', 'Dezembro',
];

export const formatMonth = (month: number) => MONTHS[month - 1];

export const formatCurrency = (amount: number) =>
  new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' }).format(amount);

export const formatTime = (time: string) => time.substring(0, 5);

const capitalize = (s: string) => s.charAt(0).toUpperCase() + s.slice(1);

/**
 * Data de calendário (dia da aula). A API devolve "2026-12-09T00:00:00Z"; new Date() no fuso de
 * São Paulo viraria 08/12 às 21h. Usa só a parte AAAA-MM-DD, no fuso local.
 */
export function parseCalendarDate(value: string): Date {
  const [y, m, d] = value.substring(0, 10).split('-').map(Number);
  return new Date(y, m - 1, d);
}

export function toIsoDate(date: Date = new Date()): string {
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

export const formatDateLong = (value: string) =>
  capitalize(parseCalendarDate(value).toLocaleDateString('pt-BR', { weekday: 'long', day: 'numeric', month: 'long' }));

export const formatDateShort = (value: string) =>
  capitalize(parseCalendarDate(value).toLocaleDateString('pt-BR', { weekday: 'short', day: 'numeric', month: 'short' }));

export function dateParts(value: string) {
  const d = parseCalendarDate(value);
  return {
    day: d.toLocaleDateString('pt-BR', { day: '2-digit' }),
    weekday: d.toLocaleDateString('pt-BR', { weekday: 'short' }).replace('.', '').toUpperCase(),
  };
}

export function initials(name?: string): string {
  if (!name) return '?';
  const parts = name.trim().split(/\s+/);
  return ((parts[0]?.[0] ?? '') + (parts.length > 1 ? parts[parts.length - 1][0] : '')).toUpperCase();
}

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

export const schedulingStatus = (s: string) => SCHEDULING[s] ?? { label: s, tone: 'neutral' as BadgeTone };
export const paymentStatus = (s: string) => PAYMENT[s] ?? { label: s, tone: 'neutral' as BadgeTone };
