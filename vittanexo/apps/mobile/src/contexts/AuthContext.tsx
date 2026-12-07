import React, { createContext, useCallback, useContext, useState, useEffect, useRef, ReactNode } from 'react';
import { tokenStorage } from '../services/tokenStorage';
import { isAxiosError } from 'axios';
import { ACCOUNT_ERROR_CODES, api, getErrorCode, LoginResponse, UserFacingError, UserRole } from '../services/api';

interface User {
  id: string;
  username: string;
  role: UserRole;
  studentId?: string;
  clientId?: string;
}

/** Sessão guardada no aparelho: usuário e a indicação de troca obrigatória de senha. */
interface StoredUser extends User {
  mustChangePassword?: boolean;
}

interface AuthContextType {
  user: User | null;
  token: string | null;
  isLoading: boolean;
  isAuthenticated: boolean;
  /** Verdadeiro enquanto o usuário precisa criar uma senha nova (senha provisória). */
  mustChangePassword: boolean;
  /** Aviso para a tela de login quando a API encerra a sessão (ex.: Cliente desativado). */
  sessionNotice: string | null;
  clearSessionNotice: () => void;
  login: (username: string, password: string) => Promise<void>;
  logout: () => Promise<void>;
  /** Troca a sessão pela de uma resposta de login (ex.: depois da troca de senha). */
  updateSession: (response: LoginResponse) => Promise<void>;
  /** Troca a senha do usuário e passa a usar o token novo devolvido pela API. */
  changePassword: (currentPassword: string, newPassword: string) => Promise<void>;
}

const AuthContext = createContext<AuthContextType | undefined>(undefined);

const TOKEN_KEY = 'vittanexo_auth_token';
const USER_KEY = 'vittanexo_user';

/** O ADM usa só o Portal (Requisito 14.5). */
export const ADMIN_REFUSED_MESSAGE = 'O ADM usa o portal do VittaNexo';

const toUser = (data: LoginResponse['user'], clientId?: string | null): User => ({
  id: data.id,
  username: data.username,
  role: data.role,
  studentId: data.studentId ?? undefined,
  clientId: data.clientId ?? clientId ?? undefined,
});

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(null);
  const [token, setToken] = useState<string | null>(null);
  const [mustChangePassword, setMustChangePassword] = useState(false);
  const [sessionNotice, setSessionNotice] = useState<string | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  // Sessão atual para o interceptador regravá-la sem depender do render.
  const sessionRef = useRef<{ token: string; user: User } | null>(null);

  const clearSession = useCallback(async () => {
    delete api.defaults.headers.common['Authorization'];
    sessionRef.current = null;
    setToken(null);
    setUser(null);
    setMustChangePassword(false);
    await tokenStorage.removeItem(TOKEN_KEY);
    await tokenStorage.removeItem(USER_KEY);
  }, []);

  const saveSession = useCallback(async (newToken: string, newUser: User, mustChange: boolean) => {
    const stored: StoredUser = { ...newUser, mustChangePassword: mustChange };
    await tokenStorage.setItem(TOKEN_KEY, newToken);
    await tokenStorage.setItem(USER_KEY, JSON.stringify(stored));

    api.defaults.headers.common['Authorization'] = `Bearer ${newToken}`;
    sessionRef.current = { token: newToken, user: newUser };
    setToken(newToken);
    setUser(newUser);
    setMustChangePassword(mustChange);
  }, []);

  const loadStoredAuth = useCallback(async () => {
    try {
      const storedToken = await tokenStorage.getItem(TOKEN_KEY);
      const storedUser = await tokenStorage.getItem(USER_KEY);

      if (storedToken && storedUser) {
        const { mustChangePassword: storedMustChange, ...parsed } = JSON.parse(storedUser) as StoredUser;
        // Sessão antiga de ADM (de antes da separação dos perfis): o ADM não usa o App.
        if (parsed.role === 'Admin') {
          await clearSession();
        } else {
          sessionRef.current = { token: storedToken, user: parsed };
          setToken(storedToken);
          setUser(parsed);
          setMustChangePassword(!!storedMustChange);
          api.defaults.headers.common['Authorization'] = `Bearer ${storedToken}`;
        }
      }
    } catch (error) {
      console.error('Erro ao carregar auth:', error);
    } finally {
      setIsLoading(false);
    }
  }, [clearSession]);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga inicial: o estado só muda depois do await, com a resposta
    loadStoredAuth();
  }, [loadStoredAuth]);

  // Respostas de conta da API:
  // - 401 (token expirado, inválido ou de antes de uma redefinição de senha): encerra a sessão.
  // - 403 CLIENTE_INATIVO: encerra a sessão e guarda a mensagem para a tela de login.
  // - 403 TROCA_DE_SENHA_OBRIGATORIA: marca a troca obrigatória; a navegação leva à tela de senha nova.
  // A falha do próprio login (usuário ou senha errados, Cliente inativo) fica com a tela de login.
  useEffect(() => {
    const id = api.interceptors.response.use(undefined, async (error: unknown) => {
      if (!isAxiosError(error) || error.config?.url?.includes('/api/auth/login')) {
        return Promise.reject(error);
      }

      const status = error.response?.status;
      const code = getErrorCode(error);

      if (status === 401) {
        await clearSession();
      } else if (status === 403 && code === ACCOUNT_ERROR_CODES.clientInactive) {
        const data = error.response?.data as { message?: string } | undefined;
        setSessionNotice(data?.message || 'Acesso desativado.');
        await clearSession();
      } else if (status === 403 && code === ACCOUNT_ERROR_CODES.mustChangePassword) {
        const current = sessionRef.current;
        if (current) {
          await saveSession(current.token, current.user, true);
        }
      }
      return Promise.reject(error);
    });
    return () => api.interceptors.response.eject(id);
  }, [clearSession, saveSession]);

  const updateSession = useCallback(
    async (response: LoginResponse) => {
      const nextUser = toUser(response.user, response.clientId);
      if (nextUser.role === 'Admin') {
        await clearSession();
        throw new UserFacingError(ADMIN_REFUSED_MESSAGE);
      }
      await saveSession(response.token, nextUser, !!response.mustChangePassword);
    },
    [clearSession, saveSession]
  );

  const login = async (username: string, password: string) => {
    setSessionNotice(null);
    const response = await api.post<LoginResponse>('/api/auth/login', { username, password });
    // O ADM é recusado aqui, sem gravar a sessão no aparelho.
    await updateSession(response.data);
  };

  const changePassword = async (currentPassword: string, newPassword: string) => {
    const response = await api.post<LoginResponse>('/api/auth/change-password', { currentPassword, newPassword });
    await updateSession(response.data);
  };

  const logout = () => clearSession();

  const clearSessionNotice = useCallback(() => setSessionNotice(null), []);

  return (
    <AuthContext.Provider
      value={{
        user,
        token,
        isLoading,
        isAuthenticated: !!token && !!user,
        mustChangePassword,
        sessionNotice,
        clearSessionNotice,
        login,
        logout,
        updateSession,
        changePassword,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth() {
  const context = useContext(AuthContext);
  if (context === undefined) {
    throw new Error('useAuth must be used within an AuthProvider');
  }
  return context;
}
