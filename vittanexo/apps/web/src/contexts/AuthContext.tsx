import { createContext, useContext, useState, ReactNode } from 'react';
import { api, LoginResponse } from '../services/api';
import { clearSession, readSession, SessionUser, StoredSession, UserRole, writeSession } from '../lib/session';

export type { UserRole };
export type User = SessionUser;

interface AuthContextType {
  user: User | null;
  token: string | null;
  /** Usuário com senha provisória: precisa criar a senha nova antes de usar o sistema. */
  mustChangePassword: boolean;
  /** Cliente do usuário (Cliente e Aluno); nulo para o ADM. */
  clientId: string | null;
  isLoading: boolean;
  isAuthenticated: boolean;
  login: (username: string, password: string) => Promise<LoginResponse>;
  /** Troca o token e os dados do usuário, por exemplo depois da troca de senha. */
  updateSession: (response: LoginResponse) => void;
  logout: () => void;
}

const AuthContext = createContext<AuthContextType | undefined>(undefined);

function toSession(response: LoginResponse): StoredSession {
  const clientId = response.clientId ?? response.user.clientId ?? undefined;
  return {
    token: response.token,
    user: { ...response.user, clientId },
    mustChangePassword: !!response.mustChangePassword,
  };
}

/** Sessão salva no navegador. A leitura é síncrona, então entra direto no estado inicial. */
function readStoredSession(): StoredSession | null {
  const session = readSession();
  if (session) {
    api.defaults.headers.common['Authorization'] = `Bearer ${session.token}`;
  }
  return session;
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<StoredSession | null>(readStoredSession);
  // Mantido no contrato do contexto: a sessão já está disponível no primeiro render.
  const isLoading = false;

  const updateSession = (response: LoginResponse) => {
    const next = toSession(response);
    // Usar localStorage para o token (em produção, considerar cookies seguros)
    writeSession(next);
    api.defaults.headers.common['Authorization'] = `Bearer ${next.token}`;
    setSession(next);
  };

  const login = async (username: string, password: string) => {
    const response = await api.post<LoginResponse>('/api/auth/login', { username, password });
    updateSession(response.data);
    return response.data;
  };

  const logout = () => {
    clearSession();
    delete api.defaults.headers.common['Authorization'];
    setSession(null);
  };

  return (
    <AuthContext.Provider
      value={{
        user: session?.user ?? null,
        token: session?.token ?? null,
        mustChangePassword: session?.mustChangePassword ?? false,
        clientId: session?.user.clientId ?? null,
        isLoading,
        isAuthenticated: !!session,
        login,
        updateSession,
        logout,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
}

// eslint-disable-next-line react-refresh/only-export-components -- hook do próprio contexto
export function useAuth() {
  const context = useContext(AuthContext);
  if (context === undefined) {
    throw new Error('useAuth must be used within an AuthProvider');
  }
  return context;
}
