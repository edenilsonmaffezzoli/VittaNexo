import { useEffect, useId, useRef, useState } from 'react';
import clsx from 'clsx';
import { Alert } from '../Alert';
import { Button } from '../Button';
import { FieldMessage, Input } from '../Input';
import { Modal } from '../Modal';
import { Select } from '../Select';
import { fieldClasses } from '../../lib/fieldClasses';
import {
  ACTIVITY_LIMITS,
  ActivityForm,
  ActivityFormErrors,
  ActivityFormField,
  EMPTY_ACTIVITY_FORM,
  activityFieldForApiMessage,
  formFromActivity,
  professionalChangeWarning,
  toSaveActivityRequest,
  validateActivityForm,
} from '../../lib/activities';
import {
  Activity,
  Professional,
  createActivity,
  previewActivityProfessionalChange,
  updateActivity,
} from '../../services/activities';
import { getErrorMessage } from '../../services/api';

interface ActivityFormModalProps {
  open: boolean;
  /** Atividade editada; ausente no cadastro. */
  activity?: Activity | null;
  /** Profissionais do Cliente (ativos e inativos); a lista do campo mostra só os ativos. */
  professionals: Professional[];
  onClose: () => void;
  onSaved: (activity: Activity) => void;
}

/**
 * Cadastro e edição de Atividade (Requisitos 1.1 a 1.7). Na edição, a troca do Responsável padrão
 * consulta a prévia e, com Aulas_Futuras afetadas, pede um segundo clique (Requisito 5.4).
 * O formulário só existe enquanto o modal está aberto: cada abertura começa com os dados atuais.
 */
export function ActivityFormModal(props: ActivityFormModalProps) {
  if (!props.open) return null;
  return <ActivityFormDialog {...props} />;
}

