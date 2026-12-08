import type { Scheduling } from '../services/api';
import { Button } from './Button';
import { formatCalendarDate, formatTime } from '../lib/format';

interface CancelSchedulingButtonProps {
  scheduling: Scheduling;
  loading: boolean;
  onCancel: (scheduling: Scheduling) => void;
}

/** Botão de cancelamento com um clique do aluno (Início e Minha agenda). */
export function CancelSchedulingButton({ scheduling, loading, onCancel }: CancelSchedulingButtonProps) {
  const label = `Cancelar aula de ${scheduling.activityName} em ${formatCalendarDate(scheduling.scheduledDate)} às ${formatTime(scheduling.startTime)}`;

  return (
    <Button variant="danger" size="sm" loading={loading} aria-label={label} onClick={() => onCancel(scheduling)}>
      Cancelar
    </Button>
  );
}
