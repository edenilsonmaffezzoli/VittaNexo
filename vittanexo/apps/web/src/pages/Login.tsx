import { useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router';
import { Lock, UserRound } from 'lucide-react';
import { getErrorMessage } from '../services/api';
import { clearLoginNotice, homePath, peekLoginNotice } from '../lib/session';
import { useAuth } from '../contexts/AuthContext';
import { Alert, Button, Input } from '../components';
import { AuthShell } from '../components/AuthShell';

export default function Login() {
  const navigate = useNavigate();
  const { login } = useAuth();

  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [isLoading, setIsLoading] = useState(false);
  // Mensagem deixada pelo interceptador quando a sessão foi encerrada (ex.: Cliente desativado).
  const [error, setError] = useState(peekLoginNotice);

  useEffect(() => {
    clearLoginNotice();
  }, []);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();

    if (!username.trim() || !password.trim()) {
      setError('Por favor, preencha todos os campos');
      return;
    }

    setIsLoading(true);
    setError('');

    try {
      // A API devolve 403 com a mensagem para Cliente inativo e Aluno de Cliente inativo.
      const session = await login(username, password);
      navigate(session.mustChangePassword ? '/change-password' : homePath(session.user.role), { replace: true });
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao fazer login. Verifique suas credenciais.'));
    } finally {
      setIsLoading(false);
    }
  };

  return (
    <AuthShell title="Entrar" description="Use o usuário e a senha fornecidos pelo seu estúdio.">
      <form onSubmit={handleSubmit} className="space-y-5" noValidate>
        <Input
          label="Usuário"
          value={username}
          onChange={(e) => {
            setUsername(e.target.value);
            setError('');
          }}
          autoCapitalize="none"
          autoCorrect="off"
          autoComplete="username"
          placeholder="Seu nome de usuário"
          leading={<UserRound className="h-[18px] w-[18px]" strokeWidth={1.75} />}
        />

        <div>
          <Input
            label="Senha"
            type="password"
            value={password}
            onChange={(e) => {
              setPassword(e.target.value);
              setError('');
            }}
            autoComplete="current-password"
            placeholder="Sua senha"
            leading={<Lock className="h-[18px] w-[18px]" strokeWidth={1.75} />}
          />
          <div className="mt-2 flex justify-end">
            <Link to="/forgot-password" className="rounded-sm text-body-sm font-medium text-text-link hover:underline">
              Esqueci minha senha
            </Link>
          </div>
        </div>

        {error && <Alert tone="error">{error}</Alert>}

        <Button type="submit" size="lg" fullWidth loading={isLoading}>
          Entrar
        </Button>
      </form>

      <div className="mt-10 rounded-md border border-dashed border-border-subtle bg-white/60 p-4">
        <p className="text-caption font-semibold uppercase tracking-[0.12em] text-text-secondary">Ambiente de demonstração</p>
        <dl className="mt-2 grid grid-cols-[auto_1fr] gap-x-3 gap-y-1 text-body-sm">
          <dt className="text-text-secondary">ADM</dt>
          <dd className="font-mono text-text-primary">usuarioadm / senhaadm</dd>
          <dt className="text-text-secondary">Cliente</dt>
          <dd className="font-mono text-text-primary">clientedemo / senhacliente</dd>
          <dt className="text-text-secondary">Aluno</dt>
          <dd className="font-mono text-text-primary">usuarioteste / senhateste</dd>
        </dl>
      </div>
    </AuthShell>
  );
}
