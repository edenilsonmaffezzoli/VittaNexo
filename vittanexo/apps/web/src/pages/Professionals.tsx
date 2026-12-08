import { useCallback, useEffect, useRef, useState } from 'react';
import { Contact, UserPlus, X } from 'lucide-react';
import {
  Alert,
  Badge,
  Button,
  Card,
  EmptyState,
  ErrorMessage,
  PageHeader,
  PageSkeleton,
  SegmentedControl,
  useToast,
} from '../components';
import { ProfessionalFormModal } from '../components/activities/ProfessionalFormModal';
import { Professional, activateProfessional, deactivateProfessional, fetchProfessionals } from '../services/activities';
import { getErrorMessage } from '../services/api';
import { PROFESSIONAL_FILTER_OPTIONS, SituationFilter, contactLabel, filterBySituation, ownSlotsLabel } from '../lib/activities';
import { initials } from '../lib/format';

function SituationBadge({ active }: { active: boolean }) {
  return <Badge label={active ? 'Ativo' : 'Inativo'} tone={active ? 'success' : 'neutral'} />;
}

/** Atividades em que é Responsável padrão e quantos Horários tem como Responsável próprio. */
function ResponsibleFor({ professional }: { professional: Professional }) {
  const slots = ownSlotsLabel(professional.slotCount);
  if (professional.activities.length === 0 && !slots) {
    return <span className="text-text-secondary">—</span>;
  }
  return (
    <div className="flex flex-wrap items-center gap-1.5">
      {professional.activities.map((a) => (
        <Badge key={a.id} label={a.name} tone="brand" className="max-w-full truncate" />
      ))}
      {slots && <span className="text-caption text-text-secondary">{slots}</span>}
    </div>
  );
}

