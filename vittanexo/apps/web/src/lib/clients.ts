import type { BadgeTone } from '../components/Badge';
import type { ClientSituation } from '../services/api';
import type { ClientDataRequest, ClientDetail, ClientListItem, CreateClientRequest } from '../services/admin';

// Busca, filtros, rótulos e validação do formulário de Clientes do ADM (funções puras).

// ---------- Busca e filtros (Requisitos 8.2 e 8.3) ----------

export type SituationFilter = 'all' | ClientSituation;
export type ActiveFilter = 'all' | 'active' | 'inactive';

export interface ClientFilters {
  search: string;
  situation: SituationFilter;
  active: ActiveFilter;
}

export const EMPTY_FILTERS: ClientFilters = { search: '', situation: 'all', active: 'all' };

/** Minúsculas e sem acentos, para "estudio" encontrar "Estúdio". */
export function normalizeText(value: string): string {
  return value.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase();
}

export function hasActiveFilters(filters: ClientFilters): boolean {
  return filters.search.trim() !== '' || filters.situation !== 'all' || filters.active !== 'all';
}

/**
 * Clientes cujo nome fantasia, responsável, e-mail ou nome de usuário contém o texto buscado,
 * sem diferenciar maiúsculas nem acentos, e que atendem aos filtros de situação e de ativo.
 * Mantém a ordem recebida.
 */
export function filterClients<T extends Pick<ClientListItem, 'tradeName' | 'contactName' | 'email' | 'username' | 'situation' | 'isActive'>>(
  items: readonly T[],
  filters: ClientFilters,
): T[] {
  const term = normalizeText(filters.search.trim());
  return items.filter((item) => {
    if (filters.situation !== 'all' && item.situation !== filters.situation) return false;
    if (filters.active === 'active' && !item.isActive) return false;
    if (filters.active === 'inactive' && item.isActive) return false;
    if (term === '') return true;
    return [item.tradeName, item.contactName, item.email, item.username].some((field) => normalizeText(field ?? '').includes(term));
  });
}

// ---------- Rótulos ----------

const SITUATIONS: Record<ClientSituation, { label: string; tone: BadgeTone }> = {
  EmDia: { label: 'Em dia', tone: 'success' },
  // Mesmo tom do gráfico de situações do Painel
  EmAberto: { label: 'Em aberto', tone: 'warning' },
  Atrasado: { label: 'Atrasado', tone: 'error' },
};

export const SITUATION_OPTIONS: { value: ClientSituation; label: string }[] = [
  { value: 'EmDia', label: SITUATIONS.EmDia.label },
  { value: 'EmAberto', label: SITUATIONS.EmAberto.label },
  { value: 'Atrasado', label: SITUATIONS.Atrasado.label },
];

export function clientSituation(situation: string): { label: string; tone: BadgeTone } {
  return SITUATIONS[situation as ClientSituation] ?? { label: situation, tone: 'neutral' };
}

/** Ex.: "1 Cliente", "3 Clientes". */
export function clientsCount(count: number): string {
  return count === 1 ? '1 Cliente' : `${count} Clientes`;
}

/** Alunos ativos sobre o limite, em percentual (0 a 100+). */
export function usagePercent(activeStudents: number, maxStudents: number): number {
  return maxStudents > 0 ? (activeStudents / maxStudents) * 100 : 0;
}

// ---------- Formulário de cadastro e edição (Requisitos 2.3, 2.4 e 2.5) ----------

/** Valores do formulário como digitados (texto). */
export interface ClientForm {
  tradeName: string;
  legalName: string;
  document: string;
  contactName: string;
  email: string;
  phone: string;
  city: string;
  state: string;
  notes: string;
  maxStudents: string;
  planAmount: string;
  dueDay: string;
  username: string;
  temporaryPassword: string;
}

export type ClientFormField = keyof ClientForm;
export type ClientFormErrors = Partial<Record<ClientFormField, string>>;

