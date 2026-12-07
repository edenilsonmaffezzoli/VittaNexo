import React, { useState } from 'react';
import { StyleSheet, View } from 'react-native';
import { KeyRound, Lock } from 'lucide-react-native';
import { getErrorMessage } from '../services/api';
import { spacing } from '../theme';
import { AppButton } from './Button';
import { AppInput } from './Input';
import { InlineAlert } from './Alert';

/** Mesmos textos e limites da API (Requisitos 12.4 a 12.6). */
export const PASSWORD_MESSAGES = {
  currentRequired: 'Informe a senha atual',
  newLength: 'A nova senha deve ter de 8 a 100 caracteres',
  sameAsCurrent: 'A nova senha deve ser diferente da atual',
  confirmationMismatch: 'A confirmação não confere com a nova senha',
} as const;

const MIN_LENGTH = 8;
const MAX_LENGTH = 100;

interface FieldErrors {
  current?: string;
  next?: string;
  confirmation?: string;
}

/** Validação local antes de enviar. Retorna os erros por campo (vazio quando está tudo certo). */
export function validateChangePassword(current: string, next: string, confirmation: string): FieldErrors {
  const errors: FieldErrors = {};
  if (!current) errors.current = PASSWORD_MESSAGES.currentRequired;
  if (next.length < MIN_LENGTH || next.length > MAX_LENGTH) errors.next = PASSWORD_MESSAGES.newLength;
  else if (current && next === current) errors.next = PASSWORD_MESSAGES.sameAsCurrent;
  if (confirmation !== next) errors.confirmation = PASSWORD_MESSAGES.confirmationMismatch;
  return errors;
}

interface ChangePasswordFormProps {
  /** Envia a troca. Uma rejeição mostra a mensagem da API no formulário. */
  onSubmit: (currentPassword: string, newPassword: string) => Promise<void>;
  submitLabel?: string;
  /** Rótulo do campo da senha atual (ex.: "Senha provisória"). */
  currentLabel?: string;
  onCancel?: () => void;
  cancelLabel?: string;
}

/** Formulário de troca de senha: senha atual, nova senha e confirmação. */
export function ChangePasswordForm({
  onSubmit,
  submitLabel = 'Salvar nova senha',
  currentLabel = 'Senha atual',
  onCancel,
  cancelLabel = 'Cancelar',
}: ChangePasswordFormProps) {
  const [current, setCurrent] = useState('');
  const [next, setNext] = useState('');
  const [confirmation, setConfirmation] = useState('');
  const [errors, setErrors] = useState<FieldErrors>({});
  const [apiError, setApiError] = useState('');
  const [isSaving, setIsSaving] = useState(false);

  const edit = (setter: (v: string) => void, field: keyof FieldErrors) => (value: string) => {
    setter(value);
    setApiError('');
    if (errors[field]) setErrors((prev) => ({ ...prev, [field]: undefined }));
  };

  const handleSubmit = async () => {
    const found = validateChangePassword(current, next, confirmation);
    setErrors(found);
    setApiError('');
    if (Object.values(found).some(Boolean)) return;

    setIsSaving(true);
    try {
      await onSubmit(current, next);
    } catch (err) {
      setApiError(getErrorMessage(err, 'Não foi possível trocar a senha. Tente novamente.'));
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <View>
      <AppInput
        label={currentLabel}
        value={current}
        onChangeText={edit(setCurrent, 'current')}
        error={errors.current}
        icon={Lock}
        password
        autoCapitalize="none"
        autoCorrect={false}
        autoComplete="current-password"
        textContentType="password"
        returnKeyType="next"
        maxLength={MAX_LENGTH}
      />
      <AppInput
        label="Nova senha"
        value={next}
        onChangeText={edit(setNext, 'next')}
        error={errors.next}
        hint={`De ${MIN_LENGTH} a ${MAX_LENGTH} caracteres, diferente da atual.`}
        icon={KeyRound}
        password
        autoCapitalize="none"
        autoCorrect={false}
        autoComplete="new-password"
        textContentType="newPassword"
        returnKeyType="next"
        maxLength={MAX_LENGTH}
      />
      <AppInput
        label="Confirmar nova senha"
        value={confirmation}
        onChangeText={edit(setConfirmation, 'confirmation')}
        error={errors.confirmation}
        icon={KeyRound}
        password
        autoCapitalize="none"
        autoCorrect={false}
        autoComplete="new-password"
        textContentType="newPassword"
        returnKeyType="go"
        onSubmitEditing={handleSubmit}
        maxLength={MAX_LENGTH}
      />

      {apiError ? <InlineAlert tone="error" message={apiError} /> : null}

      <AppButton title={submitLabel} onPress={handleSubmit} loading={isSaving} fullWidth size="large" />
      {onCancel ? (
        <AppButton title={cancelLabel} onPress={onCancel} variant="tertiary" disabled={isSaving} style={styles.cancel} />
      ) : null}
    </View>
  );
}

const styles = StyleSheet.create({
  cancel: {
    marginTop: spacing[3],
    alignSelf: 'center',
  },
});
