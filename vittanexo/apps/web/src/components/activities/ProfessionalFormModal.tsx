import { useEffect, useId, useRef, useState } from 'react';
import { Alert } from '../Alert';
import { Button } from '../Button';
import { Input } from '../Input';
import { Modal } from '../Modal';
import {
  EMPTY_PROFESSIONAL_FORM,
  PROFESSIONAL_LIMITS,
  ProfessionalForm,
  ProfessionalFormErrors,
  ProfessionalFormField,
  formFromProfessional,
  professionalFieldForApiMessage,
  toSaveProfessionalRequest,
  validateProfessionalForm,
} from '../../lib/activities';
import { Professional, createProfessional, updateProfessional } from '../../services/activities';
import { getErrorMessage } from '../../services/api';

interface ProfessionalFormModalProps {
  open: boolean;
  /** Profissional editado; ausente no cadastro. */
  professional?: Professional | null;
  onClose: () => void;
  onSaved: (professional: Professional) => void;
}

/** Cadastro e edição de Profissional (Requisitos 2.1 a 2.4). */
export function ProfessionalFormModal(props: ProfessionalFormModalProps) {
  if (!props.open) return null;
  return <ProfessionalFormDialog {...props} />;
}

function ProfessionalFormDialog({ professional, onClose, onSaved }: ProfessionalFormModalProps) {
  const formId = useId();
  const isEdit = !!professional;
  const [form, setForm] = useState<ProfessionalForm>(() => (professional ? formFromProfessional(professional) : EMPTY_PROFESSIONAL_FORM));
  const [errors, setErrors] = useState<ProfessionalFormErrors>({});
  const [apiError, setApiError] = useState('');
  const [isSaving, setIsSaving] = useState(false);
  const apiErrorRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (apiError) apiErrorRef.current?.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
  }, [apiError]);

  const update = (field: ProfessionalFormField, value: string) => {
    setForm((f) => ({ ...f, [field]: value }));
    setErrors((e) => (e[field] ? { ...e, [field]: undefined } : e));
    setApiError('');
  };

  const focusFirstInvalid = () => {
    document.querySelector<HTMLElement>(`#${CSS.escape(formId)} [aria-invalid="true"]`)?.focus();
  };

  const close = () => {
    if (!isSaving) onClose();
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    const found = validateProfessionalForm(form);
    if (Object.keys(found).length > 0) {
      setErrors(found);
      setApiError('');
      requestAnimationFrame(focusFirstInvalid);
      return;
    }

    setIsSaving(true);
    try {
      const request = toSaveProfessionalRequest(form);
      const saved = isEdit ? await updateProfessional(professional.id, request) : await createProfessional(request);
      onSaved(saved);
    } catch (err) {
      const message = getErrorMessage(err, 'Não foi possível salvar o profissional.');
      const field = professionalFieldForApiMessage(message);
      if (field) {
        setErrors((current) => ({ ...current, [field]: message }));
        requestAnimationFrame(focusFirstInvalid);
      } else {
        setApiError(message);
      }
      setIsSaving(false);
    }
  };

  const field = (name: ProfessionalFormField) => ({
    value: form[name],
    onChange: (e: React.ChangeEvent<HTMLInputElement>) => update(name, e.target.value),
    error: errors[name],
  });

  return (
    <Modal
      open
      onClose={close}
      size="sm"
      title={isEdit ? `Editar ${professional.name}` : 'Novo profissional'}
      description="Profissionais não acessam o VittaNexo. O cadastro serve para indicar quem atende cada horário."
      footer={
        <>
          <Button variant="secondary" onClick={close} disabled={isSaving}>
            Cancelar
          </Button>
          <Button type="submit" form={formId} loading={isSaving}>
            {isEdit ? 'Salvar' : 'Cadastrar profissional'}
          </Button>
        </>
      }
    >
      <form id={formId} onSubmit={handleSubmit} className="space-y-4" noValidate>
        <Input label="Nome" {...field('name')} maxLength={PROFESSIONAL_LIMITS.name} autoComplete="off" required />
        <Input label="Telefone (opcional)" type="tel" {...field('phone')} maxLength={PROFESSIONAL_LIMITS.phone} autoComplete="off" />
        <Input label="E-mail (opcional)" type="email" {...field('email')} maxLength={PROFESSIONAL_LIMITS.email} autoComplete="off" />

        {apiError && (
          <div ref={apiErrorRef} className="scroll-my-4">
            <Alert tone="error">{apiError}</Alert>
          </div>
        )}
      </form>
    </Modal>
  );
}
