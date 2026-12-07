import { useState } from 'react';
import { CalendarDays, Clock } from 'lucide-react';
import { api, getErrorMessage } from '../services/api';
import { Alert } from './Alert';
import { Button } from './Button';
import { Input } from './Input';
import { Modal } from './Modal';
import { toIsoDate } from '../lib/format';

// Duração padrão do endpoint POST /api/schedulings (CreateSchedulingRequest.DurationInMinutes).
const DURATION_MINUTES = 60;

interface ScheduleClassModalProps {
  open: boolean;
  studentId?: string;
  onClose: () => void;
  onScheduled: () => void;
}

/**
 * Agendamento de uma aula avulsa. As regras (frequência semanal, conflito, bloqueio,
 * acesso com pendência) são validadas pela API; a tela só mostra a resposta.
 */
export function ScheduleClassModal({ open, studentId, onClose, onScheduled }: ScheduleClassModalProps) {
  const [date, setDate] = useState(toIsoDate());
  const [time, setTime] = useState('');
  const [error, setError] = useState('');
  const [isSaving, setIsSaving] = useState(false);

  // O formulário volta ao estado inicial ao fechar, para abrir sempre limpo.
  const reset = () => {
    setDate(toIsoDate());
    setTime('');
    setError('');
  };

  const close = () => {
    reset();
    onClose();
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!studentId) {
      setError('Aluno não identificado. Entre novamente.');
      return;
    }
    if (!date || !time) {
      setError('Informe a data e o horário da aula.');
      return;
    }
    setIsSaving(true);
    setError('');
    try {
      await api.post('/api/schedulings', {
        studentId,
        scheduledDate: date,
        startTime: `${time}:00`,
        durationInMinutes: DURATION_MINUTES,
      });
      reset();
      onScheduled();
    } catch (err) {
      setError(getErrorMessage(err, 'Não foi possível agendar a aula.'));
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <Modal
      open={open}
      onClose={isSaving ? () => undefined : close}
      title="Agendar aula"
      description={`Escolha o dia e o horário de início. A aula dura ${DURATION_MINUTES} minutos.`}
      size="sm"
      footer={
        <>
          <Button variant="secondary" onClick={close} disabled={isSaving}>
            Cancelar
          </Button>
          <Button type="submit" form="agendar-aula" loading={isSaving}>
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
            setError('');
          }}
          leading={<CalendarDays className="h-[18px] w-[18px]" strokeWidth={1.75} />}
          required
        />
        <Input
          label="Horário de início"
          type="time"
          value={time}
          step={900}
          onChange={(e) => {
            setTime(e.target.value);
            setError('');
          }}
          leading={<Clock className="h-[18px] w-[18px]" strokeWidth={1.75} />}
          required
        />
        {error && <Alert tone="error">{error}</Alert>}
      </form>
    </Modal>
  );
}
