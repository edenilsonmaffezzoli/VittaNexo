import axios, { AxiosError, InternalAxiosRequestConfig } from 'axios';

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

// Interceptor para tratar erros
api.interceptors.response.use(
  (response) => response,
  (error: AxiosError) => {
    // Sessão expirada ou token inválido: limpa a sessão guardada e volta ao login.
    // O próprio login devolve 401 para senha errada e não deve redirecionar.
    const isLoginRequest = error.config?.url?.includes('/api/auth/login');
    if (error.response?.status === 401 && !isLoginRequest) {
      localStorage.removeItem('vittanexo_auth_token');
      localStorage.removeItem('vittanexo_user');
      delete api.defaults.headers.common['Authorization'];
      const loginPath = `${import.meta.env.BASE_URL}login`;
      if (window.location.pathname !== loginPath) {
        window.location.assign(loginPath);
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
    role: string;
    isActive: boolean;
    studentId?: string;
  };
}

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
  weeklyFrequency: number;
  monthlyAmount: number;
  dueDay: number;
  username: string;
  password: string;
}

export interface CreateSchedulingRequest {
  studentId: string;
  scheduledDate: string;
  startTime: string;
  durationInMinutes: number;
}

export interface RecurringSchedulingRequest {
  studentId: string;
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

export interface TimeBlock {
  id: string;
  dayOfWeek: number;
  startTime: string;
  endTime: string;
  reason?: string;
  isActive: boolean;
}

/** Horário liberado da grade semanal, com a ocupação de hoje em diante. */
export interface AvailableSlot {
  id: string;
  dayOfWeek: number;
  startTime: string;
  endTime: string;
  /** Lotação própria; null quando usa a padrão. */
  capacity: number | null;
  effectiveCapacity: number;
  futureBookings: number;
  maxOccupancy: number;
  overCapacityDays: number;
}

export interface AvailableSlotGrid {
  defaultCapacity: number;
  slots: AvailableSlot[];
}

export interface SaveAvailableSlotRequest {
  dayOfWeek: number;
  startTime: string;
  endTime: string;
  capacity: number | null;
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
}

export interface ApiError {
  message: string;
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
