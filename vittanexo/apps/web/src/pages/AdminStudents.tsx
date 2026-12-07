import { useCallback, useEffect, useState } from 'react';
import { UserPlus, Users } from 'lucide-react';
import { api, Student, CreateStudentRequest, getErrorMessage } from '../services/api';
import { Badge, Button, Card, EmptyState, ErrorMessage, Input, Modal, PageHeader, PageSkeleton, useToast } from '../components';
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

function StatusBadge({ active }: { active: boolean }) {
  return <Badge label={active ? 'Ativo' : 'Inativo'} tone={active ? 'success' : 'neutral'} />;
}

export default function AdminStudents() {
  const toast = useToast();
  const [students, setStudents] = useState<Student[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');
  const [showModal, setShowModal] = useState(false);
  const [isSaving, setIsSaving] = useState(false);
  const [togglingId, setTogglingId] = useState<string | null>(null);
  const [formData, setFormData] = useState<CreateStudentRequest>(EMPTY_FORM);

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
  }, [fetchStudents]);

  const retry = () => {
    setError('');
    fetchStudents();
  };

  const handleCreateStudent = async (e: React.FormEvent) => {
    e.preventDefault();
    setIsSaving(true);
    try {
      await api.post('/api/students', formData);
      setShowModal(false);
      setFormData(EMPTY_FORM);
      toast.success('Aluno cadastrado.');
      fetchStudents();
    } catch (err) {
      toast.error(getErrorMessage(err, 'Erro ao criar aluno'));
    } finally {
      setIsSaving(false);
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
      fetchStudents();
    } catch (err) {
      toast.error(getErrorMessage(err, 'Erro ao atualizar aluno'));
    } finally {
      setTogglingId(null);
    }
  };

  const set = <K extends keyof CreateStudentRequest>(key: K, value: CreateStudentRequest[K]) => setFormData({ ...formData, [key]: value });

  const toggleButton = (student: Student) => (
    <Button
      variant={student.isActive ? 'tertiary' : 'secondary'}
      size="sm"
      loading={togglingId === student.id}
      onClick={() => handleToggleActive(student.id, !student.isActive)}
    >
      {student.isActive ? 'Desativar' : 'Ativar'}
    </Button>
  );

  const newButton = (
    <Button onClick={() => setShowModal(true)}>
      <UserPlus className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
      Novo aluno
    </Button>
  );

  return (
    <div className="space-y-6">
      <PageHeader
        eyebrow="Alunos"
        title="Gestão de alunos"
        description={!isLoading && !error ? `${students.length} aluno(s) cadastrado(s)` : undefined}
        actions={newButton}
      />

      {isLoading ? (
        <PageSkeleton stats={0} rows={5} label="Carregando alunos" />
      ) : error ? (
        <ErrorMessage message={error} onRetry={retry} />
      ) : students.length === 0 ? (
        <Card>
          <EmptyState
            icon={Users}
            title="Nenhum aluno"
            message="Cadastre o primeiro aluno do sistema"
            actionLabel="Novo aluno"
            onAction={() => setShowModal(true)}
          />
        </Card>
      ) : (
        <Card padding="none" className="overflow-hidden">
          {/* Tabela (telas médias e grandes) */}
          <table className="hidden w-full text-body-sm md:table">
            <thead>
              <tr className="border-b border-border-subtle/70 bg-surface-default/60 text-left text-caption uppercase tracking-wider text-text-secondary">
                <th scope="col" className="px-6 py-3 font-medium">Aluno</th>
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
                  <td className="px-6 py-4">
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
                  <td className="px-6 py-4 text-right">{toggleButton(student)}</td>
                </tr>
              ))}
            </tbody>
          </table>

          {/* Lista (telas pequenas) */}
          <ul className="divide-y divide-border-subtle/70 md:hidden">
            {students.map((student) => (
              <li key={student.id} className="p-5">
                <div className="flex items-start justify-between gap-3">
                  <div className="min-w-0">
                    <p className="truncate font-semibold text-text-primary">{student.name}</p>
                    <p className="truncate text-caption text-text-secondary">{student.email}</p>
                  </div>
                  <StatusBadge active={student.isActive} />
                </div>
                <div className="tabular mt-3 flex items-center justify-between gap-3 text-body-sm text-text-secondary">
                  <span>
                    {student.weeklyFrequency} aulas/semana · {formatCurrency(student.monthlyAmount)}
                  </span>
                  {toggleButton(student)}
                </div>
              </li>
            ))}
          </ul>
        </Card>
      )}

      <Modal
        open={showModal}
        onClose={() => setShowModal(false)}
        title="Novo aluno"
        description="O aluno acessa o sistema com o usuário e a senha definidos aqui."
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
            <Input label="Senha" type="password" value={formData.password} onChange={(e) => set('password', e.target.value)} autoComplete="new-password" required />
          </fieldset>
        </form>
      </Modal>
    </div>
  );
}
