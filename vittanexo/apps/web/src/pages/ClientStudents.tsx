import { useCallback, useEffect, useRef, useState } from 'react';
import clsx from 'clsx';
import { KeyRound, Pencil, UserPlus, Users } from 'lucide-react';
import { api, Student, StudentEnrollment, CreateStudentRequest, UpdateStudentRequest, getErrorMessage } from '../services/api';
import { fetchActivities } from '../services/activities';
import { Alert, Badge, Button, Card, EmptyState, ErrorMessage, Input, Modal, PageHeader, PageSkeleton, useToast } from '../components';
import { EnrollmentsField } from '../components/EnrollmentsField';
import { useClientAccount } from '../contexts/ClientAccountContext';
import { formatCurrency, initials } from '../lib/format';
import { EnrollmentRow, buildEnrollmentRows, isEnrollmentMessage, toEnrollmentRequests } from '../lib/enrollments';

const EMPTY_FORM: CreateStudentRequest = {
  name: '',
  email: '',
  phone: '',
  monthlyAmount: 0,
  dueDay: 10,
  username: '',
  password: '',
};

/** Dados do Aluno editáveis no modal "Editar aluno" (sem as Matrículas, que ficam nas linhas). */
interface EditForm {
  name: string;
  email: string;
  phone: string;
  monthlyAmount: number;
  dueDay: number;
}

// Mesmos limites e mensagem da API (Requisito 9.3).
const TEMP_PASSWORD_MIN = 6;
const TEMP_PASSWORD_MAX = 100;
const TEMP_PASSWORD_MESSAGE = 'A senha provisória deve ter de 6 a 100 caracteres';
const TEMP_PASSWORD_HINT = 'O aluno cria a própria senha no primeiro acesso.';

const isValidTemporaryPassword = (value: string) => value.length >= TEMP_PASSWORD_MIN && value.length <= TEMP_PASSWORD_MAX;

function StatusBadge({ active }: { active: boolean }) {
  return <Badge label={active ? 'Ativo' : 'Inativo'} tone={active ? 'success' : 'neutral'} />;
}

