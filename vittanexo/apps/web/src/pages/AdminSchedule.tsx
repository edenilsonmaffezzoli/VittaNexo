import { useCallback, useEffect, useRef, useState } from 'react';
import { CalendarCheck, CalendarDays, CalendarX, CircleCheck } from 'lucide-react';
import { api, Scheduling, getErrorMessage } from '../services/api';
import { Activity, fetchActivities, fetchProfessionals, Professional } from '../services/activities';
import { Button, Card, ConfirmDialog, EmptyState, ErrorMessage, PageHeader, PageSkeleton, Select, StatCard, useToast } from '../components';
import { ScheduleItem } from '../components/ScheduleItem';
import { fieldClasses } from '../lib/fieldClasses';
import { formatCalendarDate, toIsoDate } from '../lib/format';

export default function AdminSchedule() {
  const toast = useToast();
  const [schedulings, setSchedulings] = useState<Scheduling[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');
  const [selectedDate, setSelectedDate] = useState(toIsoDate());
  // Filtros da agenda geral (Requisito 9.4). Vazio: todas as Atividades e todos os Profissionais.
  const [activityId, setActivityId] = useState('');
  const [professionalId, setProfessionalId] = useState('');
  const [activities, setActivities] = useState<Activity[]>([]);
  const [professionals, setProfessionals] = useState<Professional[]>([]);
  const [toCancel, setToCancel] = useState<Scheduling | null>(null);
  const [isCancelling, setIsCancelling] = useState(false);

  // Opções dos filtros, inclusive inativas: aulas já marcadas nelas continuam na agenda.
  useEffect(() => {
    let cancelled = false;
    Promise.all([fetchActivities(), fetchProfessionals()])
      .then(([activityList, professionalList]) => {
        if (cancelled) return;
        setActivities(activityList);
        setProfessionals(professionalList);
      })
      .catch(() => {
        // Sem as opções, a agenda continua funcionando sem filtro.
      });
    return () => {
      cancelled = true;
    };
  }, []);

  // Só a resposta do pedido mais recente vale: trocar data ou filtro rápido não mostra uma lista antiga.
  const requestRef = useRef(0);

  const fetchData = useCallback(async () => {
    const request = ++requestRef.current;
    try {
      const schedulingsResponse = await api.get<Scheduling[]>('/api/schedulings', {
        params: {
          startDate: selectedDate,
          endDate: selectedDate,
          activityId: activityId || undefined,
          professionalId: professionalId || undefined,
        },
      });
      if (request !== requestRef.current) return;
      setSchedulings(schedulingsResponse.data);
      setError('');
    } catch (err) {
      if (request !== requestRef.current) return;
      setError(getErrorMessage(err, 'Erro ao carregar dados'));
    } finally {
      if (request === requestRef.current) setIsLoading(false);
    }
  }, [selectedDate, activityId, professionalId]);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga de dados: o estado só muda depois do await, com a resposta
    fetchData();
  }, [fetchData]);

  const retry = () => {
    setError('');
    fetchData();
  };

  const handleCancel = async () => {
    if (!toCancel) return;
    setIsCancelling(true);
    try {
      await api.post('/api/schedulings/cancel', {
        schedulingId: toCancel.id,
        reason: 'Cancelado pelo estúdio',
      });
      toast.success('Aula cancelada.');
      setToCancel(null);
      fetchData();
    } catch (err) {
      toast.error(getErrorMessage(err, 'Erro ao cancelar'));
    } finally {
      setIsCancelling(false);
    }
  };

  const dateLabel = formatCalendarDate(selectedDate);
  const count = (status: string) => schedulings.filter((s) => s.status === status).length;
  const filtered = !!(activityId || professionalId);

  return (
    <div className="space-y-6">
      <PageHeader
        eyebrow="Agenda"
        title="Agenda geral"
        description="Todas as aulas de todos os alunos no dia selecionado."
        actions={
          <div className="flex items-center gap-3">
            <label htmlFor="agenda-data" className="text-body-sm font-medium text-text-secondary">
              Data
            </label>
            <input
              id="agenda-data"
              type="date"
              value={selectedDate}
              onChange={(e) => setSelectedDate(e.target.value)}
              className={`${fieldClasses(false)} w-auto`}
            />
          </div>
        }
      />

      <section aria-label="Filtros" className="grid gap-4 sm:grid-cols-2 lg:max-w-2xl">
        <Select label="Atividade" value={activityId} onChange={(e) => setActivityId(e.target.value)}>
          <option value="">Todas</option>
          {activities.map((a) => (
            <option key={a.id} value={a.id}>
              {a.isActive ? a.name : `${a.name} (inativa)`}
            </option>
          ))}
        </Select>
        <Select label="Profissional" value={professionalId} onChange={(e) => setProfessionalId(e.target.value)}>
          <option value="">Todos</option>
          {professionals.map((p) => (
            <option key={p.id} value={p.id}>
              {p.isActive ? p.name : `${p.name} (inativo)`}
            </option>
          ))}
        </Select>
      </section>

      {!isLoading && !error && (
        <section aria-label="Resumo do dia" className="grid gap-4 sm:grid-cols-3">
          <StatCard label="Agendadas" value={count('Scheduled')} icon={CalendarCheck} tone="info" />
          <StatCard label="Concluídas" value={count('Completed')} icon={CircleCheck} tone="success" />
          <StatCard label="Canceladas" value={count('Cancelled')} icon={CalendarX} tone="error" />
        </section>
      )}

      {isLoading ? (
        <PageSkeleton stats={0} rows={4} label="Carregando agenda" />
      ) : error ? (
        <ErrorMessage message={error} onRetry={retry} />
      ) : schedulings.length === 0 ? (
        <Card>
          <EmptyState
            icon={CalendarDays}
            title="Nenhum agendamento"
            message={filtered ? `Nenhuma aula com estes filtros em ${dateLabel}` : `Nenhuma aula agendada para ${dateLabel}`}
            actionLabel={filtered ? 'Limpar filtros' : undefined}
            onAction={
              filtered
                ? () => {
                    setActivityId('');
                    setProfessionalId('');
                  }
                : undefined
            }
          />
        </Card>
      ) : (
        <Card padding="none" className="overflow-hidden">
          <div className="flex items-center justify-between border-b border-border-subtle/70 px-5 py-4">
            <h2 className="text-body font-semibold text-text-primary">Aulas do dia</h2>
            <span className="tabular text-body-sm text-text-secondary">{schedulings.length} no total</span>
          </div>
          <div className="divide-y divide-border-subtle/70">
            {schedulings.map((scheduling) => (
              <ScheduleItem
                key={scheduling.id}
                scheduling={scheduling}
                showStudent
                showDate={false}
                actions={
                  scheduling.status === 'Scheduled' && (
                    <Button variant="tertiary" size="sm" onClick={() => setToCancel(scheduling)}>
                      Cancelar
                    </Button>
                  )
                }
              />
            ))}
          </div>
        </Card>
      )}

      <ConfirmDialog
        open={!!toCancel}
        title="Cancelar esta aula?"
        message={
          toCancel ? `Tem certeza que deseja cancelar a aula de ${toCancel.activityName} de ${toCancel.studentName}?` : undefined
        }
        confirmLabel="Cancelar aula"
        tone="danger"
        loading={isCancelling}
        onConfirm={handleCancel}
        onCancel={() => setToCancel(null)}
      />
    </div>
  );
}
