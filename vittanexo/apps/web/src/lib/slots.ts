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

/**
 * Sugestão para um novo horário: a próxima hora cheia, com a duração informada
 * (a Duração_Padrão da Atividade, Requisito 4.2; 60 minutos se omitida).
 */
export function suggestedTimes(now: Date = new Date(), durationMinutes = 60): { start: string; end: string } {
  const start = `${pad(Math.min(now.getHours() + 1, 23))}:00`;
  return { start, end: addMinutes(start, durationMinutes) };
}

/** Ordem do dia na grade (segunda = 0 … domingo = 6). */
export const weekdayOrder = (value: number) => WEEKDAYS.findIndex((d) => d.value === value);

/**
 * Atividade mostrada na grade (Requisito 4.11): a pedida na URL (`?atividade=`), se existir;
 * senão a primeira ativa; senão a primeira da lista. Null sem Atividades.
 */
export function pickActivityId(activities: readonly { id: string; isActive: boolean }[], requested: string | null): string | null {
  if (requested && activities.some((a) => a.id === requested)) return requested;
  return (activities.find((a) => a.isActive) ?? activities[0])?.id ?? null;
}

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

/** Segunda-feira (AAAA-MM-DD) da Semana da data, que vai de segunda a domingo. */
export function weekStartIso(isoDate: string): string {
  const [y, m, d] = isoDate.substring(0, 10).split('-').map(Number);
  const date = new Date(y, m - 1, d);
  date.setDate(date.getDate() - ((date.getDay() + 6) % 7));
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

/** As duas datas (AAAA-MM-DD) caem na mesma Semana. */
export const isSameWeek = (a: string, b: string) => weekStartIso(a) === weekStartIso(b);

/** Rótulo de vagas de um horário do dia, na visão do aluno. */
export function daySlotStatus(slot: DaySlot): string {
  if (slot.bookedByMe) return 'Você já está neste horário';
  if (slot.isPast) return 'Encerrado';
  if (slot.isBlocked) return 'Bloqueado';
  if (slot.remaining <= 0) return 'Lotado';
  return slot.remaining === 1 ? '1 vaga' : `${slot.remaining} vagas`;
}
