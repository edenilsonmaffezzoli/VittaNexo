import { useEffect, useState } from 'react';
import clsx from 'clsx';
import { CalendarDays, Clock } from 'lucide-react';
import { api, DaySlot, getErrorMessage } from '../services/api';
import { Alert } from './Alert';
import { Button } from './Button';
import { Input } from './Input';
import { Modal } from './Modal';
import { Skeleton } from './Skeleton';
import { toIsoDate } from '../lib/format';
import { daySlotStatus, slotDuration, slotRange } from '../lib/slots';

interface ScheduleClassModalProps {
  open: boolean;
  studentId?: string;
  onClose: () => void;
  onScheduled: () => void;
}

/**
 * Agendamento de uma aula avulsa em um dos horários liberados do dia. As regras (frequência
 * semanal, lotação, bloqueio, acesso com pendência) são validadas pela API; a tela só mostra a resposta.
 */
export function ScheduleClassModal({ open, studentId, onClose, onScheduled }: ScheduleClassModalProps) {
  const [date, setDate] = useState(toIsoDate());
  const [slots, setSlots] = useState<DaySlot[]>([]);
  const [isLoadingSlots, setIsLoadingSlots] = useState(false);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [error, setError] = useState('');
  const [isSaving, setIsSaving] = useState(false);

  // Muda para recarregar os horários do mesmo dia (por exemplo, depois de uma recusa da API).
  const [reloadKey, setReloadKey] = useState(0);

  useEffect(() => {
    if (!(open && date)) return;
    let cancelled = false;
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga de dados ao abrir e ao trocar o dia
    setIsLoadingSlots(true);
    api
      .get<DaySlot[]>('/api/availableslots/day', { params: { date } })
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
    // Resposta de um dia anterior que chegue depois da troca de dia é descartada.
    return () => {
      cancelled = true;
    };
  }, [open, date, reloadKey]);

  // O formulário volta ao estado inicial ao fechar, para abrir sempre limpo.
  const reset = () => {
    setDate(toIsoDate());
    setSelectedId(null);
    setSlots([]);
    setError('');
  };

  const close = () => {
    reset();
    onClose();
  };

  const selected = slots.find((s) => s.id === selectedId) ?? null;

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!studentId) {
      setError('Aluno não identificado. Entre novamente.');
      return;
    }
    if (!selected) {
      setError('Escolha um dos horários liberados.');
      return;
    }
    setIsSaving(true);
    setError('');
    try {
      await api.post('/api/schedulings', {
        studentId,
        scheduledDate: date,
        startTime: selected.startTime,
        durationInMinutes: slotDuration(selected),
      });
      reset();
      onScheduled();
    } catch (err) {
      setError(getErrorMessage(err, 'Não foi possível agendar a aula.'));
      setReloadKey((k) => k + 1);
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <Modal
      open={open}
      onClose={isSaving ? () => undefined : close}
      title="Agendar aula"
      description="Escolha o dia e um dos horários liberados."
      size="sm"
      footer={
        <>
          <Button variant="secondary" onClick={close} disabled={isSaving}>
            Cancelar
          </Button>
          <Button type="submit" form="agendar-aula" loading={isSaving} disabled={!selected}>
            Agendar
          </Button>
        </>
      }
    >
      <form id="agendar-aula" onSubmit={handleSubmit} className="space-y-4" noValidate>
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

        <fieldset>
          <legend className="mb-1.5 block text-body-sm font-medium text-text-primary">Horário</legend>
          {isLoadingSlots ? (
            <div className="grid grid-cols-2 gap-2" aria-label="Carregando horários">
              <Skeleton className="h-16" />
              <Skeleton className="h-16" />
            </div>
          ) : slots.length === 0 ? (
            <p className="rounded-md border border-dashed border-border-subtle px-4 py-3 text-body-sm text-text-secondary">
              Nenhum horário liberado neste dia. Escolha outra data.
            </p>
          ) : (
            <div className="grid grid-cols-2 gap-2">
              {slots.map((slot) => {
                const active = slot.id === selectedId;
                return (
                  <label
                    key={slot.id}
                    className={clsx(
                      'flex flex-col gap-0.5 rounded-md border px-3 py-2.5 transition-colors',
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
                      <Clock className="h-4 w-4 text-text-secondary" strokeWidth={1.75} aria-hidden="true" />
                      {slotRange(slot)}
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

        {error && <Alert tone="error">{error}</Alert>}
      </form>
    </Modal>
  );
}