/** Matrículas do Aluno na lista, ex.: "Pilates 2x" (Requisito 3.6). Inativas aparecem apagadas. */
function EnrollmentChips({ enrollments }: { enrollments: StudentEnrollment[] }) {
  if (enrollments.length === 0) return <span className="text-body-sm text-text-secondary">Sem atividades</span>;
  const sorted = [...enrollments].sort(
    (a, b) => Number(b.activityIsActive) - Number(a.activityIsActive) || a.activityName.localeCompare(b.activityName, 'pt-BR'),
  );
  return (
    <ul className="flex flex-wrap gap-1.5" aria-label="Atividades">
      {sorted.map((e) => (
        <li
          key={e.activityId}
          title={e.activityIsActive ? `${e.weeklyFrequency} aulas por semana` : 'Atividade inativa'}
          className={clsx(
            'tabular inline-block h-6 max-w-full truncate whitespace-nowrap rounded-pill px-2.5 text-caption font-medium leading-6',
            e.activityIsActive ? 'bg-brand-mint/60 text-brand-ink' : 'bg-brand-ink/6 text-text-secondary',
          )}
        >
          {`${e.activityName} ${e.weeklyFrequency}x`}
          {!e.activityIsActive && <span className="sr-only"> (atividade inativa)</span>}
        </li>
      ))}
    </ul>
  );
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

  // Edição do Aluno com as Matrículas (Requisitos 3.1 e 3.5)
  const [editTarget, setEditTarget] = useState<Student | null>(null);
  const [editForm, setEditForm] = useState<EditForm | null>(null);
  const [isUpdating, setIsUpdating] = useState(false);

  // Seção "Atividades" do modal aberto (cadastro ou edição) — Requisito 3.8
  const [enrollmentRows, setEnrollmentRows] = useState<EnrollmentRow[] | null>(null);
  const [activitiesError, setActivitiesError] = useState('');
  const [enrollmentError, setEnrollmentError] = useState('');
  const [enrollmentErrorActivityId, setEnrollmentErrorActivityId] = useState<string | undefined>();
  // Descarta respostas de carregamentos de Atividades de um modal já fechado ou reaberto.
  const activitiesRequest = useRef(0);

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

  /** Carrega as Atividades ativas e monta as linhas da seção com as Matrículas atuais. */
  const loadEnrollmentRows = async (enrollments: StudentEnrollment[] = []) => {
    const request = ++activitiesRequest.current;
    setEnrollmentRows(null);
    setActivitiesError('');
    try {
      const activities = await fetchActivities(true);
      if (request === activitiesRequest.current) setEnrollmentRows(buildEnrollmentRows(activities, enrollments));
    } catch (err) {
      if (request === activitiesRequest.current) setActivitiesError(getErrorMessage(err, 'Erro ao carregar as atividades'));
    }
  };

  const clearEnrollmentError = () => {
    setEnrollmentError('');
    setEnrollmentErrorActivityId(undefined);
  };

  const changeEnrollmentRows = (rows: EnrollmentRow[]) => {
    setEnrollmentRows(rows);
    clearEnrollmentError();
  };

  /** Valida as linhas; com erro, mostra a mensagem na seção e devolve `null`. */
  const validEnrollments = () => {
    if (!enrollmentRows) {
      setEnrollmentError('Aguarde o carregamento das atividades');
      return null;
    }
    const result = toEnrollmentRequests(enrollmentRows);
    if (!result.ok) {
      setEnrollmentError(result.message);
      setEnrollmentErrorActivityId(result.activityId);
      return null;
    }
    return result.enrollments;
  };

  /** Mensagens da API sobre Matrículas ficam na seção; as demais vão para o aviso. */
  const showSaveError = (err: unknown, fallback: string) => {
    const message = getErrorMessage(err, fallback);
    if (isEnrollmentMessage(message)) {
      setEnrollmentError(message);
      setEnrollmentErrorActivityId(undefined);
    } else {
      toast.error(message);
    }
  };

  const openCreate = () => {
    setFormData(EMPTY_FORM);
    setCreatePasswordError('');
    clearEnrollmentError();
    setShowModal(true);
    loadEnrollmentRows();
  };

  const closeCreate = () => {
    if (isSaving) return;
    activitiesRequest.current++;
    setShowModal(false);
  };

  const handleCreateStudent = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!isValidTemporaryPassword(formData.password)) {
      setCreatePasswordError(TEMP_PASSWORD_MESSAGE);
      return;
    }
    const enrollments = validEnrollments();
    if (!enrollments) return;
    setIsSaving(true);
    try {
      await api.post('/api/students', { ...formData, enrollments });
      setShowModal(false);
      setFormData(EMPTY_FORM);
      toast.success('Aluno cadastrado.');
    } catch (err) {
      showSaveError(err, 'Erro ao criar aluno');
    } finally {
      setIsSaving(false);
      reload();
    }
  };

  const openEdit = (student: Student) => {
    setEditTarget(student);
    setEditForm({
      name: student.name,
      email: student.email,
      phone: student.phone ?? '',
      monthlyAmount: student.monthlyAmount,
      dueDay: student.dueDay,
    });
    clearEnrollmentError();
    loadEnrollmentRows(student.enrollments ?? []);
  };

  const closeEdit = () => {
    if (isUpdating) return;
    activitiesRequest.current++;
    setEditTarget(null);
  };

  const handleUpdateStudent = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editTarget || !editForm) return;
    const enrollments = validEnrollments();
    if (!enrollments) return;
    const request: UpdateStudentRequest = {
      name: editForm.name.trim(),
      email: editForm.email.trim(),
      phone: editForm.phone.trim() || null,
      monthlyAmount: editForm.monthlyAmount,
      dueDay: editForm.dueDay,
      // A situação muda pelos botões Ativar e Desativar, que respeitam o limite do plano.
      isActive: editTarget.isActive,
      enrollments,
    };
    setIsUpdating(true);
    try {
      await api.put(`/api/students/${editTarget.id}`, request);
      setEditTarget(null);
      toast.success('Aluno atualizado.');
      reload();
    } catch (err) {
      showSaveError(err, 'Erro ao atualizar aluno');
    } finally {
      setIsUpdating(false);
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
  const setEdit = <K extends keyof EditForm>(key: K, value: EditForm[K]) => setEditForm((f) => (f ? { ...f, [key]: value } : f));

  const enrollmentsSection = (disabled: boolean) => (
    <EnrollmentsField
      rows={enrollmentRows}
      onChange={changeEnrollmentRows}
      loadError={activitiesError || undefined}
      onRetry={() => loadEnrollmentRows(editTarget?.enrollments ?? [])}
      error={enrollmentError || undefined}
      errorActivityId={enrollmentErrorActivityId}
      disabled={disabled}
    />
  );

  const studentActions = (student: Student) => {
    // Reativar conta para o limite do plano (Requisito 4.2); desativar sempre é permitido.
    const blockedByLimit = !student.isActive && limitReached;
    // Na tabela (xl) as ações ficam numa linha; o nome do aluno é que encolhe (truncate).
    return (
      <div className="flex flex-wrap items-center justify-end gap-1 xl:flex-nowrap">
        <Button variant="tertiary" size="sm" onClick={() => openEdit(student)} aria-label={`Editar ${student.name}`}>
          <Pencil className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
          Editar
        </Button>
        <Button
          variant="tertiary"
          size="sm"
          onClick={() => openReset(student)}
          aria-label={`Redefinir senha de ${student.name}`}
          title="Redefinir senha"
        >
          <KeyRound className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
          {/* Na tabela entre xl e 2xl, só o ícone: o espaço vai para o nome do aluno */}
          <span className="xl:max-2xl:sr-only">Redefinir senha</span>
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
          {/* Tabela (telas grandes): com o menu lateral, as colunas e as ações só cabem a partir de xl */}
          <table className="hidden w-full text-body-sm xl:table">
            <thead>
              <tr className="border-b border-border-subtle/70 bg-surface-default/60 text-left text-caption uppercase tracking-wider text-text-secondary">
                <th scope="col" className="w-[30%] px-6 py-3 font-medium">Aluno</th>
                <th scope="col" className="px-3 py-3 font-medium">Atividades</th>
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
                  <td className="px-3 py-4">
                    <EnrollmentChips enrollments={student.enrollments ?? []} />
                  </td>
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
                <div className="mt-3">
                  <EnrollmentChips enrollments={student.enrollments ?? []} />
                </div>
                <p className="tabular mt-2 text-body-sm text-text-secondary">{formatCurrency(student.monthlyAmount)}</p>
                <div className="mt-2 -mr-2">{studentActions(student)}</div>
              </li>
            ))}
          </ul>
        </Card>
      )}

      <Modal
        open={showModal}
        onClose={closeCreate}
        title="Novo aluno"
        description="O aluno entra com o usuário e a senha provisória definidos aqui."
        footer={
          <>
            <Button variant="secondary" onClick={closeCreate} disabled={isSaving}>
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
                label="Valor mensal"
                type="number"
                value={String(formData.monthlyAmount)}
                onChange={(e) => set('monthlyAmount', Number(e.target.value))}
                required
              />
              <Input label="Dia de vencimento" type="number" value={String(formData.dueDay)} onChange={(e) => set('dueDay', Number(e.target.value))} required />
            </div>
          </fieldset>

          {enrollmentsSection(isSaving)}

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
        open={!!editTarget}
        onClose={closeEdit}
        title={editTarget ? `Editar ${editTarget.name}` : 'Editar aluno'}
        description="Altere os dados e as atividades do aluno. As aulas já marcadas continuam valendo."
        footer={
          <>
            <Button variant="secondary" onClick={closeEdit} disabled={isUpdating}>
              Cancelar
            </Button>
            <Button type="submit" form="editar-aluno" loading={isUpdating}>
              Salvar
            </Button>
          </>
        }
      >
        {editForm && (
          <form id="editar-aluno" onSubmit={handleUpdateStudent} className="space-y-5">
            <fieldset className="space-y-4">
              <legend className="mb-1 text-caption font-semibold uppercase tracking-[0.12em] text-text-secondary">Dados pessoais</legend>
              <Input label="Nome" value={editForm.name} onChange={(e) => setEdit('name', e.target.value)} required />
              <Input label="E-mail" type="email" value={editForm.email} onChange={(e) => setEdit('email', e.target.value)} required />
              <Input label="Telefone" value={editForm.phone} onChange={(e) => setEdit('phone', e.target.value)} />
            </fieldset>

            <fieldset className="space-y-4 border-t border-border-subtle/70 pt-5">
              <legend className="mb-1 text-caption font-semibold uppercase tracking-[0.12em] text-text-secondary">Plano</legend>
              <div className="grid grid-cols-2 gap-4">
                <Input
                  label="Valor mensal"
                  type="number"
                  value={String(editForm.monthlyAmount)}
                  onChange={(e) => setEdit('monthlyAmount', Number(e.target.value))}
                  required
                />
                <Input
                  label="Dia de vencimento"
                  type="number"
                  value={String(editForm.dueDay)}
                  onChange={(e) => setEdit('dueDay', Number(e.target.value))}
                  required
                />
              </div>
            </fieldset>

            {enrollmentsSection(isUpdating)}
          </form>
        )}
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
