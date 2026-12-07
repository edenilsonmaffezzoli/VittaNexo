import { createContext, ReactNode, useCallback, useContext, useEffect, useRef, useState } from 'react';
import { api, ClientAccount } from '../services/api';
import { useAuth } from './AuthContext';

interface ClientAccountContextType {
  /** Conta do Cliente logado (GET /api/client/me); nula para os outros perfis ou antes de carregar. */
  account: ClientAccount | null;
  /** Recarrega a conta, por exemplo depois de cadastrar, ativar ou desativar um aluno. */
  refresh: () => Promise<void>;
}

const ClientAccountContext = createContext<ClientAccountContextType | undefined>(undefined);

/**
 * Carrega a conta do Cliente uma vez por sessão (por token) e a compartilha entre o aviso de
 * atraso do Layout e a tela de Alunos. Fica fora das rotas para não recarregar a cada navegação.
 */
export function ClientAccountProvider({ children }: { children: ReactNode }) {
  const { user, token, mustChangePassword } = useAuth();
  const enabled = user?.role === 'Client' && !mustChangePassword && !!token;
  // A conta fica associada ao token que a buscou; trocar de sessão descarta a anterior sem efeito extra.
  const [loaded, setLoaded] = useState<{ token: string; account: ClientAccount } | null>(null);
  const tokenRef = useRef(token);
  useEffect(() => {
    tokenRef.current = token;
  });

  // Chamadas simultâneas (carga inicial e abertura da tela de Alunos) compartilham a mesma requisição.
  const inFlight = useRef<{ token: string; promise: Promise<void> } | null>(null);

  const load = useCallback((forToken: string): Promise<void> => {
    if (inFlight.current?.token === forToken) {
      return inFlight.current.promise;
    }
    const promise = (async () => {
      try {
        const response = await api.get<ClientAccount>('/api/client/me');
        // Ignora a resposta se a sessão mudou enquanto a requisição estava em andamento.
        if (tokenRef.current === forToken) {
          setLoaded({ token: forToken, account: response.data });
        }
      } catch {
        // Sem a conta, a tela segue sem o aviso e sem o limite; os erros de sessão já são tratados pelo interceptador.
      } finally {
        inFlight.current = null;
      }
    })();
    inFlight.current = { token: forToken, promise };
    return promise;
  }, []);

  useEffect(() => {
    if (enabled && token) {
      load(token);
    }
  }, [enabled, token, load]);

  const refresh = useCallback(async () => {
    if (enabled && token) {
      await load(token);
    }
  }, [enabled, token, load]);

  const account = enabled && loaded && loaded.token === token ? loaded.account : null;

  return <ClientAccountContext.Provider value={{ account, refresh }}>{children}</ClientAccountContext.Provider>;
}

// eslint-disable-next-line react-refresh/only-export-components -- hook do próprio contexto
export function useClientAccount() {
  const context = useContext(ClientAccountContext);
  if (context === undefined) {
    throw new Error('useClientAccount must be used within a ClientAccountProvider');
  }
  return context;
}
