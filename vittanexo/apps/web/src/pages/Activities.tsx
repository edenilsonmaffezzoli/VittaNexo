import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router';
import { Layers, Plus } from 'lucide-react';
import {
  Badge,
  Button,
  Card,
  ConfirmDialog,
  EmptyState,
  ErrorMessage,
  PageHeader,
  PageSkeleton,
  SegmentedControl,
  useToast,
} from '../components';
import { ActivityFormModal } from '../components/activities/ActivityFormModal';
import {
  Activity,
  Professional,
  activateActivity,
  deactivateActivity,
  fetchActivities,
  fetchProfessionals,
} from '../services/activities';
import { getErrorMessage } from '../services/api';
import {
  SITUATION_FILTER_OPTIONS,
  SituationFilter,
  capacityLabel,
  durationLabel,
  filterBySituation,
  professionalLabel,
} from '../lib/activities';

function SituationBadge({ active }: { active: boolean }) {
  return <Badge label={active ? 'Ativa' : 'Inativa'} tone={active ? 'success' : 'neutral'} />;
}

/** Link para a grade de Horários da Atividade (lido pela tela Horários). */
const slotsPath = (activity: Activity) => `/slots?atividade=${encodeURIComponent(activity.id)}`;

function ActivityName({ activity }: { activity: Activity }) {
  return (
    <div className="min-w-0">
      <Link
        to={slotsPath(activity)}
        className="block truncate font-semibold text-text-primary underline-offset-2 hover:text-text-link hover:underline"
        title={`Ver os horários de ${activity.name}`}
      >
        {activity.name}
      </Link>
      {activity.description && <p className="truncate text-caption text-text-secondary">{activity.description}</p>}
    </div>
  );
}

