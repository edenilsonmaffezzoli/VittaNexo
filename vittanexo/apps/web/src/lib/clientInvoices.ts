import type { BadgeTone } from '../components/Badge';
import type { ClientInvoice, ClientInvoiceStatus } from '../services/api';
import type { RegisterInvoicePaymentRequest } from '../services/admin';
import { formatMonth, toIsoDate } from './format';
import { formatAmountInput, parseAmount } from './clients';

// Rótulos, formatação e validação do registro de pagamento das Mensalidades_da_Plataforma
// no detalhe do Cliente (funções puras).

const STATUSES: Record<ClientInvoiceStatus, { label: string; tone: BadgeTone }> = {
  Paga: { label: 'Paga', tone: 'success' },
  // Mesmos tons da situação financeira do Cliente
  EmAberto: { label: 'Em aberto', tone: 'warning' },
  Atrasada: { label: 'Atrasada', tone: 'error' },
};

export function invoiceStatus(status: string): { label: string; tone: BadgeTone } {
  return STATUSES[status as ClientInvoiceStatus] ?? { label: status, tone: 'neutral' };
}

/** Ex.: "Dezembro/2026". */
export function invoiceMonthLabel(invoice: Pick<ClientInvoice, 'year' | 'month'>): string {
  return `${formatMonth(invoice.month)}/${invoice.year}`;
}

/** Ex.: "há 1 dia", "há 12 dias". */
export function overdueLabel(days: number): string {
  return days === 1 ? 'há 1 dia' : `há ${days} dias`;
}

/** Faturas do mês mais recente para o mais antigo (a API já ordena; a tela garante). */
export function sortInvoicesNewestFirst<T extends Pick<ClientInvoice, 'year' | 'month'>>(invoices: readonly T[]): T[] {
  return [...invoices].sort((a, b) => b.year - a.year || b.month - a.month);
}

/** CPF (11 dígitos) ou CNPJ (14 dígitos) com a máscara usual; outros valores ficam como vieram. */
export function formatDocument(document: string): string {
  const digits = document.replace(/\D/g, '');
  if (digits.length === 11) return digits.replace(/^(\d{3})(\d{3})(\d{3})(\d{2})$/, '$1.$2.$3-$4');
  if (digits.length === 14) return digits.replace(/^(\d{2})(\d{3})(\d{3})(\d{4})(\d{2})$/, '$1.$2.$3/$4-$5');
  return document;
}

// ---------- Registro de pagamento (Requisitos 5.5 e 5.7) ----------

export const PAYMENT_METHODS = ['Pix', 'Boleto', 'Transferência', 'Cartão', 'Dinheiro', 'Outro'] as const;

export const OBSERVATION_MAX = 500;

// Mesmas mensagens do ClientInvoiceService da API.
export const PAYMENT_MESSAGES = {
  paidAtRequired: 'Informe a data do pagamento',
  paidAtFuture: 'A data do pagamento não pode ser futura',
  paidAmount: 'O valor pago deve ser maior que zero',
  paymentMethod: 'Informe a forma de pagamento',
  paymentMethodLength: 'A forma de pagamento deve ter no máximo 50 caracteres',
  observationLength: 'A observação deve ter no máximo 500 caracteres',
} as const;

export interface PaymentForm {
  paidAt: string;
  paidAmount: string;
  paymentMethod: string;
  observation: string;
}

export type PaymentFormField = keyof PaymentForm;
export type PaymentFormErrors = Partial<Record<PaymentFormField, string>>;

/** Formulário inicial: pagamento hoje, com o valor da fatura. */
export function initialPaymentForm(invoice: Pick<ClientInvoice, 'amount'>, today: string = toIsoDate()): PaymentForm {
  return { paidAt: today, paidAmount: formatAmountInput(invoice.amount), paymentMethod: '', observation: '' };
}

/** Validação local com as regras da API. `today` no formato AAAA-MM-DD. */
export function validatePaymentForm(form: PaymentForm, today: string = toIsoDate()): PaymentFormErrors {
  const errors: PaymentFormErrors = {};

  if (!/^\d{4}-\d{2}-\d{2}$/.test(form.paidAt)) errors.paidAt = PAYMENT_MESSAGES.paidAtRequired;
  // AAAA-MM-DD compara como texto na mesma ordem das datas
  else if (form.paidAt > today) errors.paidAt = PAYMENT_MESSAGES.paidAtFuture;

  const amount = parseAmount(form.paidAmount);
  if (amount === null || Math.round(amount * 100) / 100 <= 0) errors.paidAmount = PAYMENT_MESSAGES.paidAmount;

  if (form.paymentMethod.trim() === '') errors.paymentMethod = PAYMENT_MESSAGES.paymentMethod;

  if (form.observation.trim().length > OBSERVATION_MAX) errors.observation = PAYMENT_MESSAGES.observationLength;

  return errors;
}

/** Campo de cada mensagem de validação da API, para mostrar o erro junto do campo. */
export function paymentFieldForApiMessage(message: string): PaymentFormField | undefined {
  switch (message) {
    case PAYMENT_MESSAGES.paidAtRequired:
    case PAYMENT_MESSAGES.paidAtFuture:
      return 'paidAt';
    case PAYMENT_MESSAGES.paidAmount:
      return 'paidAmount';
    case PAYMENT_MESSAGES.paymentMethod:
    case PAYMENT_MESSAGES.paymentMethodLength:
      return 'paymentMethod';
    case PAYMENT_MESSAGES.observationLength:
      return 'observation';
    default:
      return undefined;
  }
}

/** Pedido pronto para a API. Chamar só depois de `validatePaymentForm` sem erros. */
export function toPaymentRequest(form: PaymentForm): RegisterInvoicePaymentRequest {
  const observation = form.observation.trim();
  return {
    paidAt: form.paidAt,
    paidAmount: Math.round((parseAmount(form.paidAmount) ?? 0) * 100) / 100,
    paymentMethod: form.paymentMethod.trim(),
    observation: observation === '' ? null : observation,
  };
}
