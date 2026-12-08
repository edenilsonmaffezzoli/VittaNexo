import type { EnrollmentRequest, StudentEnrollment } from '../services/api';

// Matrículas do Aluno no formulário de cadastro e edição (Requisitos 3.1 a 3.5 e 3.8).
// Limites e mensagens iguais aos da API.

export const WEEKLY_FREQUENCY_MIN = 1;
export const WEEKLY_FREQUENCY_MAX = 14;

export const ENROLLMENT_MESSAGES = {
  frequency: 'A frequência semanal deve ficar entre 1 e 14 aulas',
  duplicate: 'A mesma atividade aparece mais de uma vez',
  inactive: 'Escolha uma atividade ativa',
} as const;

const API_ENROLLMENT_MESSAGES: readonly string[] = Object.values(ENROLLMENT_MESSAGES);

/** Mensagem da API que trata das Matrículas e deve aparecer na seção "Atividades". */
export function isEnrollmentMessage(message: string): boolean {
  return API_ENROLLMENT_MESSAGES.includes(message);
}

/** Linha da seção "Atividades" do formulário. */
export interface EnrollmentRow {
  activityId: string;
  activityName: string;
  /** Atividade ativa: pode ser marcada e ter a frequência editada. Inativa: só leitura e remoção. */
  activityIsActive: boolean;
  enrolled: boolean;
  /** Texto do campo "aulas/semana", validado no envio. */
  frequency: string;
}

/**
 * Monta as linhas: uma por Atividade ativa, na ordem recebida, e depois as Matrículas
 * existentes em Atividades que não estão na lista de ativas (inativas), só para leitura.
 */
export function buildEnrollmentRows(
  activeActivities: { id: string; name: string }[],
  enrollments: StudentEnrollment[] = [],
): EnrollmentRow[] {
  const byActivity = new Map(enrollments.map((e) => [e.activityId, e]));
  const activeIds = new Set(activeActivities.map((a) => a.id));

  const activeRows = activeActivities.map<EnrollmentRow>((activity) => {
    const current = byActivity.get(activity.id);
    return {
      activityId: activity.id,
      activityName: activity.name,
      activityIsActive: true,
      enrolled: !!current,
      frequency: String(current?.weeklyFrequency ?? WEEKLY_FREQUENCY_MIN),
    };
  });

  const inactiveRows = enrollments
    .filter((e) => !activeIds.has(e.activityId))
    .map<EnrollmentRow>((e) => ({
      activityId: e.activityId,
      activityName: e.activityName,
      activityIsActive: false,
      enrolled: true,
      frequency: String(e.weeklyFrequency),
    }));

  return [...activeRows, ...inactiveRows];
}

export function isValidWeeklyFrequency(value: string): boolean {
  if (!/^\d+$/.test(value.trim())) return false;
  const n = Number(value);
  return n >= WEEKLY_FREQUENCY_MIN && n <= WEEKLY_FREQUENCY_MAX;
}

export type EnrollmentValidation =
  | { ok: true; enrollments: EnrollmentRequest[] }
  | { ok: false; message: string; activityId?: string };

/** Valida as linhas marcadas e devolve a lista que substitui as Matrículas do Aluno. */
export function toEnrollmentRequests(rows: EnrollmentRow[]): EnrollmentValidation {
  const enrolled = rows.filter((r) => r.enrolled);
  const seen = new Set<string>();
  for (const row of enrolled) {
    if (seen.has(row.activityId)) return { ok: false, message: ENROLLMENT_MESSAGES.duplicate, activityId: row.activityId };
    seen.add(row.activityId);
    if (!isValidWeeklyFrequency(row.frequency)) {
      return { ok: false, message: ENROLLMENT_MESSAGES.frequency, activityId: row.activityId };
    }
  }
  return {
    ok: true,
    enrollments: enrolled.map((r) => ({ activityId: r.activityId, weeklyFrequency: Number(r.frequency) })),
  };
}
