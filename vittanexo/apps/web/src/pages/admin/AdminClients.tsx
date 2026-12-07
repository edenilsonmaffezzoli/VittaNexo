import { useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router';
import clsx from 'clsx';
import { Building2, ChevronRight, Pencil, Plus, Search, SearchX } from 'lucide-react';
import { Alert, Badge, Button, Card, EmptyState, ErrorMessage, Input, PageHeader, PageSkeleton, Select, useToast } from '../../components';
import { ClientFormModal } from '../../components/admin/ClientFormModal';
import { useEnsureCurrentMonth } from '../../hooks/useEnsureCurrentMonth';
import { ClientDetail, ClientListItem, fetchClient, fetchClients } from '../../services/admin';
import { getErrorMessage } from '../../services/api';
import { formatCurrency } from '../../lib/format';
import { usageLevel, UsageLevel } from '../../lib/adminDashboard';
import {
  ActiveFilter,
  ClientFilters,
  EMPTY_FILTERS,
  SITUATION_OPTIONS,
  SituationFilter,
  clientSituation,
  clientsCount,
  filterClients,
  hasActiveFilters,
  usagePercent,
} from '../../lib/clients';

const barColors: Record<UsageLevel, string> = {
  normal: 'bg-brand-teal',
  warning: 'bg-state-warning',
  full: 'bg-state-error',
};

/** Formulário aberto: cadastro ou edição de um Cliente já carregado. */
type FormState = { mode: 'create' } | { mode: 'edit'; client: ClientDetail };

function SituationBadge({ item }: { item: ClientListItem }) {
  const situation = clientSituation(item.situation);
  return <Badge label={situation.label} tone={situation.tone} />;
}

function ActiveBadge({ active }: { active: boolean }) {
  return <Badge label={active ? 'Ativo' : 'Inativo'} tone={active ? 'brand' : 'neutral'} />;
}

/** "N de M" com uma barra curta do uso do limite. */
function StudentsUsage({ item, className }: { item: ClientListItem; className?: string }) {
  const percent = usagePercent(item.activeStudents, item.maxStudents);
  const level = usageLevel(percent);
  return (
    <div className={clsx('min-w-0', className)}>
      <p className="tabular whitespace-nowrap text-text-primary">
        {item.activeStudents} de {item.maxStudents}
        <span className="sr-only"> alunos ativos</span>
      </p>
      <div className="mt-1.5 h-1.5 w-full max-w-24 overflow-hidden rounded-pill bg-brand-ink/6" aria-hidden="true">
        <div className={clsx('h-full rounded-pill', barColors[level])} style={{ width: `${Math.min(percent, 100)}%` }} />
      </div>
    </div>
  );
}

function PlanSummary({ item }: { item: ClientListItem }) {
  return (
    <div>
      <p className="tabular whitespace-nowrap text-text-primary">{formatCurrency(item.planAmount)}</p>
      <p className="whitespace-nowrap text-caption text-text-secondary">vence dia {item.dueDay}</p>
    </div>
  );
}

/** Lista de Clientes do ADM com busca, filtros, cadastro e edição (Requisitos 2 e 8.1 a 8.3). */
export default function AdminClients() {
  const toast = useToast();
  // As mensalidades do mês são geradas antes da primeira carga (Requisito 5.2).
  const ready = useEnsureCurrentMonth();

  const [clients, setClients] = useState<ClientListItem[] | null>(null);
  const [error, setError] = useState('');
  const [reloadKey, setReloadKey] = useState(0);
  const [filters, setFilters] = useState<ClientFilters>(EMPTY_FILTERS);

  const [formState, setFormState] = useState<FormState | null>(null);
  const [loadingEditId, setLoadingEditId] = useState<string | null>(null);

  useEffect(() => {
    if (!ready) return;
    let active = true;
    fetchClients().then(
      (items) => {
        if (!active) return;
        setClients(items);
        setError('');
      },
      (err) => {
        if (active) setError(getErrorMessage(err, 'Erro ao carregar os clientes'));
      },
    );
    return () => {
      active = false;
    };
  }, [ready, reloadKey]);

  const reload = () => setReloadKey((n) => n + 1);

  const retry = () => {
    setError('');
    reload();
  };

  // Busca a cada tecla sobre a lista já carregada, sem nova requisição.
  const visible = useMemo(() => (clients ? filterClients(clients, filters) : []), [clients, filters]);
  const filtering = hasActiveFilters(filters);

  const setFilter = <K extends keyof ClientFilters>(key: K, value: ClientFilters[K]) => setFilters((f) => ({ ...f, [key]: value }));

  const openEdit = async (item: ClientListItem) => {
    setLoadingEditId(item.id);
    try {
      const client = await fetchClient(item.id);
      setFormState({ mode: 'edit', client });
    } catch (err) {
      toast.error(getErrorMessage(err, 'Não foi possível abrir o cliente.'));
    } finally {
      setLoadingEditId(null);
    }
  };

  const handleSaved = (saved: ClientDetail) => {
    const wasCreate = formState?.mode === 'create';
    setFormState(null);
    toast.success(wasCreate ? 'Cliente cadastrado. Informe ao cliente o usuário e a senha provisória.' : `${saved.tradeName} atualizado.`);
    reload();
  };

  const newButton = (
    <Button onClick={() => setFormState({ mode: 'create' })}>
      <Plus className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
      Novo cliente
    </Button>
  );

  /** `compact`: só o ícone (tabela em telas médias, onde falta espaço). */
  const editButton = (item: ClientListItem, { className, compact = false }: { className?: string; compact?: boolean } = {}) => (
    <Button
      variant="tertiary"
      size="sm"
      // Fica acima do link que cobre a linha
      className={clsx('relative z-10', compact && 'max-lg:w-9 max-lg:px-0', className)}
      loading={loadingEditId === item.id}
      onClick={() => openEdit(item)}
      aria-label={`Editar ${item.tradeName}`}
      title={compact ? `Editar ${item.tradeName}` : undefined}
    >
      <Pencil className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
      <span className={clsx(compact && 'max-lg:hidden')}>Editar</span>
    </Button>
  );

  const description = clients
    ? filtering
      ? `${visible.length} de ${clientsCount(clients.length)}`
      : `${clientsCount(clients.length)} cadastrado${clients.length === 1 ? '' : 's'}`
    : 'Estúdios e profissionais que usam o VittaNexo.';

  let content: React.ReactNode;
  if (!clients && error) {
    content = <ErrorMessage message={error} onRetry={retry} />;
  } else if (!clients) {
    content = <PageSkeleton stats={0} rows={5} label="Carregando clientes" />;
  } else if (clients.length === 0) {
    content = (
      <Card>
        <EmptyState
          icon={Building2}
          title="Nenhum cliente"
          message="Cadastre o primeiro estúdio ou profissional que vai usar o VittaNexo."
          actionLabel="Novo cliente"
          onAction={() => setFormState({ mode: 'create' })}
        />
      </Card>
    );
  } else {
    content = (
      <>
        <Card padding="sm">
          {/* No celular a busca ocupa a linha toda e os dois filtros ficam lado a lado. */}
          <div className="grid grid-cols-2 gap-3 md:grid-cols-[minmax(0,1fr)_10rem_9rem] lg:grid-cols-[minmax(0,1fr)_12rem_10rem] [&>*:first-child]:col-span-2 md:[&>*:first-child]:col-span-1">
            <Input
              label="Buscar"
              type="search"
              value={filters.search}
              onChange={(e) => setFilter('search', e.target.value)}
              placeholder="Nome, responsável, e-mail ou usuário"
              leading={<Search className="h-[18px] w-[18px]" strokeWidth={1.75} />}
              autoComplete="off"
            />
            <Select label="Situação" value={filters.situation} onChange={(e) => setFilter('situation', e.target.value as SituationFilter)}>
              <option value="all">Todas</option>
              {SITUATION_OPTIONS.map((o) => (
                <option key={o.value} value={o.value}>
                  {o.label}
                </option>
              ))}
            </Select>
            <Select label="Status" value={filters.active} onChange={(e) => setFilter('active', e.target.value as ActiveFilter)}>
              <option value="all">Todos</option>
              <option value="active">Ativos</option>
              <option value="inactive">Inativos</option>
            </Select>
          </div>
        </Card>

        <p role="status" className="sr-only">
          {filtering ? `${visible.length} ${visible.length === 1 ? 'cliente encontrado' : 'clientes encontrados'}` : ''}
        </p>

        {visible.length === 0 ? (
          <Card>
            <EmptyState
              icon={SearchX}
              title="Nenhum cliente encontrado"
              message="Nenhum cliente atende à busca e aos filtros escolhidos."
              actionLabel="Limpar filtros"
              onAction={() => setFilters(EMPTY_FILTERS)}
            />
          </Card>
        ) : (
          <Card padding="none" className="overflow-hidden">
            {/* Tabela (telas médias e grandes) */}
            <table className="hidden w-full text-body-sm md:table">
              <thead>
                <tr className="border-b border-border-subtle/70 bg-surface-default/60 text-left text-caption uppercase tracking-wider text-text-secondary">
                  <th scope="col" className="w-[34%] px-5 py-3 font-medium lg:w-[24%] lg:px-6">Cliente</th>
                  <th scope="col" className="hidden px-3 py-3 font-medium lg:table-cell lg:w-[18%]">Responsável</th>
                  <th scope="col" className="px-3 py-3 font-medium">Alunos</th>
                  <th scope="col" className="px-3 py-3 font-medium">Plano</th>
                  <th scope="col" className="px-3 py-3 font-medium">Situação</th>
                  <th scope="col" className="px-3 py-3 font-medium">Status</th>
                  <th scope="col" className="py-3 pl-3 pr-5 text-right font-medium lg:pr-6">
                    <span className="sr-only">Ações</span>
                  </th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border-subtle/70">
                {visible.map((item) => (
                  <tr key={item.id} className={clsx('relative transition-colors hover:bg-surface-default/60', !item.isActive && 'text-text-secondary')}>
                    <td className="max-w-0 px-5 py-4 lg:px-6">
                      {/* O link cobre a linha inteira (after:inset-0) para a linha toda abrir o detalhe. */}
                      <Link
                        to={`/admin/clients/${item.id}`}
                        className="block truncate font-semibold text-text-primary after:absolute after:inset-0 after:content-[''] hover:text-text-link"
                      >
                        {item.tradeName}
                      </Link>
                      <p className="truncate text-caption text-text-secondary">{item.email}</p>
                      {/* Sem a coluna Responsável (telas médias), o nome vai aqui. */}
                      <p className="truncate text-caption text-text-secondary lg:hidden">{item.contactName}</p>
                    </td>
                    <td className="hidden max-w-0 px-3 py-4 lg:table-cell">
                      <p className="truncate text-text-primary">{item.contactName}</p>
                      <p className="truncate text-caption text-text-secondary">{item.username}</p>
                    </td>
                    <td className="px-3 py-4">
                      <StudentsUsage item={item} className="w-20" />
                    </td>
                    <td className="px-3 py-4">
                      <PlanSummary item={item} />
                    </td>
                    <td className="px-3 py-4">
                      <SituationBadge item={item} />
                      {item.overdueAmount > 0 && (
                        <p className="tabular mt-1 whitespace-nowrap text-caption font-semibold text-state-error">
                          {formatCurrency(item.overdueAmount)} em atraso
                        </p>
                      )}
                    </td>
                    <td className="px-3 py-4">
                      <ActiveBadge active={item.isActive} />
                    </td>
                    <td className="py-4 pl-3 pr-3 text-right lg:pr-4">
                      <div className="flex items-center justify-end gap-1">
                        {editButton(item, { compact: true })}
                        <ChevronRight className="h-4 w-4 shrink-0 text-text-secondary" strokeWidth={1.75} aria-hidden="true" />
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>

            {/* Lista (telas pequenas) */}
            <ul className="divide-y divide-border-subtle/70 md:hidden">
              {visible.map((item) => (
                <li key={item.id} className="relative p-5 transition-colors hover:bg-surface-default/60">
                  <div className="flex items-start justify-between gap-3">
                    <div className="min-w-0">
                      <Link
                        to={`/admin/clients/${item.id}`}
                        className="block truncate font-semibold text-text-primary after:absolute after:inset-0 after:content-[''] hover:text-text-link"
                      >
                        {item.tradeName}
                      </Link>
                      <p className="truncate text-caption text-text-secondary">{item.contactName} · {item.email}</p>
                    </div>
                    <ChevronRight className="mt-0.5 h-5 w-5 shrink-0 text-text-secondary" strokeWidth={1.75} aria-hidden="true" />
                  </div>
                  <div className="mt-3 flex flex-wrap items-center gap-2">
                    <SituationBadge item={item} />
                    <ActiveBadge active={item.isActive} />
                    {item.overdueAmount > 0 && (
                      <span className="tabular text-caption font-semibold text-state-error">{formatCurrency(item.overdueAmount)} em atraso</span>
                    )}
                  </div>
                  <div className="mt-3 flex items-end justify-between gap-4 text-body-sm">
                    <div className="flex gap-6">
                      <div>
                        <p className="text-caption text-text-secondary">Alunos</p>
                        <StudentsUsage item={item} className="w-20" />
                      </div>
                      <div>
                        <p className="text-caption text-text-secondary">Plano</p>
                        <PlanSummary item={item} />
                      </div>
                    </div>
                    {editButton(item, { className: '-mr-2' })}
                  </div>
                </li>
              ))}
            </ul>
          </Card>
        )}
      </>
    );
  }

  return (
    <div className="space-y-6">
      <PageHeader eyebrow="Plataforma" title="Clientes" description={description} actions={newButton} />

      {clients && error && (
        <Alert
          tone="error"
          title="Não foi possível atualizar a lista"
          action={
            <Button variant="secondary" size="sm" onClick={retry}>
              Tentar novamente
            </Button>
          }
        >
          {error}
        </Alert>
      )}

      {content}

      <ClientFormModal
        open={formState !== null}
        mode={formState?.mode ?? 'create'}
        client={formState?.mode === 'edit' ? formState.client : null}
        activeStudents={formState?.mode === 'edit' ? formState.client.activeStudents : 0}
        onClose={() => setFormState(null)}
        onSaved={handleSaved}
      />
    </div>
  );
}
