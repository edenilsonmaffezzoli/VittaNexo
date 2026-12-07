import { useCallback, useEffect, useState } from 'react';
import { CalendarCheck, CalendarDays, CalendarX, CircleCheck } from 'lucide-react';
import { api, Scheduling, getErrorMessage } from '../services/api';
import { Button, Card, ConfirmDialog, EmptyState, ErrorMessage, PageHeader, PageSkeleton, StatCard, useToast } from '../components';
import { ScheduleItem } from '../components/ScheduleItem';
import { fieldClasses } from '../lib/fieldClasses';
import { formatCalendarDate, toIsoDate } from '../lib/format';

export default function AdminSchedule() {
  const toast = useToast();
  const [schedulings, setSchedulings] = useState<Scheduling[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');
  const [selectedDate, setSelectedDate] = useState(toIsoDate());
  const [toCancel, setToCancel] = useState<Scheduling | null>(null);
  const [isCancelling, setIsCancelling] = useState(false);

  const fetchData = useCallback(async () => {
    try {
      // Fetch schedulings for the selected date
      const schedulingsResponse = await api.get('/api/schedulings', {
        params: { startDate: selectedDate, endDate: selectedDate },
      });
      setSchedulings(schedulingsResponse.data);
      setError('');
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao carregar dados'));
    } finally {
      setIsLoading(false);
    }
  }, [selectedDate]);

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
        reason: 'Cancelado pelo administrador',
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
          <EmptyState icon={CalendarDays} title="Nenhum agendamento" message={`Nenhuma aula agendada para ${dateLabel}`} />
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
        message={toCancel ? `Tem certeza que deseja cancelar a aula de ${toCancel.studentName}?` : undefined}
        confirmLabel="Cancelar aula"
        tone="danger"
        loading={isCancelling}
        onConfirm={handleCancel}
        onCancel={() => setToCancel(null)}
      />
    </div>
  );
}