/** Cadastro de Atividades do Cliente (Requisitos 1 e 11.2). */
export default function Activities() {
  const toast = useToast();
  const [activities, setActivities] = useState<Activity[]>([]);
  const [professionals, setProfessionals] = useState<Professional[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');
  const [filter, setFilter] = useState<SituationFilter>('all');
  // undefined = modal fechado; null = cadastro; Atividade = edição
  const [editing, setEditing] = useState<Activity | null | undefined>(undefined);
  const [deactivateTarget, setDeactivateTarget] = useState<Activity | null>(null);
  const [togglingId, setTogglingId] = useState<string | null>(null);

  const load = useCallback(async () => {
    try {
      const [activityList, professionalList] = await Promise.all([fetchActivities(), fetchProfessionals()]);
      setActivities(activityList);
      setProfessionals(professionalList);
      setError('');
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao carregar as atividades'));
    } finally {
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga de dados: o estado só muda depois do await, com a resposta
    load();
  }, [load]);

  const retry = () => {
    setError('');
    setIsLoading(true);
    load();
  };

  const handleSaved = (saved: Activity) => {
    const created = editing === null;
    setEditing(undefined);
    toast.success(created ? `Atividade ${saved.name} cadastrada.` : `Atividade ${saved.name} atualizada.`);
    load();
  };

  const setActive = async (activity: Activity, active: boolean) => {
    setTogglingId(activity.id);
    try {
      const saved = active ? await activateActivity(activity.id) : await deactivateActivity(activity.id);
      toast.success(active ? `${saved.name} reativada.` : `${saved.name} desativada.`);
      setDeactivateTarget(null);
    } catch (err) {
      toast.error(getErrorMessage(err, 'Erro ao atualizar a atividade'));
    } finally {
      setTogglingId(null);
      load();
    }
  };

  const visible = filterBySituation(activities, filter);
  const activeCount = activities.filter((a) => a.isActive).length;

  const actions = (activity: Activity) => (
    <div className="flex items-center justify-end gap-1">
      <Button variant="tertiary" size="sm" onClick={() => setEditing(activity)} aria-label={`Editar ${activity.name}`}>
        Editar
      </Button>
      {activity.isActive ? (
        <Button variant="tertiary" size="sm" onClick={() => setDeactivateTarget(activity)} aria-label={`Desativar ${activity.name}`}>
          Desativar
        </Button>
      ) : (
        <Button
          variant="secondary"
          size="sm"
          loading={togglingId === activity.id}
          onClick={() => setActive(activity, true)}
          aria-label={`Reativar ${activity.name}`}
        >
          Reativar
        </Button>
      )}
    </div>
  );

  const newButton = (
    <Button onClick={() => setEditing(null)}>
      <Plus className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
      Nova atividade
    </Button>
  );

  const description = !isLoading && !error
    ? activities.length === 0
      ? 'Cadastre os serviços do estúdio, como Pilates ou Massagem.'
      : `${activeCount} de ${activities.length} ${activities.length === 1 ? 'atividade ativa' : 'atividades ativas'}`
    : undefined;

  return (
    <div className="space-y-6">
      <PageHeader eyebrow="Gestão" title="Atividades" description={description} actions={newButton} />

      {isLoading ? (
        <PageSkeleton stats={0} rows={4} label="Carregando atividades" />
      ) : error ? (
        <ErrorMessage message={error} onRetry={retry} />
      ) : activities.length === 0 ? (
        <Card>
          <EmptyState
            icon={Layers}
            title="Nenhuma atividade"
            message="Cadastre a primeira atividade para montar a grade de horários."
            actionLabel="Nova atividade"
            onAction={() => setEditing(null)}
          />
        </Card>
      ) : (
        <>
          <SegmentedControl label="Situação das atividades" value={filter} onChange={setFilter} options={SITUATION_FILTER_OPTIONS} />

          {visible.length === 0 ? (
            <Card>
              <EmptyState
                icon={Layers}
                title={filter === 'active' ? 'Nenhuma atividade ativa' : 'Nenhuma atividade inativa'}
                message="Troque o filtro para ver as demais atividades."
              />
            </Card>
          ) : (
            <Card padding="none" className="overflow-hidden">
              {/* Tabela (telas grandes): com o menu lateral, as colunas e as ações só cabem a partir de xl */}
              <table className="hidden w-full table-fixed text-body-sm xl:table">
                <thead>
                  <tr className="border-b border-border-subtle/70 bg-surface-default/60 text-left text-caption uppercase tracking-wider text-text-secondary">
                    <th scope="col" className="w-[22%] px-6 py-3 font-medium">Atividade</th>
                    <th scope="col" className="px-3 py-3 font-medium">Duração</th>
                    <th scope="col" className="w-[12%] px-3 py-3 font-medium">Lotação</th>
                    <th scope="col" className="w-[16%] px-3 py-3 font-medium">Responsável padrão</th>
                    <th scope="col" className="px-3 py-3 text-right font-medium">Horários</th>
                    <th scope="col" className="px-3 py-3 text-right font-medium">Alunos</th>
                    <th scope="col" className="px-3 py-3 font-medium">Situação</th>
                    <th scope="col" className="w-[17%] px-6 py-3 text-right font-medium">
                      <span className="sr-only">Ações</span>
                    </th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-border-subtle/70">
                  {visible.map((activity) => (
                    <tr key={activity.id} className="transition-colors hover:bg-surface-default/50">
                      <td className="px-6 py-4">
                        <ActivityName activity={activity} />
                      </td>
                      <td className="tabular px-3 py-4 text-text-primary">{durationLabel(activity.defaultDurationMinutes)}</td>
                      <td className="tabular whitespace-nowrap px-3 py-4 text-text-primary">{capacityLabel(activity.defaultCapacity)}</td>
                      <td className="truncate px-3 py-4 text-text-primary">{professionalLabel(activity.defaultProfessionalName)}</td>
                      <td className="tabular px-3 py-4 text-right text-text-primary">{activity.slotCount}</td>
                      <td className="tabular px-3 py-4 text-right text-text-primary">{activity.enrolledStudents}</td>
                      <td className="px-3 py-4">
                        <SituationBadge active={activity.isActive} />
                      </td>
                      <td className="px-6 py-4 text-right">{actions(activity)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>

              {/* Lista (celular, tablet e notebook pequeno) */}
              <ul className="divide-y divide-border-subtle/70 xl:hidden">
                {visible.map((activity) => (
                  <li key={activity.id} className="p-5">
                    <div className="flex items-start justify-between gap-3">
                      <ActivityName activity={activity} />
                      <SituationBadge active={activity.isActive} />
                    </div>
                    <dl className="mt-3 grid grid-cols-2 gap-x-4 gap-y-2 text-body-sm sm:grid-cols-5">
                      <div>
                        <dt className="text-caption text-text-secondary">Duração</dt>
                        <dd className="tabular text-text-primary">{durationLabel(activity.defaultDurationMinutes)}</dd>
                      </div>
                      <div>
                        <dt className="text-caption text-text-secondary">Lotação</dt>
                        <dd className="tabular text-text-primary">{capacityLabel(activity.defaultCapacity)}</dd>
                      </div>
                      <div className="min-w-0">
                        <dt className="text-caption text-text-secondary">Responsável padrão</dt>
                        <dd className="truncate text-text-primary">{professionalLabel(activity.defaultProfessionalName)}</dd>
                      </div>
                      <div>
                        <dt className="text-caption text-text-secondary">Horários</dt>
                        <dd className="tabular text-text-primary">{activity.slotCount}</dd>
                      </div>
                      <div>
                        <dt className="text-caption text-text-secondary">Alunos</dt>
                        <dd className="tabular text-text-primary">{activity.enrolledStudents}</dd>
                      </div>
                    </dl>
                    <div className="mt-2 -mr-2">{actions(activity)}</div>
                  </li>
                ))}
              </ul>
            </Card>
          )}
        </>
      )}

      <ActivityFormModal
        open={editing !== undefined}
        activity={editing}
        professionals={professionals}
        onClose={() => setEditing(undefined)}
        onSaved={handleSaved}
      />

      {/* Requisito 11.4 */}
      <ConfirmDialog
        open={!!deactivateTarget}
        title={deactivateTarget ? `Desativar ${deactivateTarget.name}?` : 'Desativar atividade?'}
        message="Novos agendamentos e horários ficam bloqueados. As aulas já marcadas continuam valendo."
        confirmLabel="Desativar"
        tone="danger"
        loading={!!deactivateTarget && togglingId === deactivateTarget.id}
        onConfirm={() => deactivateTarget && setActive(deactivateTarget, false)}
        onCancel={() => setDeactivateTarget(null)}
      />
    </div>
  );
}
