import React, { createContext, useCallback, useContext, useState, useEffect, ReactNode } from 'react';
import { tokenStorage } from '../services/tokenStorage';
import { isAxiosError } from 'axios';
import { api } from '../services/api';

interface User {
  id: string;
  username: string;
  role: 'Student' | 'Admin';
  studentId?: string;
}

interface AuthContextType {
  user: User | null;
  token: string | null;
  isLoading: boolean;
  isAuthenticated: boolean;
  login: (username: string, password: string) => Promise<void>;
  logout: () => Promise<void>;
}

const AuthContext = createContext<AuthContextType | undefined>(undefined);

const TOKEN_KEY = 'vittanexo_auth_token';
const USER_KEY = 'vittanexo_user';

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(null);
  const [token, setToken] = useState<string | null>(null);
  const [isLoading, setIsLoading] = useState(true);

  const clearSession = useCallback(async () => {
    delete api.defaults.headers.common['Authorization'];
    setToken(null);
    setUser(null);
    await tokenStorage.removeItem(TOKEN_KEY);
    await tokenStorage.removeItem(USER_KEY);
  }, []);

  const loadStoredAuth = async () => {
    try {
      const storedToken = await tokenStorage.getItem(TOKEN_KEY);
      const storedUser = await tokenStorage.getItem(USER_KEY);

      if (storedToken && storedUser) {
        setToken(storedToken);
        setUser(JSON.parse(storedUser));
        api.defaults.headers.common['Authorization'] = `Bearer ${storedToken}`;
      }
    } catch (error) {
      console.error('Erro ao carregar auth:', error);
    } finally {
      setIsLoading(false);
    }
  };

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga inicial: o estado só muda depois do await, com a resposta
    loadStoredAuth();
  }, []);

  // Token salvo que a API recusa (expirado ou inválido): encerra a sessão e volta para o login.
  // A falha do próprio login (usuário ou senha errados) fica com a tela de login.
  useEffect(() => {
    const id = api.interceptors.response.use(undefined, async (error: unknown) => {
      if (
        isAxiosError(error) &&
        error.response?.status === 401 &&
        !error.config?.url?.includes('/api/auth/login')
      ) {
        await clearSession();
      }
      return Promise.reject(error);
    });
    return () => api.interceptors.response.eject(id);
  }, [clearSession]);

  const login = async (username: string, password: string) => {
    const response = await api.post('/api/auth/login', { username, password });
    const { token: newToken, user: userData } = response.data;

    await tokenStorage.setItem(TOKEN_KEY, newToken);
    await tokenStorage.setItem(USER_KEY, JSON.stringify(userData));

    setToken(newToken);
    setUser(userData);
    api.defaults.headers.common['Authorization'] = `Bearer ${newToken}`;
  };

  const logout = () => clearSession();

  return (
    <AuthContext.Provider
      value={{
        user,
        token,
        isLoading,
        isAuthenticated: !!token && !!user,
        login,
        logout,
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