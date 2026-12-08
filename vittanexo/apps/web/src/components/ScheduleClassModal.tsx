import { useEffect, useState } from 'react';
import clsx from 'clsx';
import { CalendarDays, Clock, UserRound } from 'lucide-react';
import { api, CreateSchedulingRequest, DaySlot, getErrorMessage } from '../services/api';
import { fetchMyActivities, MyActivity, NO_ENROLLMENT_MESSAGE, weeklyUsageLabel } from '../services/activities';
import { Alert } from './Alert';
import { Button } from './Button';
import { Input } from './Input';
import { Modal } from './Modal';
import { Skeleton } from './Skeleton';
import { toIsoDate } from '../lib/format';
import { daySlotStatus, isSameWeek, slotDuration, slotRange } from '../lib/slots';

interface ScheduleClassModalProps {
  open: boolean;
  studentId?: string;
  onClose: () => void;
  onScheduled: () => void;
}

const aulas = (n: number) => (n === 1 ? '1 aula' : `${n} aulas`);

/**
 * Agendamento de uma aula avulsa: primeiro a Atividade (Requisito 7.10), depois o dia e um dos
 * horários liberados dessa Atividade. As regras (Matrícula, limite semanal, lotação, bloqueio,
 * acesso com pendência) são validadas pela API; a tela só mostra a resposta.
 */
