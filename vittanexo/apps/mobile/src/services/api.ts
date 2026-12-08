import axios, { AxiosError, InternalAxiosRequestConfig, isAxiosError } from 'axios';
import { Platform } from 'react-native';

// URL base da API - em produção, usar variável de ambiente.
// No navegador (demonstração), sem variável definida, usa o mesmo host da página na porta 3000:
// o servidor do site repassa /api para o backend, que continua restrito ao PC.
function resolveBaseUrl(): string {
  if (process.env.EXPO_PUBLIC_API_URL) return process.env.EXPO_PUBLIC_API_URL;
  if (Platform.OS === 'web' && typeof window !== 'undefined') {
    return `${window.location.protocol}//${window.location.hostname}:3000`;
  }
  return 'http://localhost:5000';
}

const API_BASE_URL = resolveBaseUrl();

// eslint-disable-next-line import/no-named-as-default-member -- axios.create é a API documentada do axios
export const api = axios.create({
  baseURL: API_BASE_URL,
  timeout: 30000,
  headers: {
    'Content-Type': 'application/json',
  },
});

// Interceptor para adicionar token automaticamente
api.interceptors.request.use(
  (config: InternalAxiosRequestConfig) => {
    // O token é adicionado pelo AuthContext quando faz login
    return config;
  },
  (error: AxiosError) => {
    return Promise.reject(error);
  }
);

// Resposta 401 (token recusado): o AuthContext encerra a sessão e o app volta para o login.

// Tipos para API
export interface LoginRequest {
  username: string;
  password: string;
}

/** Perfis da API: ADM (dono da plataforma), Cliente (estúdio) e Aluno. */
export type UserRole = 'Admin' | 'Client' | 'Student';

export interface LoginResponse {
  token: string;
  user: {
    id: string;
    username: string;
    role: UserRole;
    isActive: boolean;
    studentId?: string | null;
    clientId?: string | null;
  };
  /** Verdadeiro quando o usuário entrou com senha provisória e precisa criar uma senha nova. */
  mustChangePassword: boolean;
  clientId?: string | null;
}

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
}

/** Códigos que a API devolve em `code` nas respostas 401 e 403 de conta. */
export const ACCOUNT_ERROR_CODES = {
  clientInactive: 'CLIENTE_INATIVO',
  mustChangePassword: 'TROCA_DE_SENHA_OBRIGATORIA',
  invalidSession: 'SESSAO_INVALIDA',
} as const;

export interface Student {
  id: string;
  name: string;
  email: string;
  phone?: string;
  weeklyFrequency: number;
  monthlyAmount: number;
  dueDay: number;
  isActive: boolean;
  paymentStatus: string;
  usedClassesThisWeek: number;
  remainingClassesThisWeek: number;
}

export interface Scheduling {
  id: string;
  studentId: string;
  studentName: string;
  activityId: string;
  activityName: string;
  /** Responsável gravado na aula; null quando "A definir". */
  professionalId?: string | null;
  professionalName?: string | null;
  scheduledDate: string;
  startTime: string;
  endTime: string;
  status: string;
  type: string;
  seriesId?: string;
  occurrenceNumber?: number;
}

export interface MonthlyPayment {
  id: string;
  studentId: string;
  studentName: string;
  year: number;
  month: number;
  amount: number;
  dueDay: number;
  dueDate: string;
  status: string;
  paidAt?: string;
  paidAmount?: number;
  paymentMethod?: string;
  observation?: string;
}

/** Mensalidade da plataforma (o que o Cliente paga ao VittaNexo). */
export interface ClientInvoice {
  id: string;
  year: number;
  month: number;
  amount: number;
  dueDate: string;
  /** 'Paga', 'EmAberto' ou 'Atrasada'. */
  status: string;
  daysOverdue: number;
}

