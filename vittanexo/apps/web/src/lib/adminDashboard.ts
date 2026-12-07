import type { DashboardRevenueMonth, DashboardSituations } from '../services/admin';
import { formatCurrency, formatMonth, MONTHS } from './format';

// Formatação e textos do Painel do ADM (funções puras).

/** Ex.: "jan/26". */
export function formatMonthShort(year: number, month: number): string {
  return `${MONTHS[month - 1].substring(0, 3).toLowerCase()}/${String(year).slice(-2)}`;
}

/** Ex.: "Janeiro de 2026". */
export function formatMonthLong(year: number, month: number): string {
  return `${formatMonth(month)} de ${year}`;
}

const compactCurrency = new Intl.NumberFormat('pt-BR', {
  style: 'currency',
  currency: 'BRL',
  notation: 'compact',
  maximumFractionDigits: 1,
});

/** Valor curto para o eixo do gráfico. Ex.: "R$ 1,2 mil". */
export function formatCurrencyCompact(amount: number): string {
  return compactCurrency.format(amount);
}

/** Ex.: "92,5%". */
export function formatPercent(percent: number): string {
  return `${percent.toLocaleString('pt-BR', { maximumFractionDigits: 1 })}%`;
}

export type UsageLevel = 'normal' | 'warning' | 'full';

/** Faixa de uso do limite de alunos: atenção a partir de 90%, limite em 100%. */
export function usageLevel(percent: number): UsageLevel {
  if (percent >= 100) return 'full';
  if (percent >= 90) return 'warning';
  return 'normal';
}

/** Ex.: "1 dia", "12 dias". */
export function formatDays(days: number): string {
  return days === 1 ? '1 dia' : `${days} dias`;
}

/** Texto do aria-label do gráfico de receita. */
export function revenueSummary(revenue: DashboardRevenueMonth[]): string {
  if (revenue.length === 0) return 'Gráfico de receita sem dados.';
  const first = revenue[0];
  const last = revenue[revenue.length - 1];
  const expected = revenue.reduce((sum, r) => sum + r.expected, 0);
  const received = revenue.reduce((sum, r) => sum + r.received, 0);
  return (
    `Gráfico de barras com o previsto e o recebido de ${formatMonthLong(first.year, first.month)} ` +
    `a ${formatMonthLong(last.year, last.month)}. No período, previsto de ${formatCurrency(expected)} ` +
    `e recebido de ${formatCurrency(received)}. A tabela a seguir traz os valores de cada mês.`
  );
}

export const SITUATION_ITEMS = [
  { key: 'emDia', label: 'Em dia', color: 'var(--color-state-success)' },
  { key: 'emAberto', label: 'Em aberto', color: 'var(--color-state-warning)' },
  { key: 'atrasado', label: 'Atrasado', color: 'var(--color-state-error)' },
] as const satisfies readonly { key: keyof DashboardSituations; label: string; color: string }[];

export function situationTotal(situations: DashboardSituations): number {
  return situations.emDia + situations.emAberto + situations.atrasado;
}

function clientsLabel(count: number): string {
  return count === 1 ? '1 Cliente' : `${count} Clientes`;
}

/** Texto do aria-label do gráfico de situações. */
export function situationSummary(situations: DashboardSituations): string {
  const parts = SITUATION_ITEMS.map((item) => `${item.label}: ${clientsLabel(situations[item.key])}`);
  return `Gráfico de rosca com ${clientsLabel(situationTotal(situations))} ativos por situação financeira. ${parts.join('; ')}.`;
}