export function ScheduleClassModal({ open, studentId, onClose, onScheduled }: ScheduleClassModalProps) {
  // null enquanto carrega as Atividades com Matrícula.
  const [activities, setActivities] = useState<MyActivity[] | null>(null);
  const [activitiesError, setActivitiesError] = useState('');
  const [activityId, setActivityId] = useState<string | null>(null);
  const [date, setDate] = useState(toIsoDate());
  const [slots, setSlots] = useState<DaySlot[]>([]);
  const [isLoadingSlots, setIsLoadingSlots] = useState(false);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [error, setError] = useState('');
  const [isSaving, setIsSaving] = useState(false);

  // Mudam para recarregar as Atividades e os horários (por exemplo, depois de uma recusa da API).
  const [activitiesKey, setActivitiesKey] = useState(0);
  const [reloadKey, setReloadKey] = useState(0);

  useEffect(() => {
    if (!open) return;
    let cancelled = false;
    fetchMyActivities()
      .then((list) => {
        if (cancelled) return;
        setActivities(list);
        setActivitiesError('');
        // Mantém a escolha atual; com uma Atividade só, ela já vem escolhida.
        setActivityId((current) =>
          current && list.some((a) => a.activityId === current) ? current : list.length === 1 ? list[0].activityId : null,
        );
      })
      .catch((err) => {
        if (!cancelled) setActivitiesError(getErrorMessage(err, 'Não foi possível carregar as suas atividades.'));
      });
    return () => {
      cancelled = true;
    };
  }, [open, activitiesKey]);

  useEffect(() => {
    if (!(open && activityId && date)) return;
    let cancelled = false;
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga de dados ao escolher a Atividade e ao trocar o dia
    setIsLoadingSlots(true);
    api
      .get<DaySlot[]>('/api/availableslots/day', { params: { date, activityId } })
      .then((response) => {
        if (!cancelled) setSlots(response.data);
      })
      .catch((err) => {
        if (cancelled) return;
        setSlots([]);
        setError(getErrorMessage(err, 'Não foi possível carregar os horários do dia.'));
      })
      .finally(() => {
        if (!cancelled) setIsLoadingSlots(false);
      });
    // Resposta de um dia ou Atividade anterior que chegue depois da troca é descartada.
    return () => {
      cancelled = true;
    };
  }, [open, activityId, date, reloadKey]);

  // O formulário volta ao estado inicial ao fechar, para abrir sempre limpo.
  const reset = () => {
    setActivities(null);
    setActivitiesError('');
    setActivityId(null);
    setDate(toIsoDate());
    setSelectedId(null);
    setSlots([]);
    setError('');
  };

  const close = () => {
    reset();
    onClose();
  };

  const chooseActivity = (id: string) => {
    if (id === activityId) return;
    setActivityId(id);
    setSelectedId(null);
    setSlots([]);
    setError('');
  };

  const activity = activities?.find((a) => a.activityId === activityId) ?? null;
  const selected = slots.find((s) => s.id === selectedId) ?? null;
  // O uso vem da Semana atual; em outra Semana o limite volta a valer inteiro (Requisito 7.5).
  const limitReached = !!activity && activity.remainingThisWeek <= 0 && isSameWeek(date, toIsoDate());
  const noEnrollment = activities !== null && activities.length === 0;

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!studentId) {
      setError('Aluno não identificado. Entre novamente.');
      return;
    }
    if (!activity) {
      setError('Escolha a atividade.');
      return;
    }
    if (!selected) {
      setError('Escolha um dos horários liberados.');
      return;
    }
    setIsSaving(true);
    setError('');
    try {
      const request: CreateSchedulingRequest = {
        studentId,
        activityId: activity.activityId,
        scheduledDate: date,
        startTime: selected.startTime,
        durationInMinutes: slotDuration(selected),
      };
      await api.post('/api/schedulings', request);
      reset();
      onScheduled();
    } catch (err) {
      setError(getErrorMessage(err, 'Não foi possível agendar a aula.'));
      setReloadKey((k) => k + 1);
      setActivitiesKey((k) => k + 1);
    } finally {
      setIsSaving(false);
    }
  };

  const onlyClose = noEnrollment || (activities === null && !!activitiesError);

  return (
    <Modal
      open={open}
      onClose={isSaving ? () => undefined : close}
      title="Agendar aula"
      description={onlyClose ? undefined : 'Escolha a atividade, o dia e um dos horários liberados.'}
      size="sm"
      footer={
        onlyClose ? (
          <Button variant="secondary" onClick={close}>
            Fechar
          </Button>
        ) : (
          <>
            <Button variant="secondary" onClick={close} disabled={isSaving}>
              Cancelar
            </Button>
            <Button type="submit" form="agendar-aula" loading={isSaving} disabled={!selected || limitReached}>
              Agendar
            </Button>
          </>
        )
      }
    >
      {activities === null ? (
        activitiesError ? (
          <Alert
            tone="error"
            action={
              <Button size="sm" variant="secondary" onClick={() => setActivitiesKey((k) => k + 1)}>
                Tentar novamente
              </Button>
            }
          >
            {activitiesError}
          </Alert>
        ) : (
          <div className="space-y-2" aria-label="Carregando atividades">
            <Skeleton className="h-4 w-24" />
            <div className="grid gap-2 sm:grid-cols-2">
              <Skeleton className="h-[72px]" />
              <Skeleton className="h-[72px]" />
            </div>
          </div>
        )
      ) : noEnrollment ? (
        <Alert tone="info">{NO_ENROLLMENT_MESSAGE}</Alert>
      ) : (
        <form id="agendar-aula" onSubmit={handleSubmit} className="space-y-4" noValidate>
          <fieldset>
            <legend className="mb-1.5 block text-body-sm font-medium text-text-primary">Atividade</legend>
            <div className="grid gap-2 sm:grid-cols-2">
              {activities.map((a) => {
                const active = a.activityId === activityId;
                const full = a.remainingThisWeek <= 0;
                return (
                  <label
                    key={a.activityId}
                    className={clsx(
                      'flex min-w-0 cursor-pointer flex-col gap-0.5 rounded-md border px-3 py-2.5 transition-colors hover:border-brand-teal has-[:focus-visible]:ring-2 has-[:focus-visible]:ring-brand-teal',
                      active ? 'border-brand-teal bg-brand-mint/40 ring-1 ring-brand-teal' : 'border-border-subtle bg-white',
                    )}
                  >
                    <input
                      type="radio"
                      name="atividade"
                      value={a.activityId}
                      checked={active}
                      onChange={() => chooseActivity(a.activityId)}
                      className="sr-only"
                    />
                    <span className="truncate font-semibold text-text-primary">{a.activityName}</span>
                    <span className="tabular text-caption text-text-secondary">{weeklyUsageLabel(a)}</span>
                    <span className={clsx('text-caption font-medium', full ? 'text-state-warning' : 'text-state-success')}>
                      {full ? 'Limite da semana atingido' : `${a.remainingThisWeek} restante${a.remainingThisWeek === 1 ? '' : 's'}`}
                    </span>
                  </label>
                );
              })}
            </div>
          </fieldset>

          {!activity ? (
            <p className="rounded-md border border-dashed border-border-subtle px-4 py-3 text-body-sm text-text-secondary">
              Escolha a atividade para ver os dias e horários.
            </p>
          ) : (
            <>
              <Input
                label="Data"
                type="date"
                value={date}
                min={toIsoDate()}
                onChange={(e) => {
                  setDate(e.target.value);
                  setSelectedId(null);
                  setError('');
                }}
                leading={<CalendarDays className="h-[18px] w-[18px]" strokeWidth={1.75} />}
                required
              />

              {limitReached && (
                <Alert tone="warning">
                  Você já usou {aulas(activity.weeklyFrequency)} de {activity.activityName} desta semana. Escolha uma data a partir
                  da próxima segunda-feira.
                </Alert>
              )}

              <fieldset>
                <legend className="mb-1.5 block text-body-sm font-medium text-text-primary">Horário</legend>
                {isLoadingSlots ? (
                  <div className="grid grid-cols-2 gap-2" aria-label="Carregando horários">
                    <Skeleton className="h-[84px]" />
                    <Skeleton className="h-[84px]" />
                  </div>
                ) : slots.length === 0 ? (
                  <p className="rounded-md border border-dashed border-border-subtle px-4 py-3 text-body-sm text-text-secondary">
                    Nenhum horário de {activity.activityName} liberado neste dia. Escolha outra data.
                  </p>
                ) : (
                  <div className="grid grid-cols-2 gap-2">
                    {slots.map((slot) => {
                      const active = slot.id === selectedId;
                      return (
                        <label
                          key={slot.id}
                          className={clsx(
                            'flex min-w-0 flex-col gap-0.5 rounded-md border px-3 py-2.5 transition-colors has-[:focus-visible]:ring-2 has-[:focus-visible]:ring-brand-teal',
                            slot.available ? 'cursor-pointer hover:border-brand-teal' : 'cursor-not-allowed opacity-55',
                            active ? 'border-brand-teal bg-brand-mint/40 ring-1 ring-brand-teal' : 'border-border-subtle bg-white',
                          )}
                        >
                          <input
                            type="radio"
                            name="horario"
                            value={slot.id}
                            checked={active}
                            disabled={!slot.available}
                            onChange={() => {
                              setSelectedId(slot.id);
                              setError('');
                            }}
                            className="sr-only"
                          />
                          <span className="tabular flex items-center gap-1.5 font-semibold text-text-primary">
                            <Clock className="h-4 w-4 shrink-0 text-text-secondary" strokeWidth={1.75} aria-hidden="true" />
                            {slotRange(slot)}
                          </span>
                          <span className="flex min-w-0 items-center gap-1.5 text-caption text-text-secondary">
                            <UserRound className="h-3.5 w-3.5 shrink-0" strokeWidth={1.75} aria-hidden="true" />
                            <span className="sr-only">Responsável: </span>
                            <span className="truncate">{slot.professionalName ?? 'A definir'}</span>
                          </span>
                          <span className={clsx('text-caption', slot.available ? 'text-state-success' : 'text-text-secondary')}>
                            {daySlotStatus(slot)}
                          </span>
                        </label>
                      );
                    })}
                  </div>
                )}
              </fieldset>
            </>
          )}

          {error && <Alert tone="error">{error}</Alert>}
        </form>
      )}
    </Modal>
  );
}