function ActivityFormDialog({ activity, professionals, onClose, onSaved }: ActivityFormModalProps) {
  const formId = useId();
  const descriptionId = useId();
  const isEdit = !!activity;
  const [form, setForm] = useState<ActivityForm>(() => (activity ? formFromActivity(activity) : EMPTY_ACTIVITY_FORM));
  const [errors, setErrors] = useState<ActivityFormErrors>({});
  const [apiError, setApiError] = useState('');
  // Aviso da troca de Responsável já mostrado: o segundo clique confirma.
  const [changeWarning, setChangeWarning] = useState<string | null>(null);
  const [isSaving, setIsSaving] = useState(false);
  const warningRef = useRef<HTMLDivElement>(null);
  const apiErrorRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (changeWarning) warningRef.current?.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
  }, [changeWarning]);
  useEffect(() => {
    if (apiError) apiErrorRef.current?.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
  }, [apiError]);

  // Só Profissionais ativos podem ser escolhidos. O atual inativo continua visível para não trocar sem aviso.
  const options = professionals.filter((p) => p.isActive || p.id === activity?.defaultProfessionalId);
  const professionalName = (id: string) => professionals.find((p) => p.id === id)?.name ?? null;

  const update = (field: ActivityFormField, value: string) => {
    setForm((f) => ({ ...f, [field]: value }));
    setErrors((e) => (e[field] ? { ...e, [field]: undefined } : e));
    setApiError('');
    if (field === 'defaultProfessionalId') setChangeWarning(null);
  };

  const focusFirstInvalid = () => {
    document.querySelector<HTMLElement>(`#${CSS.escape(formId)} [aria-invalid="true"]`)?.focus();
  };

  const close = () => {
    if (!isSaving) onClose();
  };

  const showApiError = (message: string) => {
    const field = activityFieldForApiMessage(message);
    if (field) {
      setErrors((current) => ({ ...current, [field]: message }));
      requestAnimationFrame(focusFirstInvalid);
    } else {
      setApiError(message);
    }
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    const found = validateActivityForm(form);
    if (Object.keys(found).length > 0) {
      setErrors(found);
      setApiError('');
      requestAnimationFrame(focusFirstInvalid);
      return;
    }

    const request = toSaveActivityRequest(form);
    setIsSaving(true);
    try {
      // Requisito 5.4: antes de trocar o Responsável padrão, informa quantas Aulas_Futuras mudam
      const professionalChanged = isEdit && (activity.defaultProfessionalId ?? null) !== (request.defaultProfessionalId ?? null);
      if (isEdit && professionalChanged && changeWarning === null) {
        const preview = await previewActivityProfessionalChange(activity.id, request.defaultProfessionalId ?? null);
        if (preview.affectedBookings > 0) {
          setChangeWarning(professionalChangeWarning(preview.affectedBookings, professionalName(form.defaultProfessionalId)));
          setIsSaving(false);
          return;
        }
      }

      const saved = isEdit ? await updateActivity(activity.id, request) : await createActivity(request);
      onSaved(saved);
    } catch (err) {
      showApiError(getErrorMessage(err, 'Não foi possível salvar a atividade.'));
      setIsSaving(false);
    }
  };

  const field = (name: Exclude<ActivityFormField, 'description' | 'defaultProfessionalId'>) => ({
    value: form[name],
    onChange: (e: React.ChangeEvent<HTMLInputElement>) => update(name, e.target.value),
    error: errors[name],
  });

  return (
    <Modal
      open
      onClose={close}
      title={isEdit ? `Editar ${activity.name}` : 'Nova atividade'}
      description={
        isEdit
          ? 'A duração e a lotação padrão valem para os horários sem valor próprio.'
          : 'Cada atividade tem a própria grade de horários, lotação e responsável.'
      }
      footer={
        <>
          <Button variant="secondary" onClick={close} disabled={isSaving}>
            Cancelar
          </Button>
          <Button type="submit" form={formId} loading={isSaving}>
            {changeWarning ? 'Confirmar e salvar' : isEdit ? 'Salvar' : 'Cadastrar atividade'}
          </Button>
        </>
      }
    >
      <form id={formId} onSubmit={handleSubmit} className="space-y-4" noValidate>
        <Input label="Nome" {...field('name')} maxLength={ACTIVITY_LIMITS.name} autoComplete="off" required />

        <div>
          <label htmlFor={descriptionId} className="mb-1.5 block text-body-sm font-medium text-text-primary">
            Descrição (opcional)
          </label>
          <textarea
            id={descriptionId}
            rows={2}
            value={form.description}
            onChange={(e) => update('description', e.target.value)}
            maxLength={ACTIVITY_LIMITS.description}
            aria-invalid={errors.description ? true : undefined}
            aria-describedby={errors.description ? `${descriptionId}-msg` : undefined}
            className={clsx(fieldClasses(!!errors.description), 'h-auto resize-y py-2.5')}
          />
          <FieldMessage id={`${descriptionId}-msg`} error={errors.description} />
        </div>

        <div className="grid gap-4 sm:grid-cols-2">
          <Input
            label="Duração padrão (min)"
            type="number"
            min={ACTIVITY_LIMITS.durationMin}
            max={ACTIVITY_LIMITS.durationMax}
            step={5}
            {...field('defaultDurationMinutes')}
            hint="De 5 a 480 minutos"
            required
          />
          <Input
            label="Lotação padrão"
            type="number"
            min={ACTIVITY_LIMITS.capacityMin}
            max={ACTIVITY_LIMITS.capacityMax}
            step={1}
            {...field('defaultCapacity')}
            hint="Pessoas por horário, de 1 a 500"
            required
          />
        </div>

        <Select
          label="Responsável padrão"
          value={form.defaultProfessionalId}
          onChange={(e) => update('defaultProfessionalId', e.target.value)}
          error={errors.defaultProfessionalId}
          hint={options.length === 0 ? 'Cadastre profissionais na tela Profissionais.' : 'Vale para os horários sem responsável próprio.'}
        >
          <option value="">A definir</option>
          {options.map((p) => (
            <option key={p.id} value={p.id}>
              {p.isActive ? p.name : `${p.name} (inativo)`}
            </option>
          ))}
        </Select>

        {changeWarning && (
          <div ref={warningRef} className="scroll-my-4">
            <Alert tone="warning" title="Troca de responsável">
              {changeWarning} Clique em “Confirmar e salvar” para continuar.
            </Alert>
          </div>
        )}

        {apiError && (
          <div ref={apiErrorRef} className="scroll-my-4">
            <Alert tone="error">{apiError}</Alert>
          </div>
        )}
      </form>
    </Modal>
  );
}
