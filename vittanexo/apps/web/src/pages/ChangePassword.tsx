import { useNavigate } from 'react-router';
import { LogOut } from 'lucide-react';
import { useAuth } from '../contexts/AuthContext';
import { LoginResponse } from '../services/api';
import { homePath } from '../lib/session';
import { Button, ChangePasswordForm, useToast } from '../components';
import { AuthShell } from '../components/AuthShell';

/**
 * Tela de criação de senha nova, exigida enquanto houver troca obrigatória (senha provisória
 * definida pelo ADM ou pelo Cliente). As demais telas ficam bloqueadas até a troca.
 */
export default function ChangePassword() {
  const navigate = useNavigate();
  const toast = useToast();
  const { user, logout, updateSession } = useAuth();

  const handleSuccess = (response: LoginResponse) => {
    updateSession(response);
    toast.success('Senha criada. Use a nova senha nos próximos acessos.');
    navigate(homePath(response.user.role), { replace: true });
  };

  const handleLogout = () => {
    logout();
    navigate('/login', { replace: true });
  };

  return (
    <AuthShell title="Crie uma senha nova" description="Você entrou com uma senha provisória. Crie a sua própria senha para continuar.">
      {user?.username && (
        <p className="-mt-4 mb-6 text-body-sm text-text-secondary">
          Usuário: <span className="font-mono text-text-primary">{user.username}</span>
        </p>
      )}

      <ChangePasswordForm currentLabel="Senha provisória" submitLabel="Criar senha" onSuccess={handleSuccess} />

      <div className="mt-6 border-t border-border-subtle/70 pt-6">
        <Button variant="secondary" size="lg" fullWidth onClick={handleLogout}>
          <LogOut className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
          Sair
        </Button>
      </div>
    </AuthShell>
  );
}
