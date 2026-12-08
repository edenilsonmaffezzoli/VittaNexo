import { useCallback, useRef, useState } from 'react';
import { api, getErrorMessage, Scheduling } from '../services/api';
import { useToast } from '../components';
import { parseCalendarDate } from '../lib/format';

/** Início da aula no fuso local (data de calendário + hora de início). */
function startsAt(scheduling: Scheduling): Date {
  const date = parseCalendarDate(scheduling.scheduledDate);
  const [h, m] = scheduling.startTime.split(':').map(Number);
  date.setHours(h || 0, m || 0, 0, 0);
  return date;
}

/** O aluno só cancela aulas agendadas que ainda não começaram. */
export function canStudentCancel(scheduling: Scheduling, now: Date = new Date()): boolean {
  return scheduling.status === 'Scheduled' && startsAt(scheduling) > now;
}

/**
 * Cancelamento com um clique pelo aluno (sem confirmação). Mostra o aviso de sucesso ou a
 * mensagem da API e chama `onCancelled` para recarregar a tela. Enquanto a requisição de uma
 * aula estiver em andamento, `isCancelling(id)` devolve true e novos cliques nela são ignorados.
 */
export function useCancelScheduling(onCancelled: () => unknown) {
  const toast = useToast();
  const pending = useRef(new Set<string>());
  const [cancellingIds, setCancellingIds] = useState<ReadonlySet<string>>(() => new Set());

  const setPending = useCallback((id: string, running: boolean) => {
    if (running) pending.current.add(id);
    else pending.current.delete(id);
    setCancellingIds(new Set(pending.current));
  }, []);

  const cancel = useCallback(
    async (scheduling: Scheduling) => {
      if (pending.current.has(scheduling.id)) return;
      setPending(scheduling.id, true);
      try {
        await api.post('/api/schedulings/cancel', {
          schedulingId: scheduling.id,
          reason: 'Cancelado pelo aluno',
        });
        toast.success('Aula cancelada.');
        // Mantém o botão desabilitado até a lista recarregar, para não cancelar de novo.
        await onCancelled();
      } catch (err) {
        toast.error(getErrorMessage(err, 'Erro ao cancelar a aula'));
      } finally {
        setPending(scheduling.id, false);
      }
    },
    [onCancelled, setPending, toast],
  );

  const isCancelling = useCallback((id: string) => cancellingIds.has(id), [cancellingIds]);

  return { cancel, isCancelling };
}