// Limites e mensagens iguais aos da API (ClientService e PasswordService).
export const CLIENT_LIMITS = {
  tradeName: 200,
  legalName: 200,
  contactName: 200,
  email: 200,
  phone: 20,
  city: 100,
  notes: 1000,
  username: 100,
  maxStudentsMin: 1,
  maxStudentsMax: 10000,
  planAmountMax: 99_999_999.99,
  dueDayMin: 1,
  dueDayMax: 28,
  temporaryPasswordMin: 6,
  temporaryPasswordMax: 100,
} as const;

export const CLIENT_MESSAGES = {
  tradeNameRequired: 'Informe o nome fantasia',
  tradeNameLength: 'O nome fantasia deve ter no máximo 200 caracteres',
  legalNameLength: 'A razão social deve ter no máximo 200 caracteres',
  documentInvalid: 'CPF ou CNPJ inválido',
  contactNameRequired: 'Informe o nome do responsável',
  contactNameLength: 'O nome do responsável deve ter no máximo 200 caracteres',
  emailRequired: 'Informe o e-mail',
  emailInvalid: 'Informe um e-mail válido',
  phoneLength: 'O telefone deve ter no máximo 20 caracteres',
  cityLength: 'A cidade deve ter no máximo 100 caracteres',
  stateInvalid: 'Informe a UF com 2 letras',
  notesLength: 'As observações devem ter no máximo 1000 caracteres',
  maxStudentsRequired: 'Informe o limite de alunos',
  maxStudentsRange: 'O limite de alunos deve ficar entre 1 e 10000',
  planAmountRequired: 'Informe o valor do plano',
  planAmountNegative: 'O valor do plano não pode ser negativo',
  planAmountTooHigh: 'O valor do plano deve ser no máximo 99999999,99',
  planAmountInvalid: 'Informe o valor do plano em reais, por exemplo 199,90',
  dueDayRequired: 'Informe o dia de vencimento',
  dueDayRange: 'O dia de vencimento deve ficar entre 1 e 28',
  usernameRequired: 'Informe o nome de usuário',
  usernameLength: 'O nome de usuário deve ter no máximo 100 caracteres',
  usernameInUse: 'Nome de usuário já está em uso',
  temporaryPasswordLength: 'A senha provisória deve ter de 6 a 100 caracteres',
} as const;

/** Campo de cada mensagem de validação da API, para mostrar o erro junto do campo. */
const API_MESSAGE_FIELDS: Record<string, ClientFormField> = {
  [CLIENT_MESSAGES.tradeNameRequired]: 'tradeName',
  [CLIENT_MESSAGES.tradeNameLength]: 'tradeName',
  [CLIENT_MESSAGES.legalNameLength]: 'legalName',
  [CLIENT_MESSAGES.documentInvalid]: 'document',
  [CLIENT_MESSAGES.contactNameRequired]: 'contactName',
  [CLIENT_MESSAGES.contactNameLength]: 'contactName',
  [CLIENT_MESSAGES.emailRequired]: 'email',
  [CLIENT_MESSAGES.emailInvalid]: 'email',
  [CLIENT_MESSAGES.phoneLength]: 'phone',
  [CLIENT_MESSAGES.cityLength]: 'city',
  [CLIENT_MESSAGES.stateInvalid]: 'state',
  [CLIENT_MESSAGES.notesLength]: 'notes',
  [CLIENT_MESSAGES.maxStudentsRequired]: 'maxStudents',
  [CLIENT_MESSAGES.maxStudentsRange]: 'maxStudents',
  [CLIENT_MESSAGES.planAmountRequired]: 'planAmount',
  [CLIENT_MESSAGES.planAmountNegative]: 'planAmount',
  [CLIENT_MESSAGES.planAmountTooHigh]: 'planAmount',
  [CLIENT_MESSAGES.dueDayRequired]: 'dueDay',
  [CLIENT_MESSAGES.dueDayRange]: 'dueDay',
  [CLIENT_MESSAGES.usernameRequired]: 'username',
  [CLIENT_MESSAGES.usernameLength]: 'username',
  [CLIENT_MESSAGES.usernameInUse]: 'username',
  [CLIENT_MESSAGES.temporaryPasswordLength]: 'temporaryPassword',
};

export function fieldForApiMessage(message: string): ClientFormField | undefined {
  return API_MESSAGE_FIELDS[message];
}

