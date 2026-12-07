import { api, ClientInvoice, ClientSituation } from './api';

// Chamadas e tipos das telas do ADM (perfil Admin da API).

export type DashboardMonths = 6 | 12;

export interface DashboardRevenueMonth {
  year: number;
  month: number;
  expected: number;
  received: number;
}

export interface DashboardSituations {
  emDia: number;
  emAberto: number;
  atrasado: number;
}

export interface DashboardUsage {
  clientId: string;
  tradeName: string;
  activeStudents: number;
  maxStudents: number;
  /** Alunos ativos sobre o limite, em percentual com uma casa decimal. */
  percent: number;
}

export interface DashboardOverdue {
  clientId: string;
  tradeName: string;
  amount: number;
  daysOverdue: number;
}

/** Resposta de GET /api/admin/dashboard. */
export interface AdminDashboard {
  activeClients: number;
  receivedThisMonth: number;
  expectedThisMonth: number;
  overdueAmount: number;
  overdueClients: number;
  /** Um item por mês do período, do mais antigo para o mais recente. */
  revenue: DashboardRevenueMonth[];
  situations: DashboardSituations;
  /** Ordenado do maior percentual de uso para o menor. */
  usage: DashboardUsage[];
  /** Ordenado do maior número de dias de atraso para o menor. */
  overdue: DashboardOverdue[];
}

export interface EnsureCurrentMonthResult {
  year: number;
  month: number;
  created: number;
}

export async function fetchAdminDashboard(months: DashboardMonths): Promise<AdminDashboard> {
  const response = await api.get<AdminDashboard>('/api/admin/dashboard', { params: { months } });
  return response.data;
}

export async function ensureCurrentMonthInvoices(): Promise<EnsureCurrentMonthResult> {
  const response = await api.post<EnsureCurrentMonthResult>('/api/admin/invoices/ensure-current-month');
  return response.data;
}

// ---------- Clientes ----------

/** Item de GET /api/admin/clients. */
export interface ClientListItem {
  id: string;
  tradeName: string;
  contactName: string;
  email: string;
  username: string;
  activeStudents: number;
  maxStudents: number;
  planAmount: number;
  dueDay: number;
  situation: ClientSituation;
  isActive: boolean;
  overdueAmount: number;
}

/** Resposta de GET /api/admin/clients/{id}, POST e PUT. Faturas do mais recente para o mais antigo. */
export interface ClientDetail {
  id: string;
  tradeName: string;
  legalName: string | null;
  /** Só dígitos (CPF ou CNPJ). */
  document: string | null;
  contactName: string;
  email: string;
  phone: string | null;
  city: string | null;
  state: string | null;
  notes: string | null;
  maxStudents: number;
  planAmount: number;
  dueDay: number;
  defaultSlotCapacity: number;
  isActive: boolean;
  createdAt: string;
  updatedAt: string | null;
  username: string;
  activeStudents: number;
  situation: ClientSituation;
  overdueAmount: number;
  invoices: ClientInvoice[];
}

/** Dados_do_Cliente enviados no cadastro e na edição. */
export interface ClientDataRequest {
  tradeName: string;
  legalName?: string | null;
  document?: string | null;
  contactName: string;
  email: string;
  phone?: string | null;
  city?: string | null;
  state?: string | null;
  notes?: string | null;
  maxStudents: number;
  planAmount: number;
  dueDay: number;
}

export interface CreateClientRequest extends ClientDataRequest {
  username: string;
  temporaryPassword: string;
}

export type UpdateClientRequest = ClientDataRequest;

export async function fetchClients(): Promise<ClientListItem[]> {
  const response = await api.get<ClientListItem[]>('/api/admin/clients');
  return response.data;
}

export async function fetchClient(id: string): Promise<ClientDetail> {
  const response = await api.get<ClientDetail>(`/api/admin/clients/${id}`);
  return response.data;
}

export async function createClient(request: CreateClientRequest): Promise<ClientDetail> {
  const response = await api.post<ClientDetail>('/api/admin/clients', request);
  return response.data;
}

export async function updateClient(id: string, request: UpdateClientRequest): Promise<ClientDetail> {
  const response = await api.put<ClientDetail>(`/api/admin/clients/${id}`, request);
  return response.data;
}

/** Desativa o Cliente: ele e os Alunos dele perdem o acesso (Requisito 3.1). */
export async function deactivateClient(id: string): Promise<ClientDetail> {
  const response = await api.post<ClientDetail>(`/api/admin/clients/${id}/deactivate`);
  return response.data;
}

/** Reativa o Cliente e os Alunos ativos dele (Requisito 3.5). */
export async function activateClient(id: string): Promise<ClientDetail> {
  const response = await api.post<ClientDetail>(`/api/admin/clients/${id}/activate`);
  return response.data;
}

/** Redefine a senha do Cliente com uma senha provisória (Requisito 11.1). Responde 204. */
export async function resetClientPassword(id: string, temporaryPassword: string): Promise<void> {
  await api.put(`/api/admin/clients/${id}/password`, { temporaryPassword });
}

// ---------- Mensalidades da plataforma ----------

export interface RegisterInvoicePaymentRequest {
  /** AAAA-MM-DD */
  paidAt: string;
  paidAmount: number;
  paymentMethod: string;
  observation?: string | null;
}

export async function registerInvoicePayment(invoiceId: string, request: RegisterInvoicePaymentRequest): Promise<ClientInvoice> {
  const response = await api.post<ClientInvoice>(`/api/admin/invoices/${invoiceId}/payment`, request);
  return response.data;
}

export async function undoInvoicePayment(invoiceId: string): Promise<ClientInvoice> {
  const response = await api.delete<ClientInvoice>(`/api/admin/invoices/${invoiceId}/payment`);
  return response.data;
}
