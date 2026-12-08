import { useCallback, useEffect, useState } from 'react';
import { useSearchParams } from 'react-router';
import { CalendarDays, CalendarPlus, History } from 'lucide-react';
import { useAuth } from '../contexts/AuthContext';
import { api, Scheduling, getErrorMessage } from '../services/api';
import {
  Button,
  CancelSchedulingButton,
  Card,
  EmptyState,
  ErrorMessage,
  PageHeader,
  PageSkeleton,
  ScheduleClassModal,
  SegmentedControl,
  useToast,
} from '../components';
import { ScheduleItem } from '../components/ScheduleItem';
import { toIsoDate } from '../lib/format';
import { canStudentCancel, useCancelScheduling } from '../hooks/useCancelScheduling';

type Tab = 'upcoming' | 'past';

export default function Schedule() {
  const toast = useToast();
  const { user } = useAuth();
  const [searchParams, setSearchParams] = useSearchParams();
  const [schedulings, setSchedulings] = useState<Scheduling[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');
  const [activeTab, setActiveTab] = useState<Tab>('upcoming');
  const [showSchedule, setShowSchedule] = useState(searchParams.get('agendar') === '1');

  const fetchSchedulings = useCallback(async () => {
    try {
      const today = toIsoDate();

      const response = await api.get('/api/schedulings/my', {
        params: { startDate: activeTab === 'upcoming' ? today : undefined },
      });
      setSchedulings(response.data);
      setError('');
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao carregar agendamentos'));
    } finally {
      setIsLoading(false);
    }
  }, [activeTab]);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga de dados: o estado só muda depois do await, com a resposta
    fetchSchedulings();
  }, [fetchSchedulings]);

  const retry = () => {
    setError('');
    fetchSchedulings();
  };

  const closeSchedule = () => {
    setShowSchedule(false);
    if (searchParams.has('agendar')) setSearchParams({}, { replace: true });
  };

  const handleScheduled = () => {
    closeSchedule();
    toast.success('Aula agendada.');
    setActiveTab('upcoming');
    fetchSchedulings();
  };

  // Cancelamento com um clique (sem confirmação); recarrega a lista em seguida.
  const { cancel, isCancelling } = useCancelScheduling(fetchSchedulings);

  const filteredSchedulings =
    activeTab === 'upcoming' ? schedulings.filter((s) => s.status === 'Scheduled') : schedulings.filter((s) => s.status !== 'Scheduled');

  return (
    <div className="space-y-6">
      <PageHeader
        eyebrow="Agenda"
        title="Minha agenda"
        description="Suas aulas agendadas e o histórico."
        actions={
          <Button onClick={() => setShowSchedule(true)}>
            <CalendarPlus className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
            Agendar aula
          </Button>
        }
      />

      <SegmentedControl
        label="Período"
        value={activeTab}
        onChange={setActiveTab}
        options={[
          { value: 'upcoming', label: 'Próximas' },
          { value: 'past', label: 'Histórico' },
        ]}
      />

      {isLoading ? (
        <PageSkeleton stats={0} rows={3} label="Carregando agenda" />
      ) : error ? (
        <ErrorMessage message={error} onRetry={retry} />
      ) : filteredSchedulings.length === 0 ? (
        <Card>
          <EmptyState
            icon={activeTab === 'upcoming' ? CalendarDays : History}
            title="Nenhum agendamento"
            message={activeTab === 'upcoming' ? 'Você não tem aulas agendadas' : 'Nenhum histórico de aulas'}
            actionLabel={activeTab === 'upcoming' ? 'Agendar aula' : undefined}
            onAction={activeTab === 'upcoming' ? () => setShowSchedule(true) : undefined}
          />
        </Card>
      ) : (
        <Card padding="none" className="divide-y divide-border-subtle/70 overflow-hidden">
          {filteredSchedulings.map((scheduling) => (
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
        </Card>
      )}

      <ScheduleClassModal open={showSchedule} studentId={user?.studentId} onClose={closeSchedule} onScheduled={handleScheduled} />
    </div>
  );
}
