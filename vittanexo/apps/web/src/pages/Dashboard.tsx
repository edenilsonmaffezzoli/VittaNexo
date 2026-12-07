import { useCallback, useEffect, useState } from 'react';
import { useNavigate } from 'react-router';
import { ArrowRight, CalendarDays, CalendarPlus } from 'lucide-react';
import { useAuth } from '../contexts/AuthContext';
import { api, Student, Scheduling, getErrorMessage } from '../services/api';
import { Alert, Badge, Button, Card, EmptyState, ErrorMessage, PageHeader, PageSkeleton } from '../components';
import { ScheduleItem } from '../components/ScheduleItem';
import { toIsoDate } from '../lib/format';

// Quantidade de aulas listadas no Início. A lista completa fica em Minha agenda.
const MAX_ITEMS = 5;

export default function Dashboard() {
  const navigate = useNavigate();
  const { user } = useAuth();

  const [student, setStudent] = useState<Student | null>(null);
  const [upcoming, setUpcoming] = useState<Scheduling[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');

  const fetchData = useCallback(async () => {
    try {
      const studentResponse = await api.get('/api/students/me');
      setStudent(studentResponse.data);

      const today = toIsoDate();
      const scheduleResponse = await api.get('/api/schedulings/my', {
        params: { startDate: today },
      });

      setUpcoming(scheduleResponse.data.filter((s: Scheduling) => s.status === 'Scheduled'));
      setError('');
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao carregar dados'));
    } finally {
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga de dados: o estado só muda depois do await, com a resposta
    fetchData();
  }, [fetchData]);

  const retry = () => {
    setError('');
    fetchData();
  };

  if (isLoading) return <PageSkeleton stats={0} rows={3} label="Carregando início" />;
  if (error) return <ErrorMessage message={error} onRetry={retry} />;

  const isOverdue = student?.paymentStatus === 'Acesso com pendência';
  const used = student?.usedClassesThisWeek || 0;
  const remaining = student?.remainingClassesThisWeek || 0;
  const total = student?.weeklyFrequency || 0;
  const progress = total > 0 ? Math.min(100, Math.max(0, (used / total) * 100)) : 0;
  const firstName = (student?.name || user?.username || '').split(' ')[0];

  return (
    <div className="space-y-6">
      <PageHeader eyebrow="Início" title={`Olá, ${firstName}`} description="Acompanhe suas aulas e a situação da sua mensalidade." />

      {isOverdue && (
        <Alert
          tone="warning"
          title="Acesso com pendência"
          action={
            <Button size="sm" variant="secondary" onClick={() => navigate('/payments')}>
              Ver mensalidades
            </Button>
          }
        >
          Você possui mensalidades pendentes. Agendar, cancelar e transferir aulas ficam bloqueados até a regularização.
        </Alert>
      )}

      <div className="grid gap-6 lg:grid-cols-3">
        {/* Agendamentos do aluno: primeira informação após o login */}
        <Card padding="none" className="overflow-hidden lg:col-span-2">
          <div className="flex flex-col gap-4 px-5 pb-4 pt-5 sm:flex-row sm:items-center sm:justify-between sm:px-6 sm:pt-6">
            <div>
              <h2 className="text-heading text-text-primary">Meus agendamentos</h2>
              <p className="mt-1 text-body-sm text-text-secondary">
                {upcoming.length === 0
                  ? 'Você não tem aulas agendadas.'
                  : `${upcoming.length} aula(s) agendada(s) a partir de hoje.`}
              </p>
            </div>
            <div className="flex flex-wrap gap-3">
              {!isOverdue && (
                <Button size="sm" onClick={() => navigate('/schedule?agendar=1')}>
                  <CalendarPlus className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
                  Agendar aula
                </Button>
              )}
              <Button size="sm" variant="secondary" onClick={() => navigate('/schedule')}>
                Ver agenda
                <ArrowRight className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
              </Button>
            </div>
          </div>

          {upcoming.length === 0 ? (
            <div className="border-t border-border-subtle/70">
              <EmptyState icon={CalendarDays} title="Nenhum agendamento" message="Suas próximas aulas aparecem aqui." />
            </div>
          ) : (
            <div className="divide-y divide-border-subtle/70 border-t border-border-subtle/70">
              {upcoming.slice(0, MAX_ITEMS).map((scheduling) => (
                <ScheduleItem key={scheduling.id} scheduling={scheduling} />
              ))}
              {upcoming.length > MAX_ITEMS && (
                <button
                  type="button"
                  onClick={() => navigate('/schedule')}
                  className="flex w-full items-center justify-center gap-2 px-5 py-4 text-body-sm font-semibold text-text-link transition-colors hover:bg-surface-default/60"
                >
                  Ver todas as {upcoming.length} aulas
                  <ArrowRight className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
                </button>
              )}
            </div>
          )}
        </Card>
        <div className="space-y-6">
          {/* Situação */}
          <Card>
            <p className="text-body-sm font-medium text-text-secondary">Situação da conta</p>
            <div className="mt-3">
              <Badge label={student?.paymentStatus || 'Regular'} tone={isOverdue ? 'error' : 'success'} />
            </div>
          </Card>

          {/* Frequência semanal */}
          <Card>
            <div className="flex items-baseline justify-between gap-3">
              <p className="text-body-sm font-medium text-text-secondary">Aulas nesta semana</p>
              <p className="tabular text-body-sm text-text-secondary">
                <span className="font-display text-metric text-text-primary">{used}</span> / {total}
              </p>
            </div>
            <div
              className="mt-4 h-2 overflow-hidden rounded-pill bg-brand-ink/[0.07]"
              role="progressbar"
              aria-valuemin={0}
              aria-valuemax={total}
              aria-valuenow={used}
              aria-label="Aulas utilizadas na semana"
            >
              <div className="h-full rounded-pill bg-brand-teal transition-[width] duration-500 ease-calm" style={{ width: `${progress}%` }} />
            </div>
            <div className="mt-4 grid grid-cols-3 gap-2 text-center">
              {[
                ['Utilizadas', used],
                ['Restantes', remaining],
                ['Total', total],
              ].map(([label, value]) => (
                <div key={label} className="rounded-md bg-surface-default px-2 py-3">
                  <p className="tabular font-display text-heading text-text-primary">{value}</p>
                  <p className="mt-0.5 text-caption text-text-secondary">{label}</p>
                </div>
              ))}
            </div>
          </Card>
        </div>
      </div>
    </div>
  );
}
