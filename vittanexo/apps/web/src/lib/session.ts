/**
 * Sessão guardada no navegador, compartilhada pelo AuthContext e pelo interceptador da API.
 * O token continua no localStorage, como antes desta entrega.
 */

export type UserRole = 'Admin' | 'Client' | 'Student';

export interface SessionUser {
  id: string;
  username: string;
  role: UserRole;
  isActive?: boolean;
  studentId?: string;
  clientId?: string;
}

export interface StoredSession {
  token: string;
  user: SessionUser;
  mustChangePassword: boolean;
}

const TOKEN_KEY = 'vittanexo_auth_token';
const USER_KEY = 'vittanexo_user';
const MUST_CHANGE_KEY = 'vittanexo_must_change_password';
const LOGIN_NOTICE_KEY = 'vittanexo_login_notice';

export function readSession(): StoredSession | null {
  try {
    const token = localStorage.getItem(TOKEN_KEY);
    const storedUser = localStorage.getItem(USER_KEY);
    if (!token || !storedUser) return null;
    const user = JSON.parse(storedUser) as SessionUser;
    return { token, user, mustChangePassword: localStorage.getItem(MUST_CHANGE_KEY) === '1' };
  } catch (error) {
    console.error('Erro ao carregar a sessão:', error);
    return null;
  }
}

export function writeSession(session: StoredSession): void {
  localStorage.setItem(TOKEN_KEY, session.token);
  localStorage.setItem(USER_KEY, JSON.stringify(session.user));
  setStoredMustChangePassword(session.mustChangePassword);
}

export function clearSession(): void {
  localStorage.removeItem(TOKEN_KEY);
  localStorage.removeItem(USER_KEY);
  localStorage.removeItem(MUST_CHANGE_KEY);
}

export function setStoredMustChangePassword(value: boolean): void {
  if (value) localStorage.setItem(MUST_CHANGE_KEY, '1');
  else localStorage.removeItem(MUST_CHANGE_KEY);
}

/** Mensagem mostrada uma única vez na tela de login (ex.: Cliente desativado). */
export function setLoginNotice(message: string): void {
  sessionStorage.setItem(LOGIN_NOTICE_KEY, message);
}

export function peekLoginNotice(): string {
  return sessionStorage.getItem(LOGIN_NOTICE_KEY) ?? '';
}

export function clearLoginNotice(): void {
  sessionStorage.removeItem(LOGIN_NOTICE_KEY);
}

/** Tela inicial de cada perfil. */
export function homePath(role: UserRole | undefined): string {
  return role === 'Admin' ? '/admin' : '/dashboard';
}

/** Nome do perfil mostrado ao usuário. */
export function roleLabel(role: UserRole | undefined): string {
  if (role === 'Admin') return 'ADM';
  if (role === 'Client') return 'Cliente';
  return 'Aluno';
}
