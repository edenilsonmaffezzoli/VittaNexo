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

export interface CreateSchedulingRequest {
  studentId: string;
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

/** Mensagem de erro devolvida pela API, ou `fallback`. */
export function getErrorMessage(error: unknown, fallback: string): string {
  if (isAxiosError<ApiError>(error)) {
    return error.response?.data?.message || fallback;
  }
  return fallback;
}