/** Cadastro de Profissionais do Cliente (Requisitos 2 e 11.3). */
export default function Professionals() {
  const toast = useToast();
  const [professionals, setProfessionals] = useState<Professional[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');
  const [filter, setFilter] = useState<SituationFilter>('all');
  // undefined = modal fechado; null = cadastro; Profissional = edição
  const [editing, setEditing] = useState<Professional | null | undefined>(undefined);
  const [togglingId, setTogglingId] = useState<string | null>(null);
  // Recusa da desativação com os vínculos (Requisito 2.5)
  const [refusal, setRefusal] = useState<{ name: string; message: string } | null>(null);
  const refusalRef = useRef<HTMLDivElement>(null);

  const load = useCallback(async () => {
    try {
      setProfessionals(await fetchProfessionals());
      setError('');
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao carregar os profissionais'));
    } finally {
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga de dados: o estado só muda depois do await, com a resposta
    load();
  }, [load]);

  useEffect(() => {
    if (refusal) refusalRef.current?.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
  }, [refusal]);

  const retry = () => {
    setError('');
    setIsLoading(true);
    load();
  };

  const handleSaved = (saved: Professional) => {
    const created = editing === null;
    setEditing(undefined);
    toast.success(created ? `Profissional ${saved.name} cadastrado.` : `Profissional ${saved.name} atualizado.`);
    load();
  };

  const setActive = async (professional: Professional, active: boolean) => {
    setTogglingId(professional.id);
    setRefusal(null);
    try {
      const saved = active ? await activateProfessional(professional.id) : await deactivateProfessional(professional.id);
      toast.success(active ? `Profissional ${saved.name} reativado.` : `Profissional ${saved.name} desativado.`);
    } catch (err) {
      const message = getErrorMessage(err, 'Erro ao atualizar o profissional');
      if (active) toast.error(message);
      else setRefusal({ name: professional.name, message });
    } finally {
      setTogglingId(null);
      load();
    }
  };

  const visible = filterBySituation(professionals, filter);
  const activeCount = professionals.filter((p) => p.isActive).length;

  const actions = (professional: Professional) => (
    <div className="flex items-center justify-end gap-1">
      <Button variant="tertiary" size="sm" onClick={() => setEditing(professional)} aria-label={`Editar ${professional.name}`}>
        Editar
      </Button>
      <Button
        variant={professional.isActive ? 'tertiary' : 'secondary'}
        size="sm"
        loading={togglingId === professional.id}
        onClick={() => setActive(professional, !professional.isActive)}
        aria-label={`${professional.isActive ? 'Desativar' : 'Reativar'} ${professional.name}`}
      >
        {professional.isActive ? 'Desativar' : 'Reativar'}
      </Button>
    </div>
  );

  const newButton = (
    <Button onClick={() => setEditing(null)}>
      <UserPlus className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
      Novo profissional
    </Button>
  );

  const description = !isLoading && !error
    ? professionals.length === 0
      ? 'Cadastre quem atende no estúdio para indicar o responsável de cada horário.'
      : `${activeCount} de ${professionals.length} ${professionals.length === 1 ? 'profissional ativo' : 'profissionais ativos'}`
    : undefined;

  return (
    <div className="space-y-6">
      <PageHeader eyebrow="Gestão" title="Profissionais" description={description} actions={newButton} />

      {refusal && (
        <div ref={refusalRef} className="scroll-my-4">
          <Alert
            tone="error"
            title={`Não foi possível desativar ${refusal.name}`}
            action={
              <button
                type="button"
                onClick={() => setRefusal(null)}
                aria-label="Fechar aviso"
                className="flex h-8 w-8 items-center justify-center rounded-md text-text-secondary transition-colors hover:bg-brand-ink/5 hover:text-text-primary"
              >
                <X className="h-4 w-4" strokeWidth={1.75} />
              </button>
            }
          >
            {refusal.message}
          </Alert>
        </div>
      )}

      {isLoading ? (
        <PageSkeleton stats={0} rows={4} label="Carregando profissionais" />
      ) : error ? (
        <ErrorMessage message={error} onRetry={retry} />
      ) : professionals.length === 0 ? (
        <Card>
          <EmptyState
            icon={Contact}
            title="Nenhum profissional"
            message="Cadastre o primeiro profissional do estúdio."
            actionLabel="Novo profissional"
            onAction={() => setEditing(null)}
          />
        </Card>
      ) : (
        <>
          <SegmentedControl label="Situação dos profissionais" value={filter} onChange={setFilter} options={PROFESSIONAL_FILTER_OPTIONS} />

          {visible.length === 0 ? (
            <Card>
              <EmptyState
                icon={Contact}
                title={filter === 'active' ? 'Nenhum profissional ativo' : 'Nenhum profissional inativo'}
                message="Troque o filtro para ver os demais profissionais."
              />
            </Card>
          ) : (
            <Card padding="none" className="overflow-hidden">
              {/* Tabela (telas grandes) */}
              <table className="hidden w-full table-fixed text-body-sm xl:table">
                <thead>
                  <tr className="border-b border-border-subtle/70 bg-surface-default/60 text-left text-caption uppercase tracking-wider text-text-secondary">
                    <th scope="col" className="w-[24%] px-6 py-3 font-medium">Profissional</th>
                    <th scope="col" className="w-[26%] px-3 py-3 font-medium">Contato</th>
                    <th scope="col" className="px-3 py-3 font-medium">Responsável por</th>
                    <th scope="col" className="w-[10%] px-3 py-3 font-medium">Situação</th>
                    <th scope="col" className="w-[17%] px-6 py-3 text-right font-medium">
                      <span className="sr-only">Ações</span>
                    </th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-border-subtle/70">
                  {visible.map((professional) => (
                    <tr key={professional.id} className="transition-colors hover:bg-surface-default/50">
                      <td className="px-6 py-4">
                        <div className="flex min-w-0 items-center gap-3">
                          <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-brand-mint/60 text-caption font-bold text-brand-ink">
                            {initials(professional.name)}
                          </span>
                          <p className="truncate font-semibold text-text-primary">{professional.name}</p>
                        </div>
                      </td>
                      <td className="truncate px-3 py-4 text-text-secondary" title={contactLabel(professional)}>
                        {contactLabel(professional)}
                      </td>
                      <td className="px-3 py-4">
                        <ResponsibleFor professional={professional} />
                      </td>
                      <td className="px-3 py-4">
                        <SituationBadge active={professional.isActive} />
                      </td>
                      <td className="px-6 py-4 text-right">{actions(professional)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>

              {/* Lista (celular, tablet e notebook pequeno) */}
              <ul className="divide-y divide-border-subtle/70 xl:hidden">
                {visible.map((professional) => (
                  <li key={professional.id} className="p-5">
                    <div className="flex items-start justify-between gap-3">
                      <div className="min-w-0">
                        <p className="truncate font-semibold text-text-primary">{professional.name}</p>
                        <p className="truncate text-caption text-text-secondary">{contactLabel(professional)}</p>
                      </div>
                      <SituationBadge active={professional.isActive} />
                    </div>
                    <div className="mt-3 text-body-sm">
                      <p className="mb-1 text-caption text-text-secondary">Responsável por</p>
                      <ResponsibleFor professional={professional} />
                    </div>
                    <div className="mt-2 -mr-2">{actions(professional)}</div>
                  </li>
                ))}
              </ul>
            </Card>
          )}
        </>
      )}

      <ProfessionalFormModal
        open={editing !== undefined}
        professional={editing}
        onClose={() => setEditing(undefined)}
        onSaved={handleSaved}
      />
    </div>
  );
}
