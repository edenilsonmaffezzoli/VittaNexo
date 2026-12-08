import { useCallback, useState } from 'react';
import { api, CancelSchedulingRequest, Scheduling, getErrorMessage } from '../services/api';
import { formatDateLong, formatTime, parseCalendarDate } from '../lib/format';

/** Motivo gravado quando o próprio aluno cancela pelo botão da lista. */
export const STUDENT_CANCEL_REASON = 'Cancelado pelo aluno';

export interface CancelFeedback {
  tone: 'success' | 'error';
  message: string;
}

/** Aula agendada que ainda não começou (só essas podem ser canceladas pelo aluno). */
export function isCancellable(scheduling: Scheduling, now: Date = new Date()): boolean {
  if (scheduling.status !== 'Scheduled') return false;
  const start = parseCalendarDate(scheduling.scheduledDate);
  const [h, m] = scheduling.startTime.split(':').map(Number);
  start.setHours(h || 0, m || 0, 0, 0);
  return start.getTime() > now.getTime();
}

/** Rótulo do botão "Cancelar" para o leitor de tela. */
export const cancelAccessibilityLabel = (s: Scheduling) =>
  `Cancelar aula de ${s.activityName} em ${formatDateLong(s.scheduledDate)} às ${formatTime(s.startTime)}`;

/** Altura mínima do botão "Cancelar" das listas (área de toque de 44 px). */
export const CANCEL_BUTTON_HEIGHT = 44;

/**
 * Cancelamento em um toque (perfil Aluno): chama POST /api/schedulings/cancel e guarda a mensagem
 * de retorno para a tela mostrar. `onCancelled` recarrega os dados da tela depois do sucesso.
 */
export function useCancelScheduling(onCancelled?: () => void | Promise<void>) {
  const [cancellingId, setCancellingId] = useState<string | null>(null);
  const [feedback, setFeedback] = useState<CancelFeedback | null>(null);

  const cancel = useCallback(
    async (scheduling: Scheduling) => {
      setCancellingId(scheduling.id);
      setFeedback(null);
      try {
        const body: CancelSchedulingRequest = { schedulingId: scheduling.id, reason: STUDENT_CANCEL_REASON };
        await api.post('/api/schedulings/cancel', body);
        setFeedback({ tone: 'success', message: 'Aula cancelada.' });
        await onCancelled?.();
      } catch (err) {
        setFeedback({ tone: 'error', message: getErrorMessage(err, 'Não foi possível cancelar a aula.') });
      } finally {
        setCancellingId(null);
      }
    },
    [onCancelled]
  );

  const clearFeedback = useCallback(() => setFeedback(null), []);

  return { cancel, cancellingId, feedback, clearFeedback };
}
