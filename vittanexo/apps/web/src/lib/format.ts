// Formatação de apresentação compartilhada pelas telas.
// A interpretação das datas é a mesma usada antes (new Date(valor da API)).

export const MONTHS = [
  'Janeiro', 'Fevereiro', 'Março', 'Abril', 'Maio', 'Junho',
  'Julho', 'Agosto', 'Setembro', 'Outubro', 'Novembro', 'Dezembro',
];

export function formatMonth(month: number): string {
  return MONTHS[month - 1];
}

export function formatCurrency(amount: number): string {
  return new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' }).format(amount);
}

export function formatTime(time: string): string {
  return time.substring(0, 5);
}

/**
 * Data de calendário (dia da aula). A API devolve "2026-12-09T00:00:00Z"; converter isso com
 * new Date() no fuso de São Paulo vira 08/12 às 21h. Usa só a parte AAAA-MM-DD, no fuso local.
 */
export function parseCalendarDate(value: string): Date {
  const [y, m, d] = value.substring(0, 10).split('-').map(Number);
  return new Date(y, m - 1, d);
}

/** AAAA-MM-DD da data local (hoje, por padrão). */
export function toIsoDate(date: Date = new Date()): string {
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

/** Ex.: "Domingo, 6 de dezembro" (só a primeira letra em maiúscula). */
export function formatDateLong(value: string): string {
  const text = parseCalendarDate(value).toLocaleDateString('pt-BR', { weekday: 'long', day: 'numeric', month: 'long' });
  return text.charAt(0).toUpperCase() + text.slice(1);
}

/** Data e hora reais (ex.: data do pagamento). */
export function formatDate(value: string): string {
  return new Date(value).toLocaleDateString('pt-BR');
}

export function formatCalendarDate(value: string): string {
  return parseCalendarDate(value).toLocaleDateString('pt-BR');
}

export function dateParts(value: string): { day: string; weekday: string; month: string } {
  const d = parseCalendarDate(value);
  return {
    day: d.toLocaleDateString('pt-BR', { day: '2-digit' }),
    weekday: d.toLocaleDateString('pt-BR', { weekday: 'short' }).replace('.', ''),
    month: d.toLocaleDateString('pt-BR', { month: 'short' }).replace('.', ''),
  };
}

export function initials(name?: string): string {
  if (!name) return '?';
  const parts = name.trim().split(/\s+/);
  const first = parts[0]?.[0] ?? '';
  const last = parts.length > 1 ? parts[parts.length - 1][0] : '';
  return (first + last).toUpperCase();
}