export const EMPTY_CLIENT_FORM: ClientForm = {
  tradeName: '',
  legalName: '',
  document: '',
  contactName: '',
  email: '',
  phone: '',
  city: '',
  state: '',
  notes: '',
  maxStudents: '',
  planAmount: '',
  dueDay: '10',
  username: '',
  temporaryPassword: '',
};

/** Ex.: 199.9 → "199,90". */
export function formatAmountInput(amount: number): string {
  return amount.toFixed(2).replace('.', ',');
}

/** Formulário de edição preenchido com os dados atuais do Cliente. */
export function formFromClient(client: ClientDetail): ClientForm {
  return {
    tradeName: client.tradeName,
    legalName: client.legalName ?? '',
    document: client.document ?? '',
    contactName: client.contactName,
    email: client.email,
    phone: client.phone ?? '',
    city: client.city ?? '',
    state: client.state ?? '',
    notes: client.notes ?? '',
    maxStudents: String(client.maxStudents),
    planAmount: formatAmountInput(client.planAmount),
    dueDay: String(client.dueDay),
    username: client.username,
    temporaryPassword: '',
  };
}

const EMAIL_PATTERN = /^[^@\s]+@[^@\s]+\.[^@\s]+$/;
const INTEGER_PATTERN = /^\d+$/;

/** Inteiro sem sinal; null quando vazio ou inválido. */
export function parseInteger(value: string): number | null {
  const trimmed = value.trim();
  return INTEGER_PATTERN.test(trimmed) ? Number(trimmed) : null;
}

/**
 * Valor em reais digitado com vírgula ou ponto decimal ("199,90", "199.9", "1.234,50").
 * Retorna null quando o texto não é um número.
 */
export function parseAmount(value: string): number | null {
  let text = value.trim().replace(/^R\$\s*/i, '').replace(/\s/g, '');
  if (text === '') return null;
  const negative = text.startsWith('-');
  if (negative) text = text.slice(1);
  if (text.includes(',')) {
    // Vírgula decimal: pontos são separadores de milhar
    text = text.replace(/\./g, '').replace(',', '.');
  }
  if (!/^\d+(\.\d+)?$/.test(text)) return null;
  const amount = Number(text);
  return negative ? -amount : amount;
}

function documentError(value: string): string | undefined {
  const trimmed = value.trim();
  if (trimmed === '') return undefined;
  if (/[^\d.\-/ ]/.test(trimmed)) return CLIENT_MESSAGES.documentInvalid;
  const digits = trimmed.replace(/\D/g, '').length;
  return digits === 11 || digits === 14 ? undefined : CLIENT_MESSAGES.documentInvalid;
}

/**
 * Validação local com as mesmas regras e mensagens da API. No modo edição, o usuário e a
 * senha provisória não são validados (não são enviados).
 */
