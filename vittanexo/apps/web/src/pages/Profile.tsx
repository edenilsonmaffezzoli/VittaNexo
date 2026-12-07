import { useCallback, useEffect, useState } from 'react';
import { useNavigate } from 'react-router';
import { ChevronRight, KeyRound, LogOut } from 'lucide-react';
import { useAuth } from '../contexts/AuthContext';
import { api, Student, getErrorMessage } from '../services/api';
import { Badge, Card, ConfirmDialog, ErrorMessage, Logo, PageHeader, PageSkeleton } from '../components';
import { formatCurrency, initials } from '../lib/format';

export default function Profile() {
  const navigate = useNavigate();
  const { user, logout } = useAuth();

  const [student, setStudent] = useState<Student | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');
  const [confirmLogout, setConfirmLogout] = useState(false);

  const fetchStudent = useCallback(async () => {
    try {
      const response = await api.get('/api/students/me');
      setStudent(response.data);
      setError('');
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao carregar perfil'));
    } finally {
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga de dados: o estado só muda depois do await, com a resposta
    fetchStudent();
  }, [fetchStudent]);

  const retry = () => {
    setError('');
    fetchStudent();
  };

  const handleLogout = () => {
    logout();
    navigate('/login');
  };

  if (isLoading) return <PageSkeleton stats={0} rows={3} label="Carregando perfil" />;
  if (error) return <ErrorMessage message={error} onRetry={retry} />;

  const displayName = student?.name || user?.username;
  const info = student
    ? [
        ['Frequência semanal', `${student.weeklyFrequency} aulas`],
        ['Valor mensal', formatCurrency(student.monthlyAmount)],
        ['Vencimento', `Dia ${student.dueDay}`],
        ['Telefone', student.phone || 'Não cadastrado'],
      ]
    : [];

  return (
    <div className="space-y-6">
      <PageHeader eyebrow="Conta" title="Meu perfil" />

      <Card className="flex flex-col items-center gap-5 text-center sm:flex-row sm:text-left">
        <span className="flex h-20 w-20 shrink-0 items-center justify-center rounded-full bg-brand-ink font-display text-[28px] font-bold text-white ring-4 ring-brand-mint/60">
          {initials(displayName)}
        </span>
        <div className="min-w-0">
          <h2 className="truncate text-heading text-text-primary">{displayName}</h2>
          <p className="mt-0.5 truncate text-body-sm text-text-secondary">{student?.email || user?.username}</p>
          <div className="mt-3">
            <Badge label={user?.role === 'Admin' ? 'Administrador' : 'Aluno'} tone="brand" />
          </div>
        </div>
      </Card>

      <div className="grid gap-6 lg:grid-cols-[minmax(0,1.4fr)_minmax(0,1fr)]">
        {student && (
          <Card>
            <h3 className="text-heading text-text-primary">Informações do aluno</h3>
            <dl className="mt-4 divide-y divide-border-subtle/70">
              {info.map(([label, value]) => (
                <div key={label} className="flex items-center justify-between gap-4 py-3">
                  <dt className="text-body-sm text-text-secondary">{label}</dt>
                  <dd className="tabular text-body-sm font-medium text-text-primary">{value}</dd>
                </div>
              ))}
            </dl>
          </Card>
        )}

        <Card>
          <h3 className="text-heading text-text-primary">Conta</h3>
          <div className="mt-3 space-y-1">
            <button
              type="button"
              className="flex h-12 w-full items-center gap-3 rounded-md px-3 text-left text-body-sm font-medium text-text-primary transition-colors hover:bg-surface-default"
            >
              <KeyRound className="h-[18px] w-[18px] text-text-secondary" strokeWidth={1.75} aria-hidden="true" />
              <span className="flex-1">Alterar senha</span>
              <ChevronRight className="h-4 w-4 text-text-secondary" strokeWidth={1.75} aria-hidden="true" />
            </button>
            <button
              type="button"
              onClick={() => setConfirmLogout(true)}
              className="flex h-12 w-full items-center gap-3 rounded-md px-3 text-left text-body-sm font-medium text-state-error transition-colors hover:bg-state-error/5"
            >
              <LogOut className="h-[18px] w-[18px]" strokeWidth={1.75} aria-hidden="true" />
              <span className="flex-1">Sair</span>
            </button>
          </div>
        </Card>
      </div>

      <footer className="flex flex-col items-center gap-2 pt-6 text-center">
        <Logo variant="horizontal" width={120} />
        <p className="text-caption text-text-secondary">Versão 1.0.0 · © {new Date().getFullYear()} VittaNexo</p>
      </footer>

      <ConfirmDialog
        open={confirmLogout}
        title="Sair da conta?"
        message="Tem certeza que deseja sair?"
        confirmLabel="Sair"
        onConfirm={handleLogout}
        onCancel={() => setConfirmLogout(false)}
      />
    </div>
  );
}
