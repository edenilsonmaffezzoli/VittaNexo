import { useId, useState } from 'react';
import { Alert } from '../Alert';
import { Button } from '../Button';
import { Input } from '../Input';
import { Modal } from '../Modal';
import { Select } from '../Select';
import { registerInvoicePayment } from '../../services/admin';
import { ClientInvoice, getErrorMessage } from '../../services/api';
import { formatCalendarDate, formatCurrency, toIsoDate } from '../../lib/format';
import {
  OBSERVATION_MAX,
  PAYMENT_METHODS,
  PaymentForm,
  PaymentFormErrors,
  PaymentFormField,
  initialPaymentForm,
  invoiceMonthLabel,
  paymentFieldForApiMessage,
  toPaymentRequest,
  validatePaymentForm,
} from '../../lib/clientInvoices';

interface InvoicePaymentModalProps {
  /** Fatura sem pagamento; null fecha o modal. */
  invoice: ClientInvoice | null;
  clientName: string;
  onClose: () => void;
  onSaved: (invoice: ClientInvoice) => void;
}

/**
 * Registro manual do pagamento de uma Mensalidade_da_Plataforma (Requisitos 5.5 e 5.7).
 * O formulário só existe enquanto o modal está aberto, então cada abertura começa do zero.
 */
export function InvoicePaymentModal({ invoice, ...props }: InvoicePaymentModalProps) {
  if (!invoice) return null;
  return <InvoicePaymentDialog key={invoice.id} invoice={invoice} {...props} />;
}

function InvoicePaymentDialog({ invoice, clientName, onClose, onSaved }: InvoicePaymentModalProps & { invoice: ClientInvoice }) {
  const formId = useId();
  const [today] = useState(() => toIsoDate());
  const [form, setForm] = useState<PaymentForm>(() => initialPaymentForm(invoice, today));
  const [errors, setErrors] = useState<PaymentFormErrors>({});
  const [apiError, setApiError] = useState('');
  const [isSaving, setIsSaving] = useState(false);

  const update = (field: PaymentFormField, value: string) => {
    setForm((f) => ({ ...f, [field]: value }));
    setErrors((e) => (e[field] ? { ...e, [field]: undefined } : e));
    setApiError('');
  };

  const focusFirstInvalid = () => {
    document.querySelector<HTMLElement>(`#${CSS.escape(formId)} [aria-invalid="true"]`)?.focus();
  };

  const close = () => {
    if (!isSaving) onClose();
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    const found = validatePaymentForm(form, toIsoDate());
    if (Object.keys(found).length > 0) {
      setErrors(found);
      setApiError('');
      requestAnimationFrame(focusFirstInvalid);
      return;
    }

    setIsSaving(true);
    try {
      const saved = await registerInvoicePayment(invoice.id, toPaymentRequest(form));
      onSaved(saved);
    } catch (err) {
      const message = getErrorMessage(err, 'Não foi possível registrar o pagamento.');
      const field = paymentFieldForApiMessage(message);
      if (field) {
        setErrors((current) => ({ ...current, [field]: message }));
        requestAnimationFrame(focusFirstInvalid);
      } else {
        setApiError(message);
      }
      setIsSaving(false);
    }
  };

  const month = invoiceMonthLabel(invoice);

  return (
    <Modal
      open
      onClose={close}
      size="sm"
      title={`Registrar pagamento de ${month}`}
      description={`${clientName} · ${formatCurrency(invoice.amount)} com vencimento em ${formatCalendarDate(invoice.dueDate)}.`}
      footer={
        <>
          <Button variant="secondary" onClick={close} disabled={isSaving}>
            Cancelar
          </Button>
          <Button type="submit" form={formId} loading={isSaving}>
            Registrar pagamento
          </Button>
        </>
      }
    >
      <form id={formId} onSubmit={handleSubmit} className="space-y-4" noValidate>
        <div className="grid gap-4 sm:grid-cols-2">
          <Input
            label="Data do pagamento"
            type="date"
            value={form.paidAt}
            max={today}
            onChange={(e) => update('paidAt', e.target.value)}
            error={errors.paidAt}
            required
          />
          <Input
            label="Valor pago (R$)"
            inputMode="decimal"
            placeholder="0,00"
            value={form.paidAmount}
            onChange={(e) => update('paidAmount', e.target.value)}
            error={errors.paidAmount}
            autoComplete="off"
            required
          />
        </div>
        <Select
          label="Forma de pagamento"
          value={form.paymentMethod}
          onChange={(e) => update('paymentMethod', e.target.value)}
          error={errors.paymentMethod}
          required
        >
          <option value="">Selecione</option>
          {PAYMENT_METHODS.map((method) => (
            <option key={method} value={method}>
              {method}
            </option>
          ))}
        </Select>
        <Input
          label="Observação (opcional)"
          value={form.observation}
          onChange={(e) => update('observation', e.target.value)}
          error={errors.observation}
          maxLength={OBSERVATION_MAX}
          autoComplete="off"
        />
        {apiError && <Alert tone="error">{apiError}</Alert>}
      </form>
    </Modal>
  );
}
