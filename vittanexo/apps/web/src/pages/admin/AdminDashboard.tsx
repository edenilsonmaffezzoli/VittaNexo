import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router';
import clsx from 'clsx';
import { AlertTriangle, Building2, CircleCheck, Receipt, RefreshCw, Wallet } from 'lucide-react';
import { Button, Card, CardHeader, ErrorMessage, PageHeader, PageSkeleton, SegmentedControl, StatCard } from '../../components';
import { OverdueTable } from '../../components/admin/OverdueTable';
import { RevenueChart } from '../../components/admin/RevenueChart';
import { SituationChart } from '../../components/admin/SituationChart';
import { UsageList } from '../../components/admin/UsageList';
import { useEnsureCurrentMonth } from '../../hooks/useEnsureCurrentMonth';
import { AdminDashboard as Dashboard, DashboardMonths, fetchAdminDashboard } from '../../services/admin';
import { getErrorMessage } from '../../services/api';
import { formatCurrency } from '../../lib/format';
import { formatMonthLong, formatPercent } from '../../lib/adminDashboard';

type PeriodOption = '6' | '12';

const PERIOD_OPTIONS: { value: PeriodOption; label: string }[] = [
  { value: '6', label: '6 meses' },
  { value: '12', label: '12 meses' },
];

/** Painel do ADM: indicadores, receita, situações, uso do limite e atrasos (Requisito 7). */
export default function AdminDashboard() {
  const navigate = useNavigate();
  // As mensalidades do mês são geradas antes da primeira carga (Requisito 5.2).
  const ready = useEnsureCurrentMonth();

  const [months, setMonths] = useState<DashboardMonths>(6);
  const [data, setData] = useState<Dashboard | null>(null);
  const [loadedMonths, setLoadedMonths] = useState<DashboardMonths | null>(null);
  const [error, setError] = useState('');
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    if (!ready) return;
    let active = true;
    fetchAdminDashboard(months).then(
      (result) => {
        if (!active) return;
        setData(result);
        setLoadedMonths(months);
        setError('');
      },
      (err) => {
        if (active) setError(getErrorMessage(err, 'Erro ao carregar o painel'));
      },
    );
    return () => {
      active = false;
    };
  }, [ready, months, attempt]);

  const retry = () => {
    setError('');
    setAttempt((n) => n + 1);
  };

  if (!data && error) return <ErrorMessage message={error} onRetry={retry} />;
  if (!data) return <PageSkeleton stats={4} rows={3} label="Carregando painel" />;

  // Troca de período: o gráfico atual fica na tela enquanto o novo carrega.
  const refreshing = loadedMonths !== months && !error;
  const current = data.revenue[data.revenue.length - 1];
  const currentMonthLabel = current ? formatMonthLong(current.year, current.month) : undefined;
  const receivedShare = data.expectedThisMonth > 0 ? (data.receivedThisMonth / data.expectedThisMonth) * 100 : null;

  return (
    <div className="space-y-8">
      <PageHeader
        eyebrow="Plataforma"
        title="Painel da plataforma"
        description="Receita, atrasos e uso do limite de alunos dos Clientes."
        actions={
          <Button variant="secondary" onClick={() => navigate('/admin/clients')}>
            <Building2 className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
            Clientes
          </Button>
        }
      />

      <section aria-label="Indicadores do mês" className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-6">
        <StatCard className="lg:col-span-2" label="Clientes ativos" value={data.activeClients} icon={Building2} tone="teal" />
        <StatCard
          className="lg:col-span-2"
          label="Recebido no mês"
          value={formatCurrency(data.receivedThisMonth)}
          icon={CircleCheck}
          tone="success"
          hint={currentMonthLabel}
        />
        <StatCard
          className="lg:col-span-2"
          label="Previsto no mês"
          value={formatCurrency(data.expectedThisMonth)}
          icon={Receipt}
          tone="ink"
          hint={receivedShare === null ? currentMonthLabel : `${formatPercent(Math.round(receivedShare * 10) / 10)} recebido`}
        />
        <StatCard
          className="lg:col-span-3"
          label="Em atraso"
          value={formatCurrency(data.overdueAmount)}
          icon={Wallet}
          tone="error"
          hint="Mensalidades vencidas e não pagas"
        />
        <StatCard
          className="sm:col-span-2 lg:col-span-3"
          label="Clientes em atraso"
          value={data.overdueClients}
          icon={AlertTriangle}
          tone={data.overdueClients > 0 ? 'error' : 'ink'}
          hint={`de ${data.activeClients} ${data.activeClients === 1 ? 'Cliente ativo' : 'Clientes ativos'}`}
        />
      </section>

      <Card>
        {/* Cabeçalho próprio: no celular o seletor de período vai para baixo do título. */}
        <div className="mb-5 flex flex-col gap-4 sm:flex-row sm:items-start sm:justify-between">
          <div>
            <h2 className="text-heading text-text-primary">Receita</h2>
            <p className="mt-1 text-body-sm text-text-secondary">Previsto e recebido em cada mês.</p>
          </div>
          <div className="shrink-0 self-start">
            <SegmentedControl
              label="Período do gráfico de receita"
              value={String(months) as PeriodOption}
              onChange={(value) => setMonths(Number(value) as DashboardMonths)}
              options={PERIOD_OPTIONS}
            />
          </div>
        </div>
        {error && (
          <div role="alert" className="mb-4 flex flex-wrap items-center justify-between gap-3 rounded-md bg-state-error/10 px-4 py-3 text-body-sm text-text-primary">
            <span>Não foi possível atualizar o gráfico. {error}</span>
            <Button variant="secondary" size="sm" onClick={retry}>
              <RefreshCw className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
              Tentar novamente
            </Button>
          </div>
        )}
        <div aria-busy={refreshing} className={clsx('transition-opacity duration-200', refreshing && 'opacity-50')}>
          <RevenueChart revenue={data.revenue} />
        </div>
        <p role="status" className="sr-only">
          {refreshing ? 'Atualizando o gráfico de receita' : ''}
        </p>
      </Card>

      {/* grid-cols-1 (minmax(0, 1fr)) deixa os nomes longos truncarem em vez de alargar a coluna. */}
      <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
        <Card className="flex flex-col">
          <CardHeader title="Situação financeira" description="Clientes ativos em cada situação." />
          <div className="flex flex-1 items-center justify-center">
            <SituationChart situations={data.situations} />
          </div>
        </Card>
        <Card>
          <CardHeader title="Uso do limite de alunos" description="Alunos ativos sobre o limite do plano." />
          <UsageList usage={data.usage} />
        </Card>
      </div>

      <Card>
        <CardHeader title="Clientes em atraso" description="Valor atrasado e dias desde o vencimento mais antigo." />
        <OverdueTable overdue={data.overdue} />
      </Card>
    </div>
  );
}
