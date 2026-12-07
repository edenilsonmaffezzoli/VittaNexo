import { useState } from 'react';
import { Lock } from 'lucide-react';
import { api, getErrorMessage, LoginResponse } from '../services/api';
import {
  fieldOfApiMessage,
  PasswordErrors,
  PasswordField,
  PasswordValues,
  validatePasswordChange,
} from '../lib/passwordRules';
import { Alert } from './Alert';
import { Button } from './Button';
import { Input } from './Input';

interface ChangePasswordFormProps {
  /** "Senha provisória" na troca obrigatória; "Senha atual" na troca voluntária. */
  currentLabel?: string;
  submitLabel?: string;
  /** `page`: botão principal em largura total. `dialog`: Cancelar e Salvar alinhados à direita. */
  layout?: 'page' | 'dialog';
  onCancel?: () => void;
  /** Recebe a sessão nova devolvida pela API, já sem a troca obrigatória. */
  onSuccess: (response: LoginResponse) => void;
}

/**
 * Formulário de troca de senha: senha atual, nova e confirmação. Valida localmente com as
 * mesmas regras da API e mostra a mensagem da API no campo correspondente.
 */
export function ChangePasswordForm({
  currentLabel = 'Senha atual',
  submitLabel = 'Salvar senha',
  layout = 'page',
  onCancel,
  onSuccess,
}: ChangePasswordFormProps) {
  const [values, setValues] = useState<PasswordValues>({ current: '', next: '', confirm: '' });
  const [errors, setErrors] = useState<PasswordErrors>({});
  const [formError, setFormError] = useState('');
  const [isSaving, setIsSaving] = useState(false);

  const change = (field: PasswordField) => (e: React.ChangeEvent<HTMLInputElement>) => {
    const { value } = e.target;
    setValues((v) => ({ ...v, [field]: value }));
    setErrors((errs) => ({ ...errs, [field]: undefined }));
    setFormError('');
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    const found = validatePasswordChange(values);
    setErrors(found);
    setFormError('');
    if (Object.keys(found).length > 0) return;

    setIsSaving(true);
    try {
      const response = await api.post<LoginResponse>('/api/auth/change-password', {
        currentPassword: values.current,
        newPassword: values.next,
      });
      onSuccess(response.data);
    } catch (err) {
      const message = getErrorMessage(err, 'Não foi possível alterar a senha. Tente novamente.');
      const field = fieldOfApiMessage(message);
      if (field) setErrors({ [field]: message });
      else setFormError(message);
      setIsSaving(false);
    }
  };

  const lockIcon = <Lock className="h-[18px] w-[18px]" strokeWidth={1.75} />;

  return (
    <form onSubmit={handleSubmit} className="space-y-5" noValidate>
      <Input
        label={currentLabel}
        type="password"
        value={values.current}
        onChange={change('current')}
        autoComplete="current-password"
        error={errors.current}
        leading={lockIcon}
      />
      <Input
        label="Nova senha"
        type="password"
        value={values.next}
        onChange={change('next')}
        autoComplete="new-password"
        error={errors.next}
        hint="De 8 a 100 caracteres, diferente da senha atual."
        leading={lockIcon}
      />
      <Input
        label="Confirme a nova senha"
        type="password"
        value={values.confirm}
        onChange={change('confirm')}
        autoComplete="new-password"
        error={errors.confirm}
        leading={lockIcon}
      />

      {formError && <Alert tone="error">{formError}</Alert>}

      {layout === 'page' ? (
        <Button type="submit" size="lg" fullWidth loading={isSaving}>
          {submitLabel}
        </Button>
      ) : (
        <div className="flex flex-col-reverse gap-3 pt-1 sm:flex-row sm:justify-end">
          {onCancel && (
            <Button variant="secondary" onClick={onCancel} disabled={isSaving}>
              Cancelar
            </Button>
          )}
          <Button type="submit" loading={isSaving}>
            {submitLabel}
          </Button>
        </div>
      )}
    </form>
  );
}
