import { useAuth } from '../contexts/AuthContext';
import { useClientAccount } from '../contexts/ClientAccountContext';
import { formatCurrency, formatMonth } from '../lib/format';
import { Alert } from './Alert';

const dias = (n: number) => (n === 1 ? '1 dia' : `${n} dias`);

/**
 * Aviso ao Cliente quando a mensalidade do VittaNexo está atrasada (Requisito 6.2).
 * Só aparece para o perfil Cliente e não bloqueia nada (D-4).
 */
export function ClientBillingBanner() {
  const { user } = useAuth();
  const { account } = useClientAccount();

  if (user?.role !== 'Client' || !account || account.situation !== 'Atrasado') {
    return null;
  }

  const overdue = account.invoices.filter((invoice) => invoice.status === 'Atrasada');

  return (
    <Alert tone="warning" title="Mensalidade do VittaNexo em atraso" className="mb-6">
      {overdue.length > 0 && (
        <ul className="space-y-0.5">
          {overdue.map((invoice) => (
            <li key={invoice.id} className="tabular">
              Mensalidade do VittaNexo de {formatMonth(invoice.month)}/{invoice.year}: {formatCurrency(invoice.amount)}, vencida há{' '}
              {dias(invoice.daysOverdue)}
            </li>
          ))}
        </ul>
      )}
      <p className={overdue.length > 0 ? 'mt-1.5' : undefined}>
        Regularize com o suporte do VittaNexo. O acesso dos seus alunos continua liberado.
      </p>
    </Alert>
  );
}
