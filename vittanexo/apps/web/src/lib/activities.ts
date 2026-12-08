import type { Activity, Professional, SaveActivityRequest, SaveProfessionalRequest } from '../services/activities';
import { parseInteger } from './clients';

// Rótulos, filtros e validação dos formulários de Atividades e Profissionais (funções puras).

// ---------- Filtro de situação ----------

export type SituationFilter = 'active' | 'inactive' | 'all';

export const SITUATION_FILTER_OPTIONS: { value: SituationFilter; label: string }[] = [
  { value: 'active', label: 'Ativas' },
  { value: 'inactive', label: 'Inativas' },
  { value: 'all', label: 'Todas' },
];

export const PROFESSIONAL_FILTER_OPTIONS: { value: SituationFilter; label: string }[] = [
  { value: 'active', label: 'Ativos' },
  { value: 'inactive', label: 'Inativos' },
  { value: 'all', label: 'Todos' },
];

export function filterBySituation<T extends { isActive: boolean }>(items: readonly T[], filter: SituationFilter): T[] {
  if (filter === 'all') return [...items];
  return items.filter((item) => item.isActive === (filter === 'active'));
}

// ---------- Rótulos ----------

/** Ex.: "60 min". */
export function durationLabel(minutes: number): string {
  return `${minutes} min`;
}

/** Ex.: "até 1 pessoa", "até 8 pessoas". */
export function capacityLabel(capacity: number): string {
  return capacity === 1 ? 'até 1 pessoa' : `até ${capacity} pessoas`;
}

/** Nome do Responsável ou "A definir". */
export function professionalLabel(name: string | null | undefined): string {
  return name && name.trim() !== '' ? name : 'A definir';
}

/** Ex.: "(11) 99999-0000 · ana@exemplo.com"; "—" sem contato. */
export function contactLabel(professional: Pick<Professional, 'phone' | 'email'>): string {
  const parts = [professional.phone, professional.email].filter((p): p is string => !!p && p.trim() !== '');
  return parts.length > 0 ? parts.join(' · ') : '—';
}

/** Ex.: "+1 horário", "+3 horários"; null sem Horários. */
export function ownSlotsLabel(slotCount: number): string | null {
  if (slotCount <= 0) return null;
  return slotCount === 1 ? '+1 horário' : `+${slotCount} horários`;
}

/**
 * Aviso do Requisito 5.4, antes de salvar a troca de Responsável. Ex.:
 * "1 aula futura passa para Carla." ou "3 aulas futuras passam para A definir.".
 */
export function professionalChangeWarning(affectedBookings: number, newProfessionalName: string | null): string {
  const target = professionalLabel(newProfessionalName);
  return affectedBookings === 1
    ? `1 aula futura passa para ${target}.`
    : `${affectedBookings} aulas futuras passam para ${target}.`;
}

// ---------- Limites e mensagens (iguais aos da API) ----------

export const ACTIVITY_LIMITS = {
  name: 100,
  description: 500,
  durationMin: 5,
  durationMax: 480,
  capacityMin: 1,
  capacityMax: 500,
} as const;

export const ACTIVITY_MESSAGES = {
  name: 'Informe o nome da atividade (até 100 caracteres)',
  description: 'A descrição deve ter no máximo 500 caracteres',
  duration: 'A duração padrão deve ficar entre 5 e 480 minutos',
  capacity: 'A lotação padrão deve ficar entre 1 e 500 pessoas',
  duplicateName: 'Já existe uma atividade com este nome',
  inactiveProfessional: 'Escolha um profissional ativo',
} as const;

export const PROFESSIONAL_LIMITS = {
  name: 200,
  phone: 20,
  email: 200,
} as const;

export const PROFESSIONAL_MESSAGES = {
  name: 'Informe o nome do profissional (até 200 caracteres)',
  email: 'Informe um e-mail válido',
  phone: 'O telefone deve ter no máximo 20 caracteres',
  duplicateName: 'Já existe um profissional com este nome',
} as const;

const EMAIL_PATTERN = /^[^@\s]+@[^@\s]+\.[^@\s]+$/;

const optional = (value: string): string | null => {
  const trimmed = value.trim();
  return trimmed === '' ? null : trimmed;
};

const inRange = (value: number | null, min: number, max: number) => value !== null && value >= min && value <= max;

// ---------- Formulário de Atividade ----------

export interface ActivityForm {
  name: string;
  description: string;
  defaultDurationMinutes: string;
  defaultCapacity: string;
  /** Id do Responsável padrão; vazio = "A definir". */
  defaultProfessionalId: string;
}

export type ActivityFormField = keyof ActivityForm;
export type ActivityFormErrors = Partial<Record<ActivityFormField, string>>;

