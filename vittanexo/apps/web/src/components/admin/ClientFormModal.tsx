import { useEffect, useId, useRef, useState } from 'react';
import { Alert } from '../Alert';
import { Button } from '../Button';
import { FieldMessage, Input } from '../Input';
import { Modal } from '../Modal';
import { createClient, ClientDetail, updateClient } from '../../services/admin';
import { getErrorMessage } from '../../services/api';
import {
  CLIENT_LIMITS,
  ClientForm,
  ClientFormErrors,
  ClientFormField,
  EMPTY_CLIENT_FORM,
  fieldForApiMessage,
  formFromClient,
  limitBelowActiveWarning,
  parseInteger,
  toClientDataRequest,
  toCreateClientRequest,
  validateClientForm,
} from '../../lib/clients';

interface ClientFormModalProps {
  open: boolean;
  mode: 'create' | 'edit';
  /** Cliente editado (obrigatório no modo edição). */
  client?: ClientDetail | null;
  /** Alunos ativos do Cliente, para o aviso de limite reduzido (Requisito 4.4). */
  activeStudents?: number;
  onClose: () => void;
  /** Chamado com o Cliente salvo, já com os dados devolvidos pela API. */
  onSaved: (client: ClientDetail) => void;
}

/**
 * Cadastro e edição de Cliente pelo ADM (Requisitos 2.1 a 2.6 e 4.4). O formulário só existe
 * enquanto o modal está aberto, então cada abertura começa com os dados atuais.
 */
export function ClientFormModal(props: ClientFormModalProps) {
  if (!props.open) return null;
  return <ClientFormDialog {...props} />;
}

const legendClass = 'mb-1 text-caption font-semibold uppercase tracking-[0.12em] text-text-secondary';
const sectionClass = 'space-y-4 border-t border-border-subtle/70 pt-5';

