import { useState } from 'react';
import { Link } from 'react-router';
import { ArrowLeft, Mail } from 'lucide-react';
import { getErrorMessage } from '../services/api';
import { Alert, Button, Input } from '../components';
import { AuthShell } from '../components/AuthShell';

export default function ForgotPassword() {
  const [email, setEmail] = useState('');
  const [isLoading, setIsLoading] = useState(false);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();

    if (!email.trim()) {
      setError('Por favor, informe seu e-mail');
      return;
    }

    setIsLoading(true);
    setError('');
    setMessage('');

    try {
      // Sem e-mail de recuperação no MVP: o estúdio redefine a senha do aluno (Requisito 10).
      setMessage('Fale com o seu estúdio para redefinir a senha.');
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao processar solicitação'));
    } finally {
      setIsLoading(false);
    }
  };

  return (
    <AuthShell
      title="Recuperar senha"
      description="Informe seu e-mail cadastrado e enviaremos instruções para redefinir sua senha."
    >
      <form onSubmit={handleSubmit} className="space-y-5" noValidate>
        <Input
          label="E-mail"
          type="email"
          value={email}
          onChange={(e) => {
            setEmail(e.target.value);
            setError('');
            setMessage('');
          }}
          autoComplete="email"
          placeholder="seu@email.com"
          leading={<Mail className="h-[18px] w-[18px]" strokeWidth={1.75} />}
        />

        {error && <Alert tone="error">{error}</Alert>}
        {message && <Alert tone="info">{message}</Alert>}

        <Button type="submit" size="lg" fullWidth loading={isLoading}>
          Enviar
        </Button>
      </form>

      <Link
        to="/login"
        className="mt-6 inline-flex items-center gap-2 rounded-sm text-body-sm font-medium text-text-link hover:underline"
      >
        <ArrowLeft className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
        Voltar para login
      </Link>
    </AuthShell>
  );
}
