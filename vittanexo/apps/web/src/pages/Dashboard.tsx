import { useCallback, useEffect, useState } from 'react';
import { useNavigate } from 'react-router';
import { ArrowRight, CalendarDays, CalendarPlus } from 'lucide-react';
import { useAuth } from '../contexts/AuthContext';
import { api, Student, Scheduling, getErrorMessage } from '../services/api';
import { fetchMyActivities, MyActivity, NO_ENROLLMENT_MESSAGE, weeklyUsageLabel } from '../services/activities';
import { Alert, Badge, Button, CancelSchedulingButton, Card, EmptyState, ErrorMessage, PageHeader, PageSkeleton } from '../components';
import { ScheduleItem } from '../components/ScheduleItem';
import { toIsoDate } from '../lib/format';
import { canStudentCancel, useCancelScheduling } from '../hooks/useCancelScheduling';

// Quantidade de aulas listadas no Início. A lista completa fica em Minha agenda.
const MAX_ITEMS = 5;

export default function Dashboard() {
  const navigate = useNavigate();
  const { user } = useAuth();

  const [student, setStudent] = useState<Student | null>(null);
  const [upcoming, setUpcoming] = useState<Scheduling[]>([]);
  const [activities, setActivities] = useState<MyActivity[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');

  const fetchData = useCallback(async () => {
    try {
      const [studentResponse, scheduleResponse, myActivities] = await Promise.all([
        api.get<Student>('/api/students/me'),
        api.get<Scheduling[]>('/api/schedulings/my', { params: { startDate: toIsoDate() } }),
        fetchMyActivities(),
      ]);

      setStudent(studentResponse.data);
      setUpcoming(scheduleResponse.data.filter((s) => s.status === 'Scheduled'));
      setActivities(myActivities);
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

  // Cancelamento com um clique; recarrega a lista e o uso da semana por Matrícula.
  const { cancel, isCancelling } = useCancelScheduling(fetchData);

  const retry = () => {
    setError('');
    fetchData();
  };

  if (isLoading) return <PageSkeleton stats={0} rows={3} label="Carregando início" />;
  if (error) return <ErrorMessage message={error} onRetry={retry} />;

  const isOverdue = student?.paymentStatus === 'Acesso com pendência';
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
                <ScheduleItem
                  key={scheduling.id}
                  scheduling={scheduling}
                  actions={
                    canStudentCancel(scheduling) && (
                      <CancelSchedulingButton scheduling={scheduling} loading={isCancelling(scheduling.id)} onCancel={cancel} />
                    )
                  }
                />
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

          {/* Uso da semana por Matrícula (Requisito 9.5) */}
          {activities.length === 0 ? (
            <Card>
              <p className="text-body-sm font-medium text-text-secondary">Aulas nesta semana</p>
              <Alert tone="info" className="mt-3">
                {NO_ENROLLMENT_MESSAGE}
              </Alert>
            </Card>
          ) : (
            activities.map((activity) => <WeeklyUsageCard key={activity.activityId} activity={activity} />)
          )}
        </div>
      </div>
    </div>
  );
}

/** Cartão de uma Matrícula: aulas usadas e restantes na Semana atual. */
function WeeklyUsageCard({ activity }: { activity: MyActivity }) {
  const used = activity.usedThisWeek;
  const total = activity.weeklyFrequency;
  const remaining = activity.remainingThisWeek;
  const progress = total > 0 ? Math.min(100, Math.max(0, (used / total) * 100)) : 0;
  const full = remaining <= 0;

  return (
    <Card>
      <div className="flex items-baseline justify-between gap-3">
        <div className="min-w-0">
          <h3 className="truncate text-body font-semibold text-text-primary">{activity.activityName}</h3>
          <p className="mt-0.5 text-caption text-text-secondary">Aulas nesta semana</p>
        </div>
        <p className="tabular shrink-0 text-body-sm text-text-secondary">
          <span className="font-display text-metric text-text-primary">{used}</span> / {total}
        </p>
      </div>
      <div
        className="mt-4 h-2 overflow-hidden rounded-pill bg-brand-ink/[0.07]"
        role="progressbar"
        aria-valuemin={0}
        aria-valuemax={total}
        aria-valuenow={used}
        aria-label={`${activity.activityName}: ${weeklyUsageLabel(activity)}`}
      >
        <div
          className={`h-full rounded-pill transition-[width] duration-500 ease-calm ${full ? 'bg-state-warning' : 'bg-brand-teal'}`}
          style={{ width: `${progress}%` }}
        />
      </div>
      <p className={`mt-3 text-body-sm font-medium ${full ? 'text-state-warning' : 'text-text-secondary'}`}>
        {full ? 'Limite da semana atingido' : remaining === 1 ? '1 aula restante' : `${remaining} aulas restantes`}
      </p>
    </Card>
  );
}