/** Conta do Cliente (GET /api/client/me). */
export interface ClientAccount {
  tradeName: string;
  /** 'EmDia', 'EmAberto' ou 'Atrasado'. */
  situation: string;
  activeStudents: number;
  maxStudents: number;
  /** Só as mensalidades em aberto e atrasadas, da mais antiga para a mais recente. */
  invoices: ClientInvoice[];
}

export interface CreateSchedulingRequest {
  studentId: string;
  activityId: string;
  scheduledDate: string;
  startTime: string;
  durationInMinutes: number;
}

export interface TransferSchedulingRequest {
  schedulingId: string;
  newDate: string;
  newStartTime: string;
}

export interface CancelSchedulingRequest {
  schedulingId: string;
  reason?: string;
}

export interface RegisterPaymentRequest {
  studentId: string;
  year: number;
  month: number;
  amount: number;
  paymentMethod?: string;
  observation?: string;
}

/** Atividade do estúdio (GET /api/activities). O cadastro fica no portal. */
export interface Activity {
  id: string;
  name: string;
  description?: string | null;
  defaultDurationMinutes: number;
  defaultCapacity: number;
  defaultProfessionalId: string | null;
  defaultProfessionalName: string | null;
  isActive: boolean;
}

/** Profissional do estúdio (GET /api/professionals). Sem login. */
export interface Professional {
  id: string;
  name: string;
  isActive: boolean;
}

/** Matrícula do aluno numa atividade ativa, com o uso na semana (GET /api/activities/mine). */
export interface MyActivity {
  activityId: string;
  activityName: string;
  description?: string | null;
  defaultDurationMinutes: number;
  weeklyFrequency: number;
  usedThisWeek: number;
  remainingThisWeek: number;
}

/** Horário liberado da grade semanal, com a ocupação de hoje em diante. */
export interface AvailableSlot {
  id: string;
  activityId: string;
  dayOfWeek: number;
  startTime: string;
  endTime: string;
  /** Lotação própria; null quando usa a padrão da atividade. */
  capacity: number | null;
  effectiveCapacity: number;
  /** Responsável próprio; null quando usa o padrão da atividade. */
  professionalId: string | null;
  effectiveProfessionalId: string | null;
  /** Nome do Responsável efetivo; null quando "A definir". */
  professionalName: string | null;
  futureBookings: number;
  maxOccupancy: number;
  overCapacityDays: number;
}

/** Grade de uma atividade (GET /api/availableslots?activityId=). */
export interface AvailableSlotGrid {
  activity: Activity;
  slots: AvailableSlot[];
}

export interface SaveAvailableSlotRequest {
  activityId: string;
  dayOfWeek: number;
  startTime: string;
  endTime: string;
  capacity: number | null;
  professionalId: string | null;
}

/** Horário de uma data, como o aluno vê ao agendar. */
export interface DaySlot {
  id: string;
  startTime: string;
  endTime: string;
  capacity: number;
  booked: number;
  remaining: number;
  isPast: boolean;
  isBlocked: boolean;
  bookedByMe: boolean;
  available: boolean;
  professionalId: string | null;
  /** Nome do Responsável; null quando "A definir". */
  professionalName: string | null;
}

export interface ApiError {
  message: string;
  code?: string;
  errors?: Record<string, string[]>;
}

/** Erro do próprio app com mensagem pronta para mostrar ao usuário. */
export class UserFacingError extends Error {
  constructor(message: string) {
    super(message);
    this.name = 'UserFacingError';
  }
}

/** Código de erro de conta (`code`) devolvido pela API, se houver. */
export function getErrorCode(error: unknown): string | undefined {
  return isAxiosError<ApiError>(error) ? error.response?.data?.code : undefined;
}

/** Mensagem de erro devolvida pela API (ou de um `UserFacingError`), ou `fallback`. */
export function getErrorMessage(error: unknown, fallback: string): string {
  if (error instanceof UserFacingError) {
    return error.message;
  }
  if (isAxiosError<ApiError>(error)) {
    return error.response?.data?.message || fallback;
  }
  return fallback;
}