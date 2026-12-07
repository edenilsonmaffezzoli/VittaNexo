/** Regras da troca de senha, com os mesmos limites e mensagens da API (POST /api/auth/change-password). */

export const NEW_PASSWORD_MIN = 8;
export const NEW_PASSWORD_MAX = 100;

export const PASSWORD_MESSAGES = {
  currentRequired: 'Informe a senha atual',
  currentWrong: 'Senha atual incorreta',
  newLength: 'A nova senha deve ter de 8 a 100 caracteres',
  newSameAsCurrent: 'A nova senha deve ser diferente da atual',
  confirmMismatch: 'A confirmação não confere com a nova senha',
} as const;

export type PasswordField = 'current' | 'next' | 'confirm';
export type PasswordErrors = Partial<Record<PasswordField, string>>;

export interface PasswordValues {
  current: string;
  next: string;
  confirm: string;
}

/** Validação local, antes de enviar. Retorna as mensagens por campo; objeto vazio quando está tudo certo. */
export function validatePasswordChange({ current, next, confirm }: PasswordValues): PasswordErrors {
  const errors: PasswordErrors = {};
  if (!current) errors.current = PASSWORD_MESSAGES.currentRequired;
  if (next.length < NEW_PASSWORD_MIN || next.length > NEW_PASSWORD_MAX) errors.next = PASSWORD_MESSAGES.newLength;
  else if (current && next === current) errors.next = PASSWORD_MESSAGES.newSameAsCurrent;
  if (!errors.next && confirm !== next) errors.confirm = PASSWORD_MESSAGES.confirmMismatch;
  return errors;
}

/** Campo a que pertence uma mensagem da API; as demais aparecem no aviso geral do formulário. */
export function fieldOfApiMessage(message: string): PasswordField | null {
  if (message === PASSWORD_MESSAGES.currentWrong) return 'current';
  if (message === PASSWORD_MESSAGES.newLength || message === PASSWORD_MESSAGES.newSameAsCurrent) return 'next';
  return null;
}
