import { useCallback, useEffect, useState } from 'react';
import { KeyRound, UserPlus, Users } from 'lucide-react';
import { api, Student, CreateStudentRequest, getErrorMessage } from '../services/api';
import { Alert, Badge, Button, Card, EmptyState, ErrorMessage, Input, Modal, PageHeader, PageSkeleton, useToast } from '../components';
import { useClientAccount } from '../contexts/ClientAccountContext';
import { formatCurrency, initials } from '../lib/format';

const EMPTY_FORM: CreateStudentRequest = {
  name: '',
  email: '',
  phone: '',
  weeklyFrequency: 2,
  monthlyAmount: 0,
  dueDay: 10,
  username: '',
  password: '',
};

// Mesmos limites e mensagem da API (Requisito 9.3).
const TEMP_PASSWORD_MIN = 6;
const TEMP_PASSWORD_MAX = 100;
const TEMP_PASSWORD_MESSAGE = 'A senha provisória deve ter de 6 a 100 caracteres';
const TEMP_PASSWORD_HINT = 'O aluno cria a própria senha no primeiro acesso.';

const isValidTemporaryPassword = (value: string) => value.length >= TEMP_PASSWORD_MIN && value.length <= TEMP_PASSWORD_MAX;

function StatusBadge({ active }: { active: boolean }) {
  return <Badge label={active ? 'Ativo' : 'Inativo'} tone={active ? 'success' : 'neutral'} />;
}

