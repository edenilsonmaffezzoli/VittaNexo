import { useCallback, useEffect, useState } from 'react';
import { useNavigate } from 'react-router';
import { AlertTriangle, ArrowRight, CalendarDays, CircleCheck, Clock, Receipt, UserCheck, Users, Wallet } from 'lucide-react';
import { api, FinancialSummary, getErrorMessage } from '../services/api';
import { Badge, Button, Card, CardHeader, EmptyState, ErrorMessage, PageHeader, PageSkeleton, StatCard } from '../components';
import { formatCurrency } from '../lib/format';

export default function AdminDashboard() {
  const navigate = useNavigate();

  const [summary, setSummary] = useState<FinancialSummary | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');

  const fetchSummary = useCallback(async () => {
    try {
      const response = await api.get('/api/payments/summary');
      setSummary(response.data);
      setError('');
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao carregar dados'));
    } finally {
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga de dados: o estado só muda depois do await, com a resposta
    fetchSummary();
  }, [fetchSummary]);

  const retry = () => {
    setError('');
    fetchSummary();
  };

  if (isLoading) return <PageSkeleton stats={4} rows={3} label="Carregando painel" />;
  if (error) return <ErrorMessage message={error} onRetry={retry} />;

  const pending = summary?.studentsWithPendingPayments ?? [];

  return (
    <div className="space-y-8">
      <PageHeader
        eyebrow="Painel"
        title="Visão geral"
        description="Alunos, mensalidades e pendências do período."
        actions={
          <>
            <Button variant="secondary" onClick={() => navigate('/schedule')}>
              <CalendarDays className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
              Agenda geral
            </Button>
            <Button onClick={() => navigate('/admin/students')}>
              <Users className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
              Gerenciar alunos
            </Button>
          </>
        }
      />

      <section aria-label="Alunos e pagamentos" className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard label="Total de alunos" value={summary?.totalStudents || 0} icon={Users} tone="ink" />
        <StatCard label="Alunos ativos" value={summary?.activeStudents || 0} icon={UserCheck} tone="teal" />
        <StatCard label="Pagamentos pendentes" value={summary?.pendingPayments || 0} icon={Clock} tone="warning" />
        <StatCard label="Pagamentos atrasados" value={summary?.overduePayments || 0} icon={AlertTriangle} tone="error" />
      </section>

      <section aria-label="Resumo financeiro" className="grid gap-4 md:grid-cols-3">
        <StatCard label="Total esperado" value={formatCurrency(summary?.totalExpected || 0)} icon={Receipt} tone="ink" />
        <StatCard label="Total recebido" value={formatCurrency(summary?.totalReceived || 0)} icon={CircleCheck} tone="success" />
        <StatCard label="Total atrasado" value={formatCurrency(summary?.totalOverdue || 0)} icon={Wallet} tone="error" />
      </section>

      <Card>
        <CardHeader
          title="Alunos com pendências"
          description="Mensalidades vencidas e não pagas."
          action={
            <Button variant="tertiary" size="sm" onClick={() => navigate('/payments')}>
              Financeiro
              <ArrowRight className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
            </Button>
          }
        />
        {pending.length === 0 ? (
          <EmptyState icon={CircleCheck} title="Nenhuma pendência" message="Todos os alunos estão com as mensalidades em dia." />
        ) : (
          <div className="-mx-5 overflow-x-auto sm:-mx-6">
            <table className="w-full min-w-[520px] text-body-sm">
              <thead>
                <tr className="border-y border-border-subtle/70 bg-surface-default/60 text-left text-caption uppercase tracking-wider text-text-secondary">
                  <th scope="col" className="px-5 py-3 font-medium sm:px-6">Aluno</th>
                  <th scope="col" className="px-3 py-3 font-medium">Meses pendentes</th>
                  <th scope="col" className="px-3 py-3 text-right font-medium">Valor devido</th>
                  <th scope="col" className="px-5 py-3 text-right font-medium sm:px-6">Situação</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border-subtle/70">
                {pending.map((student) => (
                  <tr key={student.studentId} className="transition-colors hover:bg-surface-default/50">
                    <td className="px-5 py-4 font-semibold text-text-primary sm:px-6">{student.studentName}</td>
                    <td className="tabular px-3 py-4 text-text-secondary">{student.overdueMonths} mês(es)</td>
                    <td className="tabular px-3 py-4 text-right font-semibold text-state-error">{formatCurrency(student.amountDue)}</td>
                    <td className="px-5 py-4 text-right sm:px-6">
                      <Badge label="Acesso com pendência" tone="error" />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>
    </div>
  );
}
