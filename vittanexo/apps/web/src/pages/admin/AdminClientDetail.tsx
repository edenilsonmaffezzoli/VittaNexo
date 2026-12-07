import { ReactNode, useEffect, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router';
import axios from 'axios';
import clsx from 'clsx';
import { ArrowLeft, Building2, KeyRound, Pencil, Power, Receipt, RotateCcw, Undo2, Wallet } from 'lucide-react';
import { Alert, Badge, Button, Card, CardHeader, ConfirmDialog, EmptyState, ErrorMessage, PageHeader, PageSkeleton, useToast } from '../../components';
import { ClientFormModal } from '../../components/admin/ClientFormModal';
import { ClientPasswordModal } from '../../components/admin/ClientPasswordModal';
import { InvoicePaymentModal } from '../../components/admin/InvoicePaymentModal';
import { useEnsureCurrentMonth } from '../../hooks/useEnsureCurrentMonth';
import { activateClient, ClientDetail, deactivateClient, fetchClient, undoInvoicePayment } from '../../services/admin';
import { ClientInvoice, getErrorMessage } from '../../services/api';
import { formatCalendarDate, formatCurrency } from '../../lib/format';
import { formatPercent, usageLevel, UsageLevel } from '../../lib/adminDashboard';
import { clientSituation, usagePercent } from '../../lib/clients';
import { formatDocument, invoiceMonthLabel, invoiceStatus, overdueLabel, sortInvoicesNewestFirst } from '../../lib/clientInvoices';

const barColors: Record<UsageLevel, string> = {
  normal: 'bg-brand-teal',
  warning: 'bg-state-warning',
  full: 'bg-state-error',
};

const usageNotes: Record<UsageLevel, string | null> = {
  normal: null,
  warning: 'Perto do limite do plano',
  full: 'Limite do plano atingido',
};

function isNotFound(error: unknown): boolean {
  return axios.isAxiosError(error) && error.response?.status === 404;
}

function studentsLabel(count: number): string {
  return count === 1 ? '1 aluno' : `${count} alunos`;
}

/** Item de uma lista de definição; valores vazios aparecem como "Não informado". */
function Field({ label, value, className }: { label: string; value: ReactNode; className?: string }) {
  const empty = value === null || value === undefined || value === '';
  return (
    <div className={clsx('min-w-0', className)}>
      <dt className="text-caption font-medium text-text-secondary">{label}</dt>
      <dd className={clsx('mt-0.5 break-words text-body-sm', empty ? 'text-text-secondary/80' : 'text-text-primary')}>
        {empty ? 'Não informado' : value}
      </dd>
    </div>
  );
}

function InvoiceStatusBadge({ invoice }: { invoice: ClientInvoice }) {
  const status = invoiceStatus(invoice.status);
  return (
    <div>
      <Badge label={status.label} tone={status.tone} />
      {invoice.status === 'Atrasada' && invoice.daysOverdue > 0 && (
        <p className="mt-1 whitespace-nowrap text-caption font-semibold text-state-error">{overdueLabel(invoice.daysOverdue)}</p>
      )}
    </div>
  );
}

function PaymentInfo({ invoice }: { invoice: ClientInvoice }) {
  if (invoice.status !== 'Paga' || !invoice.paidAt) return <span className="whitespace-nowrap text-text-secondary">Sem pagamento</span>;
  return (
    <div className="min-w-0">
      <p className="tabular text-text-primary">
        {formatCalendarDate(invoice.paidAt)} · {formatCurrency(invoice.paidAmount ?? 0)}
      </p>
      <p className="truncate text-caption text-text-secondary" title={invoice.observation ?? undefined}>
        {invoice.paymentMethod}
        {invoice.observation ? ` · ${invoice.observation}` : ''}
      </p>
    </div>
  );
}

/** Detalhe do Cliente para o ADM: dados, uso, situação, faturas e ações (Requisitos 3, 5, 8.4 a 8.7 e 11). */
export default function AdminClientDetail() {
  const { id = '' } = useParams();
  const navigate = useNavigate();
  const toast = useToast();
  // As mensalidades do mês são geradas antes da primeira carga (Requisito 5.2).
  const ready = useEnsureCurrentMonth();

  const [loaded, setLoaded] = useState<ClientDetail | null>(null);
  const [notFoundId, setNotFoundId] = useState<string | null>(null);
  const [error, setError] = useState('');
  const [reloadKey, setReloadKey] = useState(0);

  const [editing, setEditing] = useState(false);
  const [passwordOpen, setPasswordOpen] = useState(false);
  const [confirmToggle, setConfirmToggle] = useState(false);
  const [toggling, setToggling] = useState(false);
  const [paymentInvoice, setPaymentInvoice] = useState<ClientInvoice | null>(null);
  const [undoInvoice, setUndoInvoice] = useState<ClientInvoice | null>(null);
  const [undoing, setUndoing] = useState(false);

  useEffect(() => {
    if (!ready) return;
    let active = true;
    fetchClient(id).then(
      (detail) => {
        if (!active) return;
        setLoaded(detail);
        setNotFoundId(null);
        setError('');
      },
      (err) => {
        if (!active) return;
        if (isNotFound(err)) setNotFoundId(id);
        else setError(getErrorMessage(err, 'Erro ao carregar o cliente'));
      },
    );
    return () => {
      active = false;
    };
  }, [ready, id, reloadKey]);

  const reload = () => setReloadKey((n) => n + 1);
  const retry = () => {
    setError('');
    reload();
  };

  // Ao trocar de Cliente pela URL, os dados do anterior não aparecem.
  const client = loaded?.id === id ? loaded : null;

  const backLink = (
    <Link
      to="/admin/clients"
      className="inline-flex items-center gap-1.5 rounded-sm text-body-sm font-semibold text-text-link hover:underline focus-visible:outline-hidden focus-visible:ring-[3px] focus-visible:ring-focus"
    >
      <ArrowLeft className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
      Clientes
    </Link>
  );

  if (notFoundId === id) {
    return (
      <div className="space-y-6">
        {backLink}
        <Card>
          <EmptyState
            icon={Building2}
            title="Cliente não encontrado"
            message="O endereço pode estar incorreto. Volte para a lista e abra o cliente de novo."
            actionLabel="Voltar para Clientes"
            onAction={() => navigate('/admin/clients')}
          />
        </Card>
      </div>
    );
  }

  if (!client && error) return <ErrorMessage message={error} onRetry={retry} />;
  if (!client) return <PageSkeleton stats={3} rows={4} label="Carregando cliente" />;

  const situation = clientSituation(client.situation);
  const invoices = sortInvoicesNewestFirst(client.invoices);
  const overdueInvoices = invoices.filter((i) => i.status === 'Atrasada');
  const oldestOverdue = overdueInvoices[overdueInvoices.length - 1];
  const nextOpen = [...invoices].reverse().find((i) => i.status === 'EmAberto');
  const percent = usagePercent(client.activeStudents, client.maxStudents);
  const level = usageLevel(percent);
  const location = [client.city, client.state].filter(Boolean).join(' / ');

  const handleToggle = async () => {
    setToggling(true);
    try {
      const updated = client.isActive ? await deactivateClient(client.id) : await activateClient(client.id);
      setLoaded(updated);
      toast.success(client.isActive ? `${client.tradeName} desativado.` : `${client.tradeName} reativado.`);
      setConfirmToggle(false);
    } catch (err) {
      toast.error(getErrorMessage(err, 'Não foi possível atualizar o cliente.'));
    } finally {
      setToggling(false);
    }
  };

  const handleUndo = async () => {
    if (!undoInvoice) return;
    setUndoing(true);
    try {
      await undoInvoicePayment(undoInvoice.id);
      toast.success(`Pagamento de ${invoiceMonthLabel(undoInvoice)} desfeito.`);
      setUndoInvoice(null);
      reload();
    } catch (err) {
      toast.error(getErrorMessage(err, 'Não foi possível desfazer o pagamento.'));
    } finally {
      setUndoing(false);
    }
  };

  /** `compact`: só o ícone em telas médias (tabela), onde falta espaço para o rótulo. */
  const invoiceAction = (invoice: ClientInvoice, { className, compact = false }: { className?: string; compact?: boolean } = {}) => {
    const paid = invoice.status === 'Paga';
    const label = `${paid ? 'Desfazer pagamento' : 'Registrar pagamento'} de ${invoiceMonthLabel(invoice)}`;
    const Icon = paid ? Undo2 : Wallet;
    return (
      <Button
        variant={paid ? 'tertiary' : 'secondary'}
        size="sm"
        className={clsx(compact && 'max-lg:w-9 max-lg:px-0', className)}
        onClick={() => (paid ? setUndoInvoice(invoice) : setPaymentInvoice(invoice))}
        aria-label={label}
        title={compact ? label : undefined}
      >
        <Icon className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
        <span className={clsx(compact && 'max-lg:hidden')}>{paid ? 'Desfazer pagamento' : 'Registrar pagamento'}</span>
      </Button>
    );
  };

  return (
    <div className="space-y-6">
      <div className="space-y-3">
        {backLink}
        <PageHeader
          title={client.tradeName}
          description={
            <span className="mt-1 flex flex-wrap items-center gap-2">
              <Badge label={situation.label} tone={situation.tone} />
              <Badge label={client.isActive ? 'Ativo' : 'Inativo'} tone={client.isActive ? 'brand' : 'neutral'} />
            </span>
          }
          actions={
            <>
              <Button variant="secondary" onClick={() => setEditing(true)}>
                <Pencil className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
                Editar
              </Button>
              <Button variant="secondary" onClick={() => setPasswordOpen(true)}>
                <KeyRound className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
                Redefinir senha
              </Button>
              {client.isActive ? (
                <Button variant="danger" onClick={() => setConfirmToggle(true)}>
                  <Power className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
                  Desativar
                </Button>
              ) : (
                <Button onClick={() => setConfirmToggle(true)}>
                  <RotateCcw className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
                  Reativar
                </Button>
              )}
            </>
          }
        />
      </div>

      {error && (
        <Alert
          tone="error"
          title="Não foi possível atualizar os dados"
          action={
            <Button variant="secondary" size="sm" onClick={retry}>
              Tentar novamente
            </Button>
          }
        >
          {error}
        </Alert>
      )}

      {!client.isActive && (
        <Alert tone="info" title="Cliente desativado">
          O cliente e os alunos dele não conseguem entrar no VittaNexo até a reativação. Os dados continuam guardados.
        </Alert>
      )}

      <div className="grid gap-6 lg:grid-cols-[minmax(0,2fr)_minmax(0,1fr)]">
        <Card>
          <CardHeader title="Dados" />
          <dl className="grid gap-x-6 gap-y-4 sm:grid-cols-2">
            <Field label="Nome fantasia" value={client.tradeName} />
            <Field label="Razão social" value={client.legalName} />
            <Field label="CPF ou CNPJ" value={client.document ? <span className="tabular">{formatDocument(client.document)}</span> : null} />
            <Field label="Responsável" value={client.contactName} />
            <Field label="E-mail" value={client.email} />
            <Field label="Telefone" value={client.phone} />
            <Field label="Cidade / UF" value={location} />
            <Field label="Usuário de acesso" value={<span className="font-medium">{client.username}</span>} />
            <Field label="Observações" value={client.notes} className="sm:col-span-2 [&_dd]:whitespace-pre-line" />
          </dl>
        </Card>

        <div className="grid content-start gap-6 md:grid-cols-2 lg:grid-cols-1">
          <Card>
            <CardHeader title="Plano e uso" />
            <p className="tabular font-display text-metric text-text-primary">
              {formatCurrency(client.planAmount)}
              <span className="font-sans text-body-sm font-normal text-text-secondary"> /mês</span>
            </p>
            <p className="mt-1 text-body-sm text-text-secondary">Vence todo dia {client.dueDay}</p>

            <div className="mt-5">
              <div className="flex items-baseline justify-between gap-3 text-body-sm">
                <p className="font-medium text-text-primary">
                  Alunos <span className="tabular">{client.activeStudents} de {client.maxStudents}</span>
                  <span className="sr-only"> alunos ativos</span>
                </p>
                <p className={clsx('tabular font-semibold', level === 'full' ? 'text-state-error' : 'text-text-primary')}>
                  {formatPercent(Math.round(percent * 10) / 10)}
                </p>
              </div>
              <div
                className="mt-2 h-2 w-full overflow-hidden rounded-pill bg-brand-ink/6"
                role="meter"
                aria-label="Uso do limite de alunos"
                aria-valuemin={0}
                aria-valuemax={client.maxStudents}
                aria-valuenow={Math.min(client.activeStudents, client.maxStudents)}
                aria-valuetext={`${client.activeStudents} de ${client.maxStudents} alunos ativos`}
              >
                <div className={clsx('h-full rounded-pill', barColors[level])} style={{ width: `${Math.min(percent, 100)}%` }} />
              </div>
              {usageNotes[level] && (
                <p className={clsx('mt-1.5 text-caption font-medium', level === 'full' ? 'text-state-error' : 'text-text-primary')}>
                  {usageNotes[level]}
                </p>
              )}
            </div>

            <p className="mt-5 border-t border-border-subtle/70 pt-4 text-body-sm text-text-secondary">
              Lotação padrão dos horários:{' '}
              <span className="font-medium text-text-primary">
                {studentsLabel(client.defaultSlotCapacity)} por horário
              </span>
            </p>
          </Card>

          <Card>
            <CardHeader title="Situação" />
            <Badge label={situation.label} tone={situation.tone} />
            {client.situation === 'Atrasado' && (
              <>
                <p className="tabular mt-3 font-display text-metric text-state-error">{formatCurrency(client.overdueAmount)}</p>
                <p className="mt-1 text-body-sm text-text-secondary">
                  em atraso
                  {overdueInvoices.length > 0 &&
                    ` · ${overdueInvoices.length === 1 ? '1 mensalidade atrasada' : `${overdueInvoices.length} mensalidades atrasadas`}`}
                  {oldestOverdue && `, a mais antiga ${overdueLabel(oldestOverdue.daysOverdue)}`}
                </p>
              </>
            )}
            {client.situation === 'EmAberto' && nextOpen && (
              <p className="mt-3 text-body-sm text-text-secondary">
                Mensalidade de {invoiceMonthLabel(nextOpen)} de{' '}
                <span className="tabular font-medium text-text-primary">{formatCurrency(nextOpen.amount)}</span> vence em{' '}
                <span className="tabular font-medium text-text-primary">{formatCalendarDate(nextOpen.dueDate)}</span>.
              </p>
            )}
            {client.situation === 'EmDia' && <p className="mt-3 text-body-sm text-text-secondary">Nenhuma mensalidade em aberto ou atrasada.</p>}
          </Card>
        </div>
      </div>

      <Card padding="none" className="overflow-hidden">
        <div className="px-5 pt-5 sm:px-6 sm:pt-6">
          <CardHeader title="Mensalidades da plataforma" description="Da mais recente para a mais antiga." />
        </div>

        {invoices.length === 0 ? (
          <EmptyState icon={Receipt} title="Nenhuma mensalidade" message="As mensalidades aparecem aqui a partir do mês do cadastro." />
        ) : (
          <>
            {/* Tabela (telas médias e grandes) */}
            <table className="hidden w-full text-body-sm md:table">
              <thead>
                <tr className="border-y border-border-subtle/70 bg-surface-default/60 text-left text-caption uppercase tracking-wider text-text-secondary">
                  <th scope="col" className="px-5 py-3 font-medium lg:px-6">Mês</th>
                  <th scope="col" className="px-3 py-3 font-medium">Vencimento</th>
                  <th scope="col" className="px-3 py-3 text-right font-medium">Valor</th>
                  <th scope="col" className="px-3 py-3 font-medium">Situação</th>
                  <th scope="col" className="px-3 py-3 font-medium">Pagamento</th>
                  <th scope="col" className="py-3 pl-3 pr-5 text-right font-medium lg:pr-6">
                    <span className="sr-only">Ações</span>
                  </th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border-subtle/70">
                {invoices.map((invoice) => (
                  <tr key={invoice.id} className="align-top">
                    <td className="whitespace-nowrap px-5 py-4 font-semibold text-text-primary lg:px-6">{invoiceMonthLabel(invoice)}</td>
                    <td className="tabular whitespace-nowrap px-3 py-4 text-text-primary">{formatCalendarDate(invoice.dueDate)}</td>
                    <td className="tabular whitespace-nowrap px-3 py-4 text-right text-text-primary">{formatCurrency(invoice.amount)}</td>
                    <td className="px-3 py-4">
                      <InvoiceStatusBadge invoice={invoice} />
                    </td>
                    <td className="max-w-0 px-3 py-4 lg:w-[28%]">
                      <PaymentInfo invoice={invoice} />
                    </td>
                    <td className="py-3 pl-3 pr-5 text-right lg:pr-6">{invoiceAction(invoice, { compact: true })}</td>
                  </tr>
                ))}
              </tbody>
            </table>

            {/* Lista (telas pequenas) */}
            <ul className="divide-y divide-border-subtle/70 border-t border-border-subtle/70 md:hidden">
              {invoices.map((invoice) => (
                <li key={invoice.id} className="p-5">
                  <div className="flex items-start justify-between gap-3">
                    <div className="min-w-0">
                      <p className="font-semibold text-text-primary">{invoiceMonthLabel(invoice)}</p>
                      <p className="tabular text-caption text-text-secondary">
                        {formatCurrency(invoice.amount)} · vence em {formatCalendarDate(invoice.dueDate)}
                      </p>
                    </div>
                    <div className="shrink-0 text-right">
                      <InvoiceStatusBadge invoice={invoice} />
                    </div>
                  </div>
                  {invoice.status === 'Paga' && (
                    <div className="mt-3 text-body-sm">
                      <p className="text-caption text-text-secondary">Pagamento</p>
                      <PaymentInfo invoice={invoice} />
                    </div>
                  )}
                  <div className="mt-3">{invoiceAction(invoice, { className: invoice.status === 'Paga' ? '-ml-3' : 'w-full' })}</div>
                </li>
              ))}
            </ul>
          </>
        )}
      </Card>

      <ClientFormModal
        open={editing}
        mode="edit"
        client={client}
        activeStudents={client.activeStudents}
        onClose={() => setEditing(false)}
        onSaved={(saved) => {
          setEditing(false);
          setLoaded(saved);
          toast.success(`${saved.tradeName} atualizado.`);
          reload();
        }}
      />

      <ClientPasswordModal
        open={passwordOpen}
        client={client}
        onClose={() => setPasswordOpen(false)}
        onDone={() => {
          setPasswordOpen(false);
          toast.success(
            `Senha redefinida. ${client.tradeName} deve entrar com o usuário ${client.username} e a senha provisória, e criar uma senha nova.`,
          );
        }}
      />

      <InvoicePaymentModal
        invoice={paymentInvoice}
        clientName={client.tradeName}
        onClose={() => setPaymentInvoice(null)}
        onSaved={(saved) => {
          setPaymentInvoice(null);
          toast.success(`Pagamento de ${invoiceMonthLabel(saved)} registrado.`);
          reload();
        }}
      />

      <ConfirmDialog
        open={confirmToggle}
        tone={client.isActive ? 'danger' : 'default'}
        title={client.isActive ? `Desativar ${client.tradeName}?` : `Reativar ${client.tradeName}?`}
        message={
          client.isActive
            ? 'O cliente e os alunos dele perdem o acesso ao VittaNexo até a reativação. Os dados ficam guardados.'
            : 'O cliente e os alunos ativos dele voltam a entrar no VittaNexo.'
        }
        confirmLabel={client.isActive ? 'Desativar cliente' : 'Reativar cliente'}
        loading={toggling}
        onConfirm={handleToggle}
        onCancel={() => setConfirmToggle(false)}
      />

      <ConfirmDialog
        open={!!undoInvoice}
        tone="danger"
        title={undoInvoice ? `Desfazer o pagamento de ${invoiceMonthLabel(undoInvoice)}?` : 'Desfazer pagamento?'}
        message="O pagamento registrado é removido e a mensalidade volta a ficar em aberto ou atrasada, conforme o vencimento."
        confirmLabel="Desfazer pagamento"
        loading={undoing}
        onConfirm={handleUndo}
        onCancel={() => setUndoInvoice(null)}
      />
    </div>
  );
}
