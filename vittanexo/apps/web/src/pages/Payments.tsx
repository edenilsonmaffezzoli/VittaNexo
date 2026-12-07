import { useCallback, useEffect, useState } from 'react';
import { CircleCheck, Clock, Receipt } from 'lucide-react';
import { api, MonthlyPayment, getErrorMessage } from '../services/api';
import { Card, EmptyState, ErrorMessage, PageHeader, PageSkeleton, StatCard } from '../components';
import { PaymentRow } from '../components/PaymentRow';
import { formatCurrency } from '../lib/format';

export default function Payments() {
  const [payments, setPayments] = useState<MonthlyPayment[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');

  const fetchPayments = useCallback(async () => {
    try {
      const response = await api.get('/api/payments/my');
      setPayments(response.data);
      setError('');
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao carregar pagamentos'));
    } finally {
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga de dados: o estado só muda depois do await, com a resposta
    fetchPayments();
  }, [fetchPayments]);

  const retry = () => {
    setError('');
    fetchPayments();
  };

  if (isLoading) return <PageSkeleton stats={2} rows={3} label="Carregando mensalidades" />;
  if (error) return <ErrorMessage message={error} onRetry={retry} />;

  const totalPending = payments.filter((p) => p.status === 'Pending' || p.status === 'Overdue').reduce((sum, p) => sum + p.amount, 0);
  const totalPaid = payments.filter((p) => p.status === 'Paid').reduce((sum, p) => sum + (p.paidAmount || 0), 0);

  return (
    <div className="space-y-6">
      <PageHeader eyebrow="Financeiro" title="Minhas mensalidades" description="Situação de cada mês e o histórico de pagamentos." />

      <div className="grid gap-4 sm:grid-cols-2">
        <StatCard label="Total pago" value={formatCurrency(totalPaid)} icon={CircleCheck} tone="success" />
        <StatCard label="Pendente" value={formatCurrency(totalPending)} icon={Clock} tone={totalPending > 0 ? 'warning' : 'ink'} />
      </div>

      {payments.length === 0 ? (
        <Card>
          <EmptyState icon={Receipt} title="Nenhuma mensalidade" message="Você não possui mensalidades cadastradas" />
        </Card>
      ) : (
        <section aria-labelledby="historico">
          <h2 id="historico" className="mb-3 text-heading text-text-primary">
            Histórico de pagamentos
          </h2>
          <Card padding="none" className="divide-y divide-border-subtle/70 overflow-hidden">
            {payments.map((payment) => (
              <PaymentRow key={payment.id} payment={payment} showMethod />
            ))}
          </Card>
        </section>
      )}
    </div>
  );
}