export default function ClientStudents() {
  const toast = useToast();
  const { account, refresh: refreshAccount } = useClientAccount();
  const [students, setStudents] = useState<Student[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');
  const [showModal, setShowModal] = useState(false);
  const [isSaving, setIsSaving] = useState(false);
  const [togglingId, setTogglingId] = useState<string | null>(null);
  const [formData, setFormData] = useState<CreateStudentRequest>(EMPTY_FORM);
  const [createPasswordError, setCreatePasswordError] = useState('');

  // Redefinição de senha (Requisitos 10.4 e 10.5)
  const [resetTarget, setResetTarget] = useState<Student | null>(null);
  const [resetPassword, setResetPassword] = useState('');
  const [resetError, setResetError] = useState('');
  const [isResetting, setIsResetting] = useState(false);

  const fetchStudents = useCallback(async () => {
    try {
      const response = await api.get('/api/students');
      setStudents(response.data);
      setError('');
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao carregar alunos'));
    } finally {
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga de dados: o estado só muda depois do await, com a resposta
    fetchStudents();
    // O limite pode ter mudado desde o login (o ADM edita o plano); recarrega a conta ao abrir a tela.
    refreshAccount();
  }, [fetchStudents, refreshAccount]);

  const retry = () => {
    setError('');
    fetchStudents();
  };

  /** Recarrega a lista e a contagem de alunos ativos depois de uma alteração. */
  const reload = () => {
    fetchStudents();
    refreshAccount();
  };

  const limitReached = !!account && account.activeStudents >= account.maxStudents;

  const openCreate = () => {
    setFormData(EMPTY_FORM);
    setCreatePasswordError('');
    setShowModal(true);
  };

  const handleCreateStudent = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!isValidTemporaryPassword(formData.password)) {
      setCreatePasswordError(TEMP_PASSWORD_MESSAGE);
      return;
    }
    setIsSaving(true);
    try {
      await api.post('/api/students', formData);
      setShowModal(false);
      setFormData(EMPTY_FORM);
      toast.success('Aluno cadastrado.');
    } catch (err) {
      toast.error(getErrorMessage(err, 'Erro ao criar aluno'));
    } finally {
      setIsSaving(false);
      reload();
    }
  };

  const handleToggleActive = async (studentId: string, isActive: boolean) => {
    setTogglingId(studentId);
    try {
      if (isActive) {
        await api.post(`/api/students/${studentId}/activate`);
      } else {
        await api.delete(`/api/students/${studentId}`);
      }
      toast.success(isActive ? 'Aluno ativado.' : 'Aluno desativado.');
    } catch (err) {
      toast.error(getErrorMessage(err, 'Erro ao atualizar aluno'));
    } finally {
      setTogglingId(null);
      reload();
    }
  };

  const openReset = (student: Student) => {
    setResetTarget(student);
    setResetPassword('');
    setResetError('');
  };

  const closeReset = () => {
    if (!isResetting) setResetTarget(null);
  };

  const handleResetPassword = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!resetTarget) return;
    if (!isValidTemporaryPassword(resetPassword)) {
      setResetError(TEMP_PASSWORD_MESSAGE);
      return;
    }
    setIsResetting(true);
    try {
      await api.put(`/api/students/${resetTarget.id}/password`, { temporaryPassword: resetPassword });
      toast.success(`Senha redefinida. ${resetTarget.name} deve entrar com a senha provisória e criar uma senha nova.`);
      setResetTarget(null);
      setResetPassword('');
    } catch (err) {
      setResetError(getErrorMessage(err, 'Erro ao redefinir a senha'));
    } finally {
      setIsResetting(false);
    }
  };

  const set = <K extends keyof CreateStudentRequest>(key: K, value: CreateStudentRequest[K]) => setFormData({ ...formData, [key]: value });

  const studentActions = (student: Student) => {
    // Reativar conta para o limite do plano (Requisito 4.2); desativar sempre é permitido.
    const blockedByLimit = !student.isActive && limitReached;
    return (
      <div className="flex items-center justify-end gap-1">
        <Button variant="tertiary" size="sm" onClick={() => openReset(student)} aria-label={`Redefinir senha de ${student.name}`}>
          <KeyRound className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
          Redefinir senha
        </Button>
        <Button
          variant={student.isActive ? 'tertiary' : 'secondary'}
          size="sm"
          loading={togglingId === student.id}
          disabled={blockedByLimit}
          title={blockedByLimit ? 'Limite de alunos do plano atingido' : undefined}
          onClick={() => handleToggleActive(student.id, !student.isActive)}
        >
          {student.isActive ? 'Desativar' : 'Ativar'}
        </Button>
      </div>
    );
  };

  const newButton = (
    <Button onClick={openCreate} disabled={limitReached} title={limitReached ? 'Limite de alunos do plano atingido' : undefined}>
      <UserPlus className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
      Novo aluno
    </Button>
  );

  const description = account
    ? `${account.activeStudents} de ${account.maxStudents} alunos ativos`
    : !isLoading && !error
      ? `${students.length} aluno(s) cadastrado(s)`
      : undefined;

  return (
    <div className="space-y-6">
      <PageHeader eyebrow="Alunos" title="Gestão de alunos" description={description} actions={newButton} />

      {limitReached && account && (
        <Alert tone="info">
          Limite de alunos do plano atingido ({account.maxStudents}). Fale com o suporte do VittaNexo para ampliar o plano.
        </Alert>
      )}

      {isLoading ? (
        <PageSkeleton stats={0} rows={5} label="Carregando alunos" />
      ) : error ? (
        <ErrorMessage message={error} onRetry={retry} />
      ) : students.length === 0 ? (
        <Card>
          <EmptyState
            icon={Users}
            title="Nenhum aluno"
            message="Cadastre o primeiro aluno do estúdio"
            actionLabel={limitReached ? undefined : 'Novo aluno'}
            onAction={limitReached ? undefined : openCreate}
          />
        </Card>
      ) : (
        <Card padding="none" className="overflow-hidden">
          {/* Tabela (telas grandes): com o menu lateral, as colunas e as duas ações só cabem a partir de xl */}
          <table className="hidden w-full text-body-sm xl:table">
            <thead>
              <tr className="border-b border-border-subtle/70 bg-surface-default/60 text-left text-caption uppercase tracking-wider text-text-secondary">
                <th scope="col" className="w-[36%] px-6 py-3 font-medium">Aluno</th>
                <th scope="col" className="px-3 py-3 font-medium">Frequência</th>
                <th scope="col" className="px-3 py-3 text-right font-medium">Mensalidade</th>
                <th scope="col" className="px-3 py-3 font-medium">Status</th>
                <th scope="col" className="px-6 py-3 text-right font-medium">
                  <span className="sr-only">Ações</span>
                </th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border-subtle/70">
              {students.map((student) => (
                <tr key={student.id} className="transition-colors hover:bg-surface-default/50">
                  {/* max-w-0 deixa o truncate agir: nomes longos não alargam a tabela */}
                  <td className="max-w-0 px-6 py-4">
                    <div className="flex items-center gap-3">
                      <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-brand-mint/60 text-caption font-bold text-brand-ink">
                        {initials(student.name)}
                      </span>
                      <div className="min-w-0">
                        <p className="truncate font-semibold text-text-primary">{student.name}</p>
                        <p className="truncate text-caption text-text-secondary">{student.email}</p>
                      </div>
                    </div>
                  </td>
                  <td className="tabular px-3 py-4 text-text-primary">{student.weeklyFrequency} aulas/semana</td>
                  <td className="tabular px-3 py-4 text-right text-text-primary">{formatCurrency(student.monthlyAmount)}</td>
                  <td className="px-3 py-4">
                    <StatusBadge active={student.isActive} />
                  </td>
                  <td className="px-6 py-4 text-right">{studentActions(student)}</td>
                </tr>
              ))}
            </tbody>
          </table>

          {/* Lista (celular, tablet e notebook pequeno) */}
          <ul className="divide-y divide-border-subtle/70 xl:hidden">
            {students.map((student) => (
              <li key={student.id} className="p-5">
                <div className="flex items-start justify-between gap-3">
                  <div className="min-w-0">
                    <p className="truncate font-semibold text-text-primary">{student.name}</p>
                    <p className="truncate text-caption text-text-secondary">{student.email}</p>
                  </div>
                  <StatusBadge active={student.isActive} />
                </div>
                <p className="tabular mt-3 text-body-sm text-text-secondary">
                  {student.weeklyFrequency} aulas/semana · {formatCurrency(student.monthlyAmount)}
                </p>
                <div className="mt-2 -mr-2">{studentActions(student)}</div>
              </li>
            ))}
          </ul>
        </Card>
      )}

      <Modal
        open={showModal}
        onClose={() => setShowModal(false)}
        title="Novo aluno"
        description="O aluno entra com o usuário e a senha provisória definidos aqui."
        footer={
          <>
            <Button variant="secondary" onClick={() => setShowModal(false)} disabled={isSaving}>
              Cancelar
            </Button>
            <Button type="submit" form="novo-aluno" loading={isSaving}>
              Criar
            </Button>
          </>
        }
      >
        <form id="novo-aluno" onSubmit={handleCreateStudent} className="space-y-5">
          <fieldset className="space-y-4">
            <legend className="mb-1 text-caption font-semibold uppercase tracking-[0.12em] text-text-secondary">Dados pessoais</legend>
            <Input label="Nome" value={formData.name} onChange={(e) => set('name', e.target.value)} required />
            <Input label="E-mail" type="email" value={formData.email} onChange={(e) => set('email', e.target.value)} required />
            <Input label="Telefone" value={formData.phone || ''} onChange={(e) => set('phone', e.target.value)} />
          </fieldset>

          <fieldset className="space-y-4 border-t border-border-subtle/70 pt-5">
            <legend className="mb-1 text-caption font-semibold uppercase tracking-[0.12em] text-text-secondary">Plano</legend>
            <div className="grid grid-cols-2 gap-4">
              <Input
                label="Frequência semanal"
                type="number"
                value={String(formData.weeklyFrequency)}
                onChange={(e) => set('weeklyFrequency', Number(e.target.value))}
                required
              />
              <Input label="Dia de vencimento" type="number" value={String(formData.dueDay)} onChange={(e) => set('dueDay', Number(e.target.value))} required />
            </div>
            <Input
              label="Valor mensal"
              type="number"
              value={String(formData.monthlyAmount)}
              onChange={(e) => set('monthlyAmount', Number(e.target.value))}
              required
            />
          </fieldset>

          <fieldset className="space-y-4 border-t border-border-subtle/70 pt-5">
            <legend className="mb-1 text-caption font-semibold uppercase tracking-[0.12em] text-text-secondary">Acesso</legend>
            <Input label="Usuário" value={formData.username} onChange={(e) => set('username', e.target.value)} autoComplete="off" required />
            <Input
              label="Senha provisória"
              type="password"
              value={formData.password}
              onChange={(e) => {
                set('password', e.target.value);
                setCreatePasswordError('');
              }}
              autoComplete="new-password"
              maxLength={TEMP_PASSWORD_MAX}
              hint={TEMP_PASSWORD_HINT}
              error={createPasswordError || undefined}
              required
            />
          </fieldset>
        </form>
      </Modal>

      <Modal
        open={!!resetTarget}
        onClose={closeReset}
        size="sm"
        title={resetTarget ? `Redefinir senha de ${resetTarget.name}` : 'Redefinir senha'}
        description="Defina uma senha provisória. No próximo acesso, o aluno cria uma senha nova."
        footer={
          <>
            <Button variant="secondary" onClick={closeReset} disabled={isResetting}>
              Cancelar
            </Button>
            <Button type="submit" form="redefinir-senha-aluno" loading={isResetting}>
              Redefinir senha
            </Button>
          </>
        }
      >
        <form id="redefinir-senha-aluno" onSubmit={handleResetPassword} noValidate>
          <Input
            label="Senha provisória"
            type="password"
            value={resetPassword}
            onChange={(e) => {
              setResetPassword(e.target.value);
              setResetError('');
            }}
            autoComplete="new-password"
            maxLength={TEMP_PASSWORD_MAX}
            hint={TEMP_PASSWORD_HINT}
            error={resetError || undefined}
            required
          />
        </form>
      </Modal>
    </div>
  );
}
