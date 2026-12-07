import { useId, useState } from 'react';
import { Alert } from '../Alert';
import { Button } from '../Button';
import { Input } from '../Input';
import { Modal } from '../Modal';
import { ClientDetail, resetClientPassword } from '../../services/admin';
import { getErrorMessage } from '../../services/api';
import { CLIENT_LIMITS, CLIENT_MESSAGES } from '../../lib/clients';

interface ClientPasswordModalProps {
  open: boolean;
  client: Pick<ClientDetail, 'id' | 'tradeName' | 'username'>;
  onClose: () => void;
  onDone: () => void;
}

/** Redefinição da senha do Cliente pelo ADM com uma senha provisória (Requisito 11.1). */
export function ClientPasswordModal(props: ClientPasswordModalProps) {
  if (!props.open) return null;
  return <ClientPasswordDialog {...props} />;
}

function ClientPasswordDialog({ client, onClose, onDone }: ClientPasswordModalProps) {
  const formId = useId();
  const [password, setPassword] = useState('');
  const [error, setError] = useState('');
  const [apiError, setApiError] = useState('');
  const [isSaving, setIsSaving] = useState(false);

  const close = () => {
    if (!isSaving) onClose();
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (password.length < CLIENT_LIMITS.temporaryPasswordMin || password.length > CLIENT_LIMITS.temporaryPasswordMax) {
      setError(CLIENT_MESSAGES.temporaryPasswordLength);
      return;
    }
    setIsSaving(true);
    try {
      await resetClientPassword(client.id, password);
      onDone();
    } catch (err) {
      const message = getErrorMessage(err, 'Não foi possível redefinir a senha.');
      if (message === CLIENT_MESSAGES.temporaryPasswordLength) setError(message);
      else setApiError(message);
      setIsSaving(false);
    }
  };

  return (
    <Modal
      open
      onClose={close}
      size="sm"
      title={`Redefinir senha de ${client.tradeName}`}
      description={`Defina uma senha provisória para o usuário ${client.username}. No próximo acesso, o cliente cria uma senha nova.`}
      footer={
        <>
          <Button variant="secondary" onClick={close} disabled={isSaving}>
            Cancelar
          </Button>
          <Button type="submit" form={formId} loading={isSaving}>
            Redefinir senha
          </Button>
        </>
      }
    >
      <form id={formId} onSubmit={handleSubmit} className="space-y-4" noValidate>
        <Input
          label="Senha provisória"
          type="password"
          value={password}
          onChange={(e) => {
            setPassword(e.target.value);
            setError('');
            setApiError('');
          }}
          autoComplete="new-password"
          maxLength={CLIENT_LIMITS.temporaryPasswordMax}
          hint="De 6 a 100 caracteres. As sessões abertas do cliente são encerradas."
          error={error || undefined}
          required
        />
        {apiError && <Alert tone="error">{apiError}</Alert>}
      </form>
    </Modal>
  );
}
