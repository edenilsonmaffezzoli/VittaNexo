import { api } from './api';

// Chamadas e tipos das telas de Atividades e Profissionais (perfil Client da API).

/** Filtro de situação aceito por `?active=` nas listas. `undefined` traz todas. */
export type ActiveFilter = boolean | undefined;

// ---------- Atividades ----------

/** Atividade do Cliente (GET /api/activities e /api/activities/{id}). */
export interface Activity {
  id: string;
  name: string;
  description: string | null;
  defaultDurationMinutes: number;
  defaultCapacity: number;
  defaultProfessionalId: string | null;
  defaultProfessionalName: string | null;
  isActive: boolean;
  /** Quantidade de Horários da grade da Atividade. */
  slotCount: number;
  /** Quantidade de Alunos matriculados. */
  enrolledStudents: number;
  createdAt: string;
  updatedAt: string | null;
}

/** Corpo de POST /api/activities e PUT /api/activities/{id}. */
export interface SaveActivityRequest {
  name: string;
  description?: string | null;
  defaultDurationMinutes: number;
  defaultCapacity: number;
  defaultProfessionalId?: string | null;
}

export interface ProfessionalChangePreview {
  /** Aulas_Futuras que passam para o novo Responsável. */
  affectedBookings: number;
}

function activeParams(active: ActiveFilter) {
  return active === undefined ? undefined : { active };
}

export async function fetchActivities(active?: ActiveFilter): Promise<Activity[]> {
  const response = await api.get<Activity[]>('/api/activities', { params: activeParams(active) });
  return response.data;
}

export async function fetchActivity(id: string): Promise<Activity> {
  const response = await api.get<Activity>(`/api/activities/${id}`);
  return response.data;
}

export async function createActivity(request: SaveActivityRequest): Promise<Activity> {
  const response = await api.post<Activity>('/api/activities', request);
  return response.data;
}

export async function updateActivity(id: string, request: SaveActivityRequest): Promise<Activity> {
  const response = await api.put<Activity>(`/api/activities/${id}`, request);
  return response.data;
}

/** Desativa a Atividade: novos agendamentos e Horários ficam bloqueados (Requisito 1.8). */
export async function deactivateActivity(id: string): Promise<Activity> {
  const response = await api.post<Activity>(`/api/activities/${id}/deactivate`);
  return response.data;
}

export async function activateActivity(id: string): Promise<Activity> {
  const response = await api.post<Activity>(`/api/activities/${id}/activate`);
  return response.data;
}

/** Quantas Aulas_Futuras mudam de Responsável se o padrão da Atividade passar a `professionalId` (Requisito 5.4). */
export async function previewActivityProfessionalChange(
  id: string,
  professionalId: string | null,
): Promise<ProfessionalChangePreview> {
  const response = await api.get<ProfessionalChangePreview>(`/api/activities/${id}/professional-change-preview`, {
    params: professionalId ? { professionalId } : undefined,
  });
  return response.data;
}

/**
 * Quantas Aulas_Futuras mudam de Responsável se o Horário passar a ter `professionalId` como
 * Responsável próprio; null volta ao padrão da Atividade (Requisito 5.4).
 */
export async function previewSlotProfessionalChange(
  slotId: string,
  professionalId: string | null,
): Promise<ProfessionalChangePreview> {
  const response = await api.get<ProfessionalChangePreview>(`/api/availableslots/${slotId}/professional-change-preview`, {
    params: professionalId ? { professionalId } : undefined,
  });
  return response.data;
}

// ---------- Atividades do Aluno ----------

/** Atividade ativa em que o Aluno tem Matrícula, com o uso na Semana atual (GET /api/activities/mine, Requisito 7.1). */
export interface MyActivity {
  activityId: string;
  activityName: string;
  description: string | null;
  defaultDurationMinutes: number;
  weeklyFrequency: number;
  usedThisWeek: number;
  remainingThisWeek: number;
}

export async function fetchMyActivities(): Promise<MyActivity[]> {
  const response = await api.get<MyActivity[]>('/api/activities/mine');
  return response.data;
}

/** Mensagem do Aluno sem Matrícula em Atividade ativa (Requisito 7.12). */
export const NO_ENROLLMENT_MESSAGE = 'Você ainda não está matriculado em nenhuma atividade. Fale com o seu estúdio.';

/** "1 de 2 aulas nesta semana". */
export function weeklyUsageLabel(activity: Pick<MyActivity, 'usedThisWeek' | 'weeklyFrequency'>): string {
  const unit = activity.weeklyFrequency === 1 ? 'aula' : 'aulas';
  return `${activity.usedThisWeek} de ${activity.weeklyFrequency} ${unit} nesta semana`;
}

// ---------- Profissionais ----------

export interface ProfessionalActivityRef {
  id: string;
  name: string;
}

/** Profissional do Cliente (GET /api/professionals). */
export interface Professional {
  id: string;
  name: string;
  phone: string | null;
  email: string | null;
  isActive: boolean;
  /** Atividades em que é Responsável padrão. */
  activities: ProfessionalActivityRef[];
  /** Horários em que é Responsável próprio. */
  slotCount: number;
  createdAt: string;
  updatedAt: string | null;
}

/** Corpo de POST /api/professionals e PUT /api/professionals/{id}. */
export interface SaveProfessionalRequest {
  name: string;
  phone?: string | null;
  email?: string | null;
}

export async function fetchProfessionals(active?: ActiveFilter): Promise<Professional[]> {
  const response = await api.get<Professional[]>('/api/professionals', { params: activeParams(active) });
  return response.data;
}

export async function createProfessional(request: SaveProfessionalRequest): Promise<Professional> {
  const response = await api.post<Professional>('/api/professionals', request);
  return response.data;
}

export async function updateProfessional(id: string, request: SaveProfessionalRequest): Promise<Professional> {
  const response = await api.put<Professional>(`/api/professionals/${id}`, request);
  return response.data;
}

/** Desativa o Profissional. A API recusa com 400 e a lista de vínculos quando ele é Responsável (Requisito 2.5). */
export async function deactivateProfessional(id: string): Promise<Professional> {
  const response = await api.post<Professional>(`/api/professionals/${id}/deactivate`);
  return response.data;
}

export async function activateProfessional(id: string): Promise<Professional> {
  const response = await api.post<Professional>(`/api/professionals/${id}/activate`);
  return response.data;
}
