// Mesmas regras de exibição do site (apps/web/src/lib/slots.ts).
import type { AvailableSlot, DaySlot } from '../services/api';
import { formatTime } from './format';

/** Dias da semana na ordem da grade (segunda primeiro). `value` segue o DayOfWeek da API (0 = domingo). */
export const WEEKDAYS = [
  { value: 1, label: 'Segunda-feira' },
  { value: 2, label: 'Terça-feira' },
  { value: 3, label: 'Quarta-feira' },
  { value: 4, label: 'Quinta-feira' },
  { value: 5, label: 'Sexta-feira' },
  { value: 6, label: 'Sábado' },
  { value: 0, label: 'Domingo' },
];

export const weekdayLabel = (value: number) => WEEKDAYS.find((d) => d.value === value)?.label ?? '';

const pad = (n: number) => String(n).padStart(2, '0');

const toMinutes = (hhmm: string) => {
  const [h, m] = hhmm.split(':').map(Number);
  return h * 60 + m;
};

const fromMinutes = (total: number) => `${pad(Math.floor(total / 60))}:${pad(total % 60)}`;

/** "HH:MM" somado a minutos, sem passar de 23:59. */
export function addMinutes(hhmm: string, minutes: number): string {
  return fromMinutes(Math.min(toMinutes(hhmm) + minutes, 23 * 60 + 59));
}

/** Sugestão para um novo horário: a próxima hora cheia, com a duração padrão da atividade. */
export function suggestedTimes(now: Date = new Date(), durationMinutes = 60): { start: string; end: string } {
  const start = `${pad(Math.min(now.getHours() + 1, 23))}:00`;
  return { start, end: addMinutes(start, durationMinutes) };
}

/** Mensagem do aluno sem nenhuma Matrícula em atividade ativa (critérios 7.12 e 7.13). */
export const NO_ENROLLMENT_MESSAGE = 'Você ainda não está matriculado em nenhuma atividade. Fale com o seu estúdio.';

/** Nome do Responsável, ou "A definir" quando o horário ou a aula não tem. */
export const professionalLabel = (name?: string | null) => name || 'A definir';

/** "Pilates · com Ana" ou "Pilates · A definir", para a agenda. */
export const activityLine = (item: { activityName?: string | null; professionalName?: string | null }) =>
  `${item.activityName || 'Atividade'} · ${item.professionalName ? `com ${item.professionalName}` : 'A definir'}`;

export const slotRange = (slot: { startTime: string; endTime: string }) =>
  `${formatTime(slot.startTime)}–${formatTime(slot.endTime)}`;

/** Duração em minutos, para o POST /api/schedulings. */
export const slotDuration = (slot: { startTime: string; endTime: string }) =>
  toMinutes(formatTime(slot.endTime)) - toMinutes(formatTime(slot.startTime));

const aulas = (n: number) => (n === 1 ? '1 aula marcada' : `${n} aulas marcadas`);
const alunos = (n: number) => (n === 1 ? '1 aluno' : `${n} alunos`);

/** Aviso antes de remover: as aulas marcadas continuam, só os novos agendamentos param. */
export function deleteWarnings(slot: AvailableSlot): string[] {
  return slot.futureBookings > 0
    ? [`Há ${aulas(slot.futureBookings)} neste horário de hoje em diante. Elas continuam valendo; só novos agendamentos deixam de ser aceitos.`]
    : [];
}

/** Avisos antes de salvar a alteração de um horário que já tem aulas marcadas. */
export function editWarnings(
  slot: AvailableSlot,
  next: { dayOfWeek: number; startTime: string; endTime: string; capacity: number | null },
  defaultCapacity: number,
): string[] {
  const warnings: string[] = [];
  const moved =
    next.dayOfWeek !== slot.dayOfWeek ||
    next.startTime !== formatTime(slot.startTime) ||
    next.endTime !== formatTime(slot.endTime);
  if (moved && slot.futureBookings > 0) {
    warnings.push(`Há ${aulas(slot.futureBookings)} no horário atual. Elas continuam no horário antigo.`);
  }
  const capacity = next.capacity ?? defaultCapacity;
  if (!moved && slot.maxOccupancy > capacity) {
    warnings.push(
      `Já existe dia com ${alunos(slot.maxOccupancy)} neste horário, acima da nova lotação de ${capacity}. ` +
        'Os agendamentos marcados continuam; novos ficam bloqueados até abrir vaga.',
    );
  }
  return warnings;
}

/** Aviso antes de trocar o Responsável de um horário com aulas marcadas de hoje em diante. */
export function professionalChangeWarning(affected: number, nextName?: string | null): string[] {
  if (affected <= 0) return [];
  const who = nextName ? `para ${nextName}` : 'para "A definir"';
  return [
    affected === 1
      ? `1 aula marcada de hoje em diante passa ${who}.`
      : `${affected} aulas marcadas de hoje em diante passam ${who}.`,
  ];
}

/** Rótulo de vagas de um horário do dia, na visão do aluno. */
export function daySlotStatus(slot: DaySlot): string {
  if (slot.bookedByMe) return 'Você já está neste horário';
  if (slot.isPast) return 'Encerrado';
  if (slot.isBlocked) return 'Bloqueado';
  if (slot.remaining <= 0) return 'Lotado';
  return slot.remaining === 1 ? '1 vaga' : `${slot.remaining} vagas`;
}