function ClientFormDialog({ mode, client, activeStudents = 0, onClose, onSaved }: ClientFormModalProps) {
  const formId = useId();
  const notesId = useId();
  const isEdit = mode === 'edit' && !!client;
  const [form, setForm] = useState<ClientForm>(() => (isEdit && client ? formFromClient(client) : EMPTY_CLIENT_FORM));
  const [errors, setErrors] = useState<ClientFormErrors>({});
  const [apiError, setApiError] = useState('');
  // Aviso de limite abaixo dos alunos ativos já mostrado: o segundo clique confirma.
  const [limitWarning, setLimitWarning] = useState<string | null>(null);
  const [isSaving, setIsSaving] = useState(false);
  const warningRef = useRef<HTMLDivElement>(null);
  const apiErrorRef = useRef<HTMLDivElement>(null);

  // Os avisos ficam no fim do formulário, que rola dentro do modal: traz cada um para a vista.
  useEffect(() => {
    if (limitWarning) warningRef.current?.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
  }, [limitWarning]);
  useEffect(() => {
    if (apiError) apiErrorRef.current?.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
  }, [apiError]);

  const update = (field: ClientFormField, value: string) => {
    setForm((f) => ({ ...f, [field]: value }));
    setErrors((e) => (e[field] ? { ...e, [field]: undefined } : e));
    setApiError('');
    if (field === 'maxStudents') setLimitWarning(null);
  };

  /** Leva o foco ao primeiro campo com erro (chamar depois de renderizar os erros). */
  const focusFirstInvalid = () => {
    document.querySelector<HTMLElement>(`#${CSS.escape(formId)} [aria-invalid="true"]`)?.focus();
  };

  const close = () => {
    if (!isSaving) onClose();
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    const found = validateClientForm(form, isEdit ? 'edit' : 'create');
    if (Object.keys(found).length > 0) {
      setErrors(found);
      setApiError('');
      requestAnimationFrame(focusFirstInvalid);
      return;
    }

    if (isEdit && client && limitWarning === null) {
      const newLimit = parseInteger(form.maxStudents);
      const warning = newLimit !== client.maxStudents ? limitBelowActiveWarning(newLimit, activeStudents) : null;
      if (warning) {
        setLimitWarning(warning);
        return;
      }
    }

    setIsSaving(true);
    try {
      const saved = isEdit && client
        ? await updateClient(client.id, toClientDataRequest(form))
        : await createClient(toCreateClientRequest(form));
      onSaved(saved);
    } catch (err) {
      const message = getErrorMessage(err, 'Não foi possível salvar o cliente.');
      const field = fieldForApiMessage(message);
      if (field && (isEdit ? field !== 'username' && field !== 'temporaryPassword' : true)) {
        setErrors((current) => ({ ...current, [field]: message }));
        // Depois de renderizar o erro, leva o foco (e a rolagem) ao campo
        requestAnimationFrame(focusFirstInvalid);
      } else {
        setApiError(message);
      }
      setIsSaving(false);
    }
  };

  const field = (name: ClientFormField) => ({
    value: form[name],
    onChange: (e: React.ChangeEvent<HTMLInputElement>) => update(name, e.target.value),
    error: errors[name],
  });

  return (
    <Modal
      open
      onClose={close}
      title={isEdit ? `Editar ${client?.tradeName}` : 'Novo cliente'}
      description={
        isEdit
          ? 'Os novos valores do plano valem para as mensalidades geradas a partir de agora.'
          : 'O cliente entra no VittaNexo com o usuário e a senha provisória definidos aqui.'
      }
      footer={
        <>
          <Button variant="secondary" onClick={close} disabled={isSaving}>
            Cancelar
          </Button>
          <Button type="submit" form={formId} loading={isSaving}>
            {limitWarning ? 'Confirmar e salvar' : isEdit ? 'Salvar' : 'Cadastrar cliente'}
          </Button>
        </>
      }
    >
      <form id={formId} onSubmit={handleSubmit} className="space-y-5" noValidate>
        <fieldset className="space-y-4">
          <legend className={legendClass}>Dados</legend>
          <Input label="Nome fantasia" {...field('tradeName')} maxLength={CLIENT_LIMITS.tradeName} autoComplete="off" required />
          <Input label="Razão social (opcional)" {...field('legalName')} maxLength={CLIENT_LIMITS.legalName} autoComplete="off" />
          <div className="grid gap-4 sm:grid-cols-2">
            <Input label="CPF ou CNPJ (opcional)" {...field('document')} inputMode="numeric" maxLength={18} autoComplete="off" />
            <Input label="Responsável" {...field('contactName')} maxLength={CLIENT_LIMITS.contactName} autoComplete="off" required />
          </div>
          <div className="grid gap-4 sm:grid-cols-2">
            <Input label="E-mail" type="email" {...field('email')} maxLength={CLIENT_LIMITS.email} autoComplete="off" required />
            <Input label="Telefone (opcional)" type="tel" {...field('phone')} maxLength={CLIENT_LIMITS.phone} autoComplete="off" />
          </div>
          <div className="grid grid-cols-[minmax(0,1fr)_6rem] gap-4">
            <Input label="Cidade (opcional)" {...field('city')} maxLength={CLIENT_LIMITS.city} autoComplete="off" />
            <Input
              label="UF (opcional)"
              {...field('state')}
              onChange={(e) => update('state', e.target.value.toUpperCase())}
              maxLength={2}
              autoComplete="off"
            />
          </div>
        </fieldset>

        <fieldset className={sectionClass}>
          <legend className={legendClass}>Plano</legend>
          <div className="grid gap-4 sm:grid-cols-3">
            <Input
              label="Limite de alunos"
              type="number"
              min={CLIENT_LIMITS.maxStudentsMin}
              max={CLIENT_LIMITS.maxStudentsMax}
              step={1}
              {...field('maxStudents')}
              hint={isEdit ? `${activeStudents === 1 ? '1 aluno ativo' : `${activeStudents} alunos ativos`} hoje` : 'De 1 a 10000'}
              required
            />
            <Input label="Valor do plano (R$)" inputMode="decimal" placeholder="0,00" {...field('planAmount')} required />
            <Input
              label="Dia de vencimento"
              type="number"
              min={CLIENT_LIMITS.dueDayMin}
              max={CLIENT_LIMITS.dueDayMax}
              step={1}
              {...field('dueDay')}
              hint="De 1 a 28"
              required
            />
          </div>
          {limitWarning && (
            <div ref={warningRef} className="scroll-my-4">
              <Alert tone="warning" title="Limite menor que os alunos ativos">
                {limitWarning} Clique em “Confirmar e salvar” para continuar.
              </Alert>
            </div>
          )}
        </fieldset>

        {!isEdit && (
          <fieldset className={sectionClass}>
            <legend className={legendClass}>Acesso</legend>
            <Input label="Usuário" {...field('username')} maxLength={CLIENT_LIMITS.username} autoComplete="off" required />
            <Input
              label="Senha provisória"
              type="password"
              {...field('temporaryPassword')}
              maxLength={CLIENT_LIMITS.temporaryPasswordMax}
              autoComplete="new-password"
              hint="O cliente cria a própria senha no primeiro acesso."
              required
            />
          </fieldset>
        )}

        <fieldset className={sectionClass}>
          <legend className={legendClass}>Observações</legend>
          <div>
            <label htmlFor={notesId} className="mb-1.5 block text-body-sm font-medium text-text-primary">
              Observações (opcional)
            </label>
            <textarea
              id={notesId}
              rows={3}
              value={form.notes}
              onChange={(e) => update('notes', e.target.value)}
              maxLength={CLIENT_LIMITS.notes}
              aria-invalid={errors.notes ? true : undefined}
              aria-describedby={errors.notes ? `${notesId}-msg` : undefined}
              className={
                'block w-full resize-y rounded-md border bg-white px-3.5 py-2.5 text-body-sm text-text-primary placeholder:text-text-secondary/70 ' +
                'transition-[border-color,box-shadow] duration-150 ease-calm focus:outline-hidden focus:ring-[3px] focus:ring-focus focus:ring-offset-0 ' +
                (errors.notes
                  ? 'border-state-error focus:border-state-error'
                  : 'border-border-subtle hover:border-text-secondary/50 focus:border-brand-teal')
              }
            />
            <FieldMessage id={`${notesId}-msg`} error={errors.notes} />
          </div>
        </fieldset>

        {apiError && (
          <div ref={apiErrorRef} className="scroll-my-4">
            <Alert tone="error">{apiError}</Alert>
          </div>
        )}
      </form>
    </Modal>
  );
}