export function validateClientForm(form: ClientForm, mode: 'create' | 'edit'): ClientFormErrors {
  const errors: ClientFormErrors = {};
  const tooLong = (value: string, max: number) => value.trim().length > max;

  if (form.tradeName.trim() === '') errors.tradeName = CLIENT_MESSAGES.tradeNameRequired;
  else if (tooLong(form.tradeName, CLIENT_LIMITS.tradeName)) errors.tradeName = CLIENT_MESSAGES.tradeNameLength;

  if (tooLong(form.legalName, CLIENT_LIMITS.legalName)) errors.legalName = CLIENT_MESSAGES.legalNameLength;

  const document = documentError(form.document);
  if (document) errors.document = document;

  if (form.contactName.trim() === '') errors.contactName = CLIENT_MESSAGES.contactNameRequired;
  else if (tooLong(form.contactName, CLIENT_LIMITS.contactName)) errors.contactName = CLIENT_MESSAGES.contactNameLength;

  const email = form.email.trim();
  if (email === '') errors.email = CLIENT_MESSAGES.emailRequired;
  else if (email.length > CLIENT_LIMITS.email || !EMAIL_PATTERN.test(email)) errors.email = CLIENT_MESSAGES.emailInvalid;

  if (tooLong(form.phone, CLIENT_LIMITS.phone)) errors.phone = CLIENT_MESSAGES.phoneLength;
  if (tooLong(form.city, CLIENT_LIMITS.city)) errors.city = CLIENT_MESSAGES.cityLength;

  const state = form.state.trim();
  if (state !== '' && !/^[A-Za-z]{2}$/.test(state)) errors.state = CLIENT_MESSAGES.stateInvalid;

  if (tooLong(form.notes, CLIENT_LIMITS.notes)) errors.notes = CLIENT_MESSAGES.notesLength;

  if (form.maxStudents.trim() === '') errors.maxStudents = CLIENT_MESSAGES.maxStudentsRequired;
  else {
    const maxStudents = parseInteger(form.maxStudents);
    if (maxStudents === null || maxStudents < CLIENT_LIMITS.maxStudentsMin || maxStudents > CLIENT_LIMITS.maxStudentsMax) {
      errors.maxStudents = CLIENT_MESSAGES.maxStudentsRange;
    }
  }

  if (form.planAmount.trim() === '') errors.planAmount = CLIENT_MESSAGES.planAmountRequired;
  else {
    const amount = parseAmount(form.planAmount);
    if (amount === null) errors.planAmount = CLIENT_MESSAGES.planAmountInvalid;
    else if (amount < 0) errors.planAmount = CLIENT_MESSAGES.planAmountNegative;
    else if (Math.round(amount * 100) / 100 > CLIENT_LIMITS.planAmountMax) errors.planAmount = CLIENT_MESSAGES.planAmountTooHigh;
  }

  if (form.dueDay.trim() === '') errors.dueDay = CLIENT_MESSAGES.dueDayRequired;
  else {
    const dueDay = parseInteger(form.dueDay);
    if (dueDay === null || dueDay < CLIENT_LIMITS.dueDayMin || dueDay > CLIENT_LIMITS.dueDayMax) errors.dueDay = CLIENT_MESSAGES.dueDayRange;
  }

  if (mode === 'create') {
    if (form.username.trim() === '') errors.username = CLIENT_MESSAGES.usernameRequired;
    else if (tooLong(form.username, CLIENT_LIMITS.username)) errors.username = CLIENT_MESSAGES.usernameLength;

    const password = form.temporaryPassword;
    if (password.length < CLIENT_LIMITS.temporaryPasswordMin || password.length > CLIENT_LIMITS.temporaryPasswordMax) {
      errors.temporaryPassword = CLIENT_MESSAGES.temporaryPasswordLength;
    }
  }

  return errors;
}

const optional = (value: string): string | null => {
  const trimmed = value.trim();
  return trimmed === '' ? null : trimmed;
};

/** Dados_do_Cliente prontos para a API. Chamar só depois de `validateClientForm` sem erros. */
export function toClientDataRequest(form: ClientForm): ClientDataRequest {
  return {
    tradeName: form.tradeName.trim(),
    legalName: optional(form.legalName),
    document: optional(form.document),
    contactName: form.contactName.trim(),
    email: form.email.trim(),
    phone: optional(form.phone),
    city: optional(form.city),
    state: optional(form.state)?.toUpperCase() ?? null,
    notes: optional(form.notes),
    maxStudents: parseInteger(form.maxStudents) ?? 0,
    planAmount: parseAmount(form.planAmount) ?? 0,
    dueDay: parseInteger(form.dueDay) ?? 0,
  };
}

export function toCreateClientRequest(form: ClientForm): CreateClientRequest {
  return {
    ...toClientDataRequest(form),
    username: form.username.trim(),
    // A senha vai como digitada: espaços contam
    temporaryPassword: form.temporaryPassword,
  };
}

/**
 * Aviso do Requisito 4.4: o novo limite fica abaixo dos alunos ativos. Retorna o texto do aviso,
 * ou null quando não há o que avisar.
 */
export function limitBelowActiveWarning(maxStudents: number | null, activeStudents: number): string | null {
  if (maxStudents === null || maxStudents >= activeStudents) return null;
  const alunos = activeStudents === 1 ? '1 aluno ativo' : `${activeStudents} alunos ativos`;
  return (
    `Este cliente tem ${alunos}. Com o novo limite, nenhum aluno é desativado, mas o cliente ` +
    'não poderá cadastrar nem reativar alunos até ficar abaixo do limite.'
  );
}