export const EMPTY_ACTIVITY_FORM: ActivityForm = {
  name: '',
  description: '',
  defaultDurationMinutes: '60',
  defaultCapacity: '1',
  defaultProfessionalId: '',
};

export function formFromActivity(activity: Activity): ActivityForm {
  return {
    name: activity.name,
    description: activity.description ?? '',
    defaultDurationMinutes: String(activity.defaultDurationMinutes),
    defaultCapacity: String(activity.defaultCapacity),
    defaultProfessionalId: activity.defaultProfessionalId ?? '',
  };
}

export function validateActivityForm(form: ActivityForm): ActivityFormErrors {
  const errors: ActivityFormErrors = {};
  const name = form.name.trim();
  if (name === '' || name.length > ACTIVITY_LIMITS.name) errors.name = ACTIVITY_MESSAGES.name;
  if (form.description.trim().length > ACTIVITY_LIMITS.description) errors.description = ACTIVITY_MESSAGES.description;
  if (!inRange(parseInteger(form.defaultDurationMinutes), ACTIVITY_LIMITS.durationMin, ACTIVITY_LIMITS.durationMax)) {
    errors.defaultDurationMinutes = ACTIVITY_MESSAGES.duration;
  }
  if (!inRange(parseInteger(form.defaultCapacity), ACTIVITY_LIMITS.capacityMin, ACTIVITY_LIMITS.capacityMax)) {
    errors.defaultCapacity = ACTIVITY_MESSAGES.capacity;
  }
  return errors;
}

/** Dados prontos para a API. Chamar só depois de `validateActivityForm` sem erros. */
export function toSaveActivityRequest(form: ActivityForm): SaveActivityRequest {
  return {
    name: form.name.trim(),
    description: optional(form.description),
    defaultDurationMinutes: parseInteger(form.defaultDurationMinutes) ?? 0,
    defaultCapacity: parseInteger(form.defaultCapacity) ?? 0,
    defaultProfessionalId: form.defaultProfessionalId === '' ? null : form.defaultProfessionalId,
  };
}

const ACTIVITY_API_FIELDS: Record<string, ActivityFormField> = {
  [ACTIVITY_MESSAGES.name]: 'name',
  [ACTIVITY_MESSAGES.duplicateName]: 'name',
  [ACTIVITY_MESSAGES.description]: 'description',
  [ACTIVITY_MESSAGES.duration]: 'defaultDurationMinutes',
  [ACTIVITY_MESSAGES.capacity]: 'defaultCapacity',
  [ACTIVITY_MESSAGES.inactiveProfessional]: 'defaultProfessionalId',
};

/** Campo de uma mensagem de validação da API, para mostrar o erro junto do campo. */
export function activityFieldForApiMessage(message: string): ActivityFormField | undefined {
  return ACTIVITY_API_FIELDS[message];
}

// ---------- Formulário de Profissional ----------

export interface ProfessionalForm {
  name: string;
  phone: string;
  email: string;
}

export type ProfessionalFormField = keyof ProfessionalForm;
export type ProfessionalFormErrors = Partial<Record<ProfessionalFormField, string>>;

export const EMPTY_PROFESSIONAL_FORM: ProfessionalForm = { name: '', phone: '', email: '' };

export function formFromProfessional(professional: Professional): ProfessionalForm {
  return {
    name: professional.name,
    phone: professional.phone ?? '',
    email: professional.email ?? '',
  };
}

export function validateProfessionalForm(form: ProfessionalForm): ProfessionalFormErrors {
  const errors: ProfessionalFormErrors = {};
  const name = form.name.trim();
  if (name === '' || name.length > PROFESSIONAL_LIMITS.name) errors.name = PROFESSIONAL_MESSAGES.name;
  if (form.phone.trim().length > PROFESSIONAL_LIMITS.phone) errors.phone = PROFESSIONAL_MESSAGES.phone;
  const email = form.email.trim();
  if (email !== '' && (email.length > PROFESSIONAL_LIMITS.email || !EMAIL_PATTERN.test(email))) {
    errors.email = PROFESSIONAL_MESSAGES.email;
  }
  return errors;
}

export function toSaveProfessionalRequest(form: ProfessionalForm): SaveProfessionalRequest {
  return {
    name: form.name.trim(),
    phone: optional(form.phone),
    email: optional(form.email),
  };
}

const PROFESSIONAL_API_FIELDS: Record<string, ProfessionalFormField> = {
  [PROFESSIONAL_MESSAGES.name]: 'name',
  [PROFESSIONAL_MESSAGES.duplicateName]: 'name',
  [PROFESSIONAL_MESSAGES.phone]: 'phone',
  [PROFESSIONAL_MESSAGES.email]: 'email',
};

export function professionalFieldForApiMessage(message: string): ProfessionalFormField | undefined {
  return PROFESSIONAL_API_FIELDS[message];
}
