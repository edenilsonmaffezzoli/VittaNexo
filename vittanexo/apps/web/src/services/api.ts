import axios, { AxiosError, InternalAxiosRequestConfig } from 'axios';
import { clearSession, setLoginNotice, setStoredMustChangePassword, UserRole } from '../lib/session';

// URL base da API
// Os caminhos das chamadas já incluem o prefixo "/api". Em desenvolvimento o Vite
// faz proxy de "/api" para o backend, então a base padrão é vazia.
const API_BASE_URL = import.meta.env.VITE_API_URL ?? '';

export const api = axios.create({
  baseURL: API_BASE_URL,
  // O plano gratuito do Render hiberna; a primeira chamada pode levar até ~60 s.
  timeout: 90000,
  headers: {
    'Content-Type': 'application/json',
  },
});

// Interceptor para adicionar token
api.interceptors.request.use(
  (config: InternalAxiosRequestConfig) => {
    return config;
  },
  (error: AxiosError) => {
    return Promise.reject(error);
  }
);

/** Códigos de erro da situação da conta enviados pela API. */
export const ACCOUNT_ERROR_CODES = {
  sessaoInvalida: 'SESSAO_INVALIDA',
  clienteInativo: 'CLIENTE_INATIVO',
  trocaDeSenhaObrigatoria: 'TROCA_DE_SENHA_OBRIGATORIA',
} as const;

const CLIENTE_INATIVO_FALLBACK = 'Acesso desativado. Fale com o suporte do VittaNexo';

/** Leva a uma rota do Portal respeitando o base path (ex.: /VittaNexo/ no GitHub Pages). */
function goTo(path: string) {
  const target = `${import.meta.env.BASE_URL}${path}`;
  if (window.location.pathname !== target) {
    window.location.assign(target);
  }
}

function endSession() {
  clearSession();
  delete api.defaults.headers.common['Authorization'];
}

// Interceptor para tratar erros
api.interceptors.response.use(
  (response) => response,
  (error: AxiosError<ApiError>) => {
    // O próprio login devolve 401 e 403 com a mensagem para a tela e não deve redirecionar.
    const isLoginRequest = error.config?.url?.includes('/api/auth/login');
    const status = error.response?.status;
    const code = error.response?.data?.code;

    if (!isLoginRequest) {
      if (status === 401) {
        // Sessão expirada ou token inválido: limpa a sessão guardada e volta ao login.
        endSession();
        goTo('login');
      } else if (status === 403 && code === ACCOUNT_ERROR_CODES.clienteInativo) {
        endSession();
        setLoginNotice(error.response?.data?.message || CLIENTE_INATIVO_FALLBACK);
        goTo('login');
      } else if (status === 403 && code === ACCOUNT_ERROR_CODES.trocaDeSenhaObrigatoria) {
        setStoredMustChangePassword(true);
        goTo('change-password');
      }
    }
    return Promise.reject(error);
  }
);

// Tipos para API
export interface LoginRequest {
  username: string;
  password: string;
}

export interface LoginResponse {
  token: string;
  user: {
    id: string;
    username: string;
    role: UserRole;
    isActive: boolean;
    studentId?: string;
    clientId?: string;
  };
  mustChangePassword: boolean;
  clientId?: string | null;
}

/** Matrícula do Aluno numa Atividade, com o uso na Semana atual (Requisito 3.6). */
export interface StudentEnrollment {
  activityId: string;
  activityName: string;
  activityIsActive: boolean;
  weeklyFrequency: number;
  usedThisWeek: number;
  remainingThisWeek: number;
}

/** Matrícula enviada no cadastro ou na edição do Aluno. */
export interface EnrollmentRequest {
  activityId: string;
  /** Aulas por semana nesta Atividade: de 1 a 14. */
  weeklyFrequency: number;
}

export interface Student {
  id: string;
  name: string;
  email: string;
  phone?: string | null;
  /** Soma das frequências das Matrículas em Atividades ativas. */
  weeklyFrequency: number;
  monthlyAmount: number;
  dueDay: number;
  isActive: boolean;
  paymentStatus: string;
  usedClassesThisWeek: number;
  remainingClassesThisWeek: number;
  enrollments: StudentEnrollment[];
}

export interface Scheduling {
  id: string;
  studentId: string;
  studentName: string;
  activityId: string;
  activityName: string;
  /** Responsável gravado na aula; null = "A definir" (Requisito 9.1). */
  professionalId: string | null;
  professionalName: string | null;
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

export interface CreateStudentRequest {
  name: string;
  email: string;
  phone?: string;
  monthlyAmount: number;
  dueDay: number;
  username: string;
  password: string;
  enrollments?: EnrollmentRequest[];
}

export interface UpdateStudentRequest {
  name: string;
  email: string;
  phone?: string | null;
  monthlyAmount: number;
  dueDay: number;
  isActive: boolean;
  /** Nova lista de Matrículas, que substitui a atual. Ausente: as Matrículas ficam como estão. */
  enrollments?: EnrollmentRequest[];
}

export interface CreateSchedulingRequest {
  studentId: string;
  activityId: string;
  scheduledDate: string;
  startTime: string;
  durationInMinutes: number;
}

export interface RecurringSchedulingRequest {
  studentId: string;
  activityId: string;
  dayOfWeek: number;
  startTime: string;
  durationInMinutes: number;
  startDate: string;
  numberOfWeeks: number;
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

export interface FinancialSummary {
  totalStudents: number;
  activeStudents: number;
  pendingPayments: number;
  overduePayments: number;
  totalExpected: number;
  totalReceived: number;
  totalOverdue: number;
  recentPayments: MonthlyPayment[];
  studentsWithPendingPayments: {
    studentId: string;
    studentName: string;
    amountDue: number;
    overdueMonths: number;
    status: string;
  }[];
}

/** Bloqueio de horário. Sem Atividade, vale para o estúdio inteiro (Requisito 6.1). */
export interface TimeBlock {
  id: string;
  activityId: string | null;
  activityName: string | null;
  dayOfWeek: number;
  startTime: string;
  endTime: string;
  reason?: string | null;
  isActive: boolean;
}

/** Corpo de POST /api/timeblocks e PUT /api/timeblocks/{id}. */
export interface SaveTimeBlockRequest {
  /** null: todo o estúdio. */
  activityId: string | null;
  dayOfWeek: number;
  startTime: string;
  endTime: string;
  reason: string | null;
}

/** Horário liberado da grade semanal de uma Atividade, com a ocupação de hoje em diante. */
export interface AvailableSlot {
  id: string;
  activityId: string;
  dayOfWeek: number;
  startTime: string;
  endTime: string;
  /** Lotação própria; null quando usa a padrão da Atividade. */
  capacity: number | null;
  effectiveCapacity: number;
  /** Responsável próprio; null quando usa o padrão da Atividade. */
  professionalId: string | null;
  effectiveProfessionalId: string | null;
  /** Nome do Responsável efetivo; null = "A definir". */
  professionalName: string | null;
  futureBookings: number;
  maxOccupancy: number;
  overCapacityDays: number;
}

/** Resumo da Atividade que acompanha a grade. */
export interface SlotGridActivity {
  id: string;
  name: string;
  defaultDurationMinutes: number;
  defaultCapacity: number;
  defaultProfessionalId: string | null;
  defaultProfessionalName: string | null;
  isActive: boolean;
}

/** GET /api/availableslots?activityId= */
export interface AvailableSlotGrid {
  activity: SlotGridActivity;
  slots: AvailableSlot[];
}

/** Corpo de POST e PUT /api/availableslots. A Atividade não muda na edição. */
export interface SaveAvailableSlotRequest {
  activityId: string;
  dayOfWeek: number;
  startTime: string;
  endTime: string;
  capacity: number | null;
  /** null: usa o Responsável padrão da Atividade. */
  professionalId: string | null;
}

/** Situação de uma mensalidade da plataforma, calculada pela API a cada consulta. */
export type ClientInvoiceStatus = 'Paga' | 'EmAberto' | 'Atrasada';

/** Situação financeira de um Cliente com o VittaNexo. */
export type ClientSituation = 'EmDia' | 'EmAberto' | 'Atrasado';

/** Mensalidade da plataforma (o que o Cliente paga ao VittaNexo). */
export interface ClientInvoice {
  id: string;
  clientId: string;
  year: number;
  month: number;
  amount: number;
  /** AAAA-MM-DD */
  dueDate: string;
  status: ClientInvoiceStatus;
  paidAt?: string | null;
  paidAmount?: number | null;
  paymentMethod?: string | null;
  observation?: string | null;
  daysOverdue: number;
}

/** Conta do Cliente logado (GET /api/client/me), com as mensalidades em aberto e atrasadas. */
export interface ClientAccount {
  tradeName: string;
  situation: ClientSituation;
  activeStudents: number;
  maxStudents: number;
  invoices: ClientInvoice[];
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
  /** Responsável efetivo do horário; null = "A definir". */
  professionalId: string | null;
  professionalName: string | null;
}

export interface ApiError {
  message: string;
  /** Código da situação da conta (ex.: CLIENTE_INATIVO). */
  code?: string;
  errors?: Record<string, string[]>;
}

/**
 * Extrai a mensagem de erro retornada pela API sem usar `any`.
 * Retorna `fallback` quando o erro não vem da API ou não tem mensagem.
 */
export function getErrorMessage(error: unknown, fallback: string): string {
  if (axios.isAxiosError<ApiError>(error)) {
    return error.response?.data?.message || fallback;
  }
  return fallback;
}
