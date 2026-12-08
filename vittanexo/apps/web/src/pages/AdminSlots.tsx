import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router';
import { CalendarClock, Clock, Pencil, Plus, Trash2, UserRound, Users } from 'lucide-react';
import { api, AvailableSlot, AvailableSlotGrid, SaveAvailableSlotRequest, getErrorMessage } from '../services/api';
import { Activity, Professional, fetchActivities, fetchProfessionals, previewSlotProfessionalChange } from '../services/activities';
import { Alert, Badge, Button, Card, ConfirmDialog, ErrorMessage, Input, Modal, PageHeader, PageSkeleton, Select, Skeleton, useToast } from '../components';
import { TimeBlocksSection } from '../components/slots/TimeBlocksSection';
import { formatTime } from '../lib/format';
import { capacityLabel, durationLabel, professionalChangeWarning, professionalLabel } from '../lib/activities';
import {
  WEEKDAYS,
  addMinutes,
  deleteWarnings,
  editWarnings,
  pickActivityId,
  slotRange,
  suggestedTimes,
  weekdayLabel,
} from '../lib/slots';

interface SlotForm {
  dayOfWeek: number;
  startTime: string;
  endTime: string;
  capacity: string;
  /** Responsável próprio; vazio = padrão da Atividade. */
  professionalId: string;
}

/** Remoção esperando confirmação, com os avisos que o Cliente precisa ver antes. */
interface PendingDelete {
  title: string;
  warnings: string[];
  slot: AvailableSlot;
}

const newForm = (dayOfWeek: number, durationMinutes: number): SlotForm => {
  const { start, end } = suggestedTimes(new Date(), durationMinutes);
  return { dayOfWeek, startTime: start, endTime: end, capacity: '', professionalId: '' };
};

const pessoas = (n: number) => (n === 1 ? '1 pessoa' : `${n} pessoas`);
const aulasMarcadas = (n: number) => (n === 1 ? '1 aula marcada' : `${n} aulas marcadas`);

const activitiesLink = 'font-semibold text-text-link underline-offset-2 hover:underline';

/** Grade semanal de Horários, uma Atividade por vez (Requisitos 4.2, 4.11, 4.13, 5.4, 6 e 11.5). */
export default function AdminSlots() {
  const toast = useToast();
  const [searchParams, setSearchParams] = useSearchParams();

  const [activities, setActivities] = useState<Activity[]>([]);
  const [professionals, setProfessionals] = useState<Professional[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');

  // A grade carregada guarda a Atividade dela: com outra Atividade escolhida, a grade está carregando.
  const [grid, setGrid] = useState<AvailableSlotGrid | null>(null);
  const [gridError, setGridError] = useState<{ activityId: string; message: string } | null>(null);
  const gridRequest = useRef(0);

  const [editing, setEditing] = useState<AvailableSlot | null>(null);
  const [showForm, setShowForm] = useState(false);
  const [form, setForm] = useState<SlotForm>(() => newForm(1, 60));
  const [endTouched, setEndTouched] = useState(false);
  const [formError, setFormError] = useState('');
  // Avisos da alteração já mostrados no formulário: o segundo clique confirma.
  const [formWarnings, setFormWarnings] = useState<string[]>([]);
  const [isSaving, setIsSaving] = useState(false);

  const [pending, setPending] = useState<PendingDelete | null>(null);
  const [isConfirming, setIsConfirming] = useState(false);

  const loadLists = useCallback(async () => {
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

  const loadGrid = useCallback(async (activityId: string) => {
    const request = ++gridRequest.current;
    try {
      const response = await api.get<AvailableSlotGrid>('/api/availableslots', { params: { activityId } });
      if (request !== gridRequest.current) return;
      setGrid(response.data);
      setGridError(null);
    } catch (err) {
      if (request !== gridRequest.current) return;
      setGridError({ activityId, message: getErrorMessage(err, 'Erro ao carregar os horários') });
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga de dados: o estado só muda depois do await, com a resposta
    loadLists();
  }, [loadLists]);

  const selectedId = pickActivityId(activities, searchParams.get('atividade'));

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga de dados: o estado só muda depois do await, com a resposta
    if (selectedId) loadGrid(selectedId);
  }, [selectedId, loadGrid]);

  const retry = () => {
    setError('');
    setIsLoading(true);
    loadLists();
  };

  const retryGrid = () => {
    if (!selectedId) return;
    setGridError(null);
    loadGrid(selectedId);
  };

  const selectActivity = (id: string) => {
    setSearchParams((params) => {
      params.set('atividade', id);
      return params;
    });
  };

  const selected = activities.find((a) => a.id === selectedId) ?? null;
  const currentGrid = grid && grid.activity.id === selectedId ? grid : null;
  const currentGridError = gridError && gridError.activityId === selectedId ? gridError.message : '';
  const activity = currentGrid?.activity ?? null;
  const slots = currentGrid?.slots ?? [];
  const overCapacity = slots.filter((s) => s.overCapacityDays > 0);
  const hasActiveActivity = activities.some((a) => a.isActive);
  const canCreate = !!activity && activity.isActive;

  // Só Profissionais ativos podem ser escolhidos. O atual inativo continua visível para não trocar sem aviso.
  const professionalOptions = professionals.filter((p) => p.isActive || p.id === editing?.professionalId);
  const professionalName = (id: string) => professionals.find((p) => p.id === id)?.name ?? null;
  const defaultProfessionalOption = `Padrão da atividade (${professionalLabel(activity?.defaultProfessionalName)})`;

  // ---------- Formulário de horário ----------

  const openNew = (dayOfWeek = 1) => {
    if (!activity) return;
    setEditing(null);
    setForm(newForm(dayOfWeek, activity.defaultDurationMinutes));
    setEndTouched(false);
    setFormError('');
    setFormWarnings([]);
    setShowForm(true);
  };

  const openEdit = (slot: AvailableSlot) => {
    setEditing(slot);
    setForm({
      dayOfWeek: slot.dayOfWeek,
      startTime: formatTime(slot.startTime),
      endTime: formatTime(slot.endTime),
      capacity: slot.capacity === null ? '' : String(slot.capacity),
      professionalId: slot.professionalId ?? '',
    });
    setEndTouched(true);
    setFormError('');
    setFormWarnings([]);
    setShowForm(true);
  };

  // Qualquer mudança no formulário exige rever os avisos de novo.
  const update = (patch: Partial<SlotForm>) => {
    setForm((f) => ({ ...f, ...patch }));
    setFormError('');
    setFormWarnings([]);
  };

  const closeForm = () => {
    setShowForm(false);
    setEditing(null);
  };

  // O fim acompanha o início (+ duração padrão da Atividade) até o Cliente mexer nele (Requisito 4.2).
  const onStartChange = (value: string) => {
    const duration = activity?.defaultDurationMinutes ?? 60;
    update({ startTime: value, ...(endTouched || !value ? {} : { endTime: addMinutes(value, duration) }) });
  };

  const saveSlot = async (request: SaveAvailableSlotRequest) => {
    try {
      if (editing) {
        await api.put(`/api/availableslots/${editing.id}`, request);
        toast.success('Horário atualizado.');
      } else {
        await api.post('/api/availableslots', request);
        toast.success('Horário liberado.');
      }
      closeForm();
      loadGrid(request.activityId);
    } catch (err) {
      // Conflitos de grade (mesma Atividade ou mesmo Responsável) chegam com a mensagem da API.
      setFormError(getErrorMessage(err, 'Não foi possível salvar o horário.'));
    }
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!activity) return;
    if (!form.startTime || !form.endTime) {
      setFormError('Informe o início e o fim do horário.');
      return;
    }
    if (form.endTime <= form.startTime) {
      setFormError('O fim precisa ser depois do início.');
      return;
    }
    const capacity = form.capacity.trim() === '' ? null : Number(form.capacity);
    if (capacity !== null && (!Number.isInteger(capacity) || capacity < 1)) {
      setFormError('A lotação precisa ser um número inteiro a partir de 1, ou ficar vazia para usar a padrão.');
      return;
    }
    const professionalId = form.professionalId === '' ? null : form.professionalId;
    const request: SaveAvailableSlotRequest = {
      activityId: activity.id,
      dayOfWeek: form.dayOfWeek,
      startTime: `${form.startTime}:00`,
      endTime: `${form.endTime}:00`,
      capacity,
      professionalId,
    };

    setIsSaving(true);
    try {
      // Avisos ainda não mostrados: mostra e espera o segundo clique.
      if (editing && formWarnings.length === 0) {
        const warnings = editWarnings(
          editing,
          { dayOfWeek: form.dayOfWeek, startTime: form.startTime, endTime: form.endTime, capacity },
          activity.defaultCapacity,
        );
        // Requisito 5.4: a troca de Responsável informa quantas Aulas_Futuras passam para o novo.
        if ((editing.professionalId ?? null) !== professionalId) {
          const preview = await previewSlotProfessionalChange(editing.id, professionalId);
          if (preview.affectedBookings > 0) {
            const newName = professionalId ? professionalName(professionalId) : activity.defaultProfessionalName;
            warnings.push(professionalChangeWarning(preview.affectedBookings, newName));
          }
        }
        if (warnings.length > 0) {
          setFormWarnings(warnings);
          return;
        }
      }
      await saveSlot(request);
    } catch (err) {
      setFormError(getErrorMessage(err, 'Não foi possível salvar o horário.'));
    } finally {
      setIsSaving(false);
    }
  };

  // ---------- Remover ----------

  const deleteSlot = async (slot: AvailableSlot) => {
    try {
      await api.delete(`/api/availableslots/${slot.id}`);
      toast.success('Horário removido da grade.');
      loadGrid(slot.activityId);
    } catch (err) {
      toast.error(getErrorMessage(err, 'Não foi possível remover o horário.'));
    }
  };

  const askDelete = (slot: AvailableSlot) => {
    const warnings = deleteWarnings(slot);
    setPending({
      title: `Remover ${weekdayLabel(slot.dayOfWeek).toLowerCase()}, ${slotRange(slot)}?`,
      warnings: warnings.length > 0 ? warnings : ['O horário deixa de aparecer para os alunos agendarem.'],
      slot,
    });
  };

  const confirmPending = async () => {
    if (!pending) return;
    setIsConfirming(true);
    try {
      await deleteSlot(pending.slot);
    } finally {
      setIsConfirming(false);
      setPending(null);
    }
  };

  const newButton = (
    <Button onClick={() => openNew()} disabled={!canCreate}>
      <Plus className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
      Novo horário
    </Button>
  );

  const header = (
    <PageHeader
      eyebrow="Agenda"
      title="Horários liberados"
      description="Grade semanal de cada atividade, que vale para todas as semanas. O aluno só agenda nos horários liberados aqui."
      actions={activities.length > 0 ? newButton : undefined}
    />
  );

  if (isLoading) {
    return (
      <div className="space-y-6">
        {header}
        <PageSkeleton stats={0} rows={4} label="Carregando horários" />
      </div>
    );
  }

  if (error) {
    return (
      <div className="space-y-6">
        {header}
        <ErrorMessage message={error} onRetry={retry} />
      </div>
    );
  }

  return (
    <div className="space-y-6">
      {header}

      {/* Requisito 11.5 */}
      {!hasActiveActivity && (
        <Alert
          tone="info"
          title={activities.length === 0 ? 'Nenhuma atividade cadastrada' : 'Nenhuma atividade ativa'}
          action={
            <Link to="/activities" className={activitiesLink}>
              Cadastrar atividade
            </Link>
          }
        >
          A grade de horários é montada por atividade. Cadastre ou reative uma atividade para liberar horários.
        </Alert>
      )}

      {selected && (
        <Card>
          <div className="flex flex-col gap-5 lg:flex-row lg:items-start">
            <div className="lg:w-72 lg:shrink-0">
              <Select label="Atividade" value={selected.id} onChange={(e) => selectActivity(e.target.value)}>
                {activities.map((a) => (
                  <option key={a.id} value={a.id}>
                    {a.isActive ? a.name : `${a.name} (inativa)`}
                  </option>
                ))}
              </Select>
            </div>
            <div className="min-w-0 flex-1">
              {activity ? (
                <>
                  <dl className="grid grid-cols-2 gap-x-4 gap-y-3 text-body-sm sm:grid-cols-4" aria-label={`Resumo de ${activity.name}`}>
                    <div>
                      <dt className="text-caption text-text-secondary">Duração padrão</dt>
                      <dd className="tabular font-medium text-text-primary">{durationLabel(activity.defaultDurationMinutes)}</dd>
                    </div>
                    <div>
                      <dt className="text-caption text-text-secondary">Lotação padrão</dt>
                      <dd className="tabular font-medium text-text-primary">{capacityLabel(activity.defaultCapacity)}</dd>
                    </div>
                    <div className="min-w-0">
                      <dt className="text-caption text-text-secondary">Responsável padrão</dt>
                      <dd className="truncate font-medium text-text-primary">{professionalLabel(activity.defaultProfessionalName)}</dd>
                    </div>
                    <div>
                      <dt className="text-caption text-text-secondary">Situação</dt>
                      <dd>
                        <Badge label={activity.isActive ? 'Ativa' : 'Inativa'} tone={activity.isActive ? 'success' : 'neutral'} />
                      </dd>
                    </div>
                  </dl>
                  <p className="mt-3 text-body-sm text-text-secondary">
                    Os horários sem valor próprio usam a lotação e o responsável padrão.{' '}
                    <Link to="/activities" className={activitiesLink}>
                      Editar atividade
                    </Link>
                  </p>
                </>
              ) : currentGridError ? null : (
                <div className="grid grid-cols-2 gap-4 sm:grid-cols-4" aria-hidden="true">
                  {Array.from({ length: 4 }).map((_, i) => (
                    <div key={i} className="space-y-2">
                      <Skeleton className="h-3 w-20" />
                      <Skeleton className="h-4 w-24" />
                    </div>
                  ))}
                </div>
              )}
            </div>
          </div>
        </Card>
      )}

      {selected &&
        (currentGridError ? (
          <ErrorMessage message={currentGridError} onRetry={retryGrid} />
        ) : !currentGrid ? (
          <PageSkeleton stats={0} rows={3} label="Carregando horários" />
        ) : (
          <>
            {!canCreate && (
              <Alert tone="warning" title="Esta atividade está inativa">
                Novos horários e agendamentos ficam bloqueados; as aulas já marcadas continuam valendo. Para liberar horários,
                reative a atividade em{' '}
                <Link to="/activities" className={activitiesLink}>
                  Atividades
                </Link>
                .
              </Alert>
            )}

            {overCapacity.length > 0 && (
              <Alert tone="warning" title="Horários acima da lotação">
                {overCapacity.map((s) => `${weekdayLabel(s.dayOfWeek)} ${slotRange(s)}`).join(', ')}{' '}
                {overCapacity.length === 1 ? 'tem' : 'têm'} dia com mais alunos marcados que a lotação. Os agendamentos continuam; novos
                ficam bloqueados até abrir vaga.
              </Alert>
            )}

            <div className="grid gap-4 lg:grid-cols-2">
              {WEEKDAYS.map((day) => {
                const daySlots = slots.filter((s) => s.dayOfWeek === day.value);
                return (
                  <Card key={day.value} padding="none" className="overflow-hidden">
                    <div className="flex items-center justify-between gap-3 border-b border-border-subtle/70 px-5 py-3">
                      <h2 className="font-display text-body font-semibold text-text-primary">{day.label}</h2>
                      {canCreate && (
                        <Button variant="tertiary" size="sm" onClick={() => openNew(day.value)} aria-label={`Novo horário: ${day.label}`}>
                          <Plus className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
                          Adicionar
                        </Button>
                      )}
                    </div>
                    {daySlots.length === 0 ? (
                      <p className="px-5 py-4 text-body-sm text-text-secondary">Nenhum horário liberado.</p>
                    ) : (
                      <ul className="divide-y divide-border-subtle/70">
                        {daySlots.map((slot) => (
                          <li key={slot.id} className="flex flex-wrap items-center gap-x-4 gap-y-2 px-5 py-3">
                            {/* Largura mínima: no celular os botões descem para a linha de baixo */}
                            <div className="flex min-w-56 flex-1 items-start gap-3">
                              <Clock className="mt-0.5 h-[18px] w-[18px] shrink-0 text-text-secondary" strokeWidth={1.75} aria-hidden="true" />
                              <div className="min-w-0">
                                <p className="tabular flex flex-wrap items-center gap-2 whitespace-nowrap font-semibold text-text-primary">
                                  {slotRange(slot)}
                                  {slot.overCapacityDays > 0 && <Badge label="Acima da lotação" tone="warning" />}
                                </p>
                                {/* Requisito 4.13: lotação, Responsável e aulas marcadas */}
                                <p className="text-caption text-text-secondary">
                                  {slot.capacity === null ? `Padrão · até ${pessoas(slot.effectiveCapacity)}` : `Até ${pessoas(slot.effectiveCapacity)}`}
                                  {' · '}
                                  {slot.futureBookings > 0 ? aulasMarcadas(slot.futureBookings) : 'nenhuma aula marcada'}
                                </p>
                                <p className="flex min-w-0 items-center gap-1 text-caption text-text-secondary">
                                  <UserRound className="h-3.5 w-3.5 shrink-0" strokeWidth={1.75} aria-hidden="true" />
                                  <span className="truncate">
                                    <span className="sr-only">Responsável: </span>
                                    <span className="font-medium text-text-primary">{professionalLabel(slot.professionalName)}</span>
                                    {slot.professionalId === null && slot.professionalName !== null && ' (padrão)'}
                                  </span>
                                </p>
                              </div>
                            </div>
                            <div className="flex items-center gap-1">
                              <Button variant="tertiary" size="sm" onClick={() => openEdit(slot)} aria-label={`Editar ${slotRange(slot)}`}>
                                <Pencil className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
                                Editar
                              </Button>
                              <Button variant="tertiary" size="sm" onClick={() => askDelete(slot)} aria-label={`Remover ${slotRange(slot)}`}>
                                <Trash2 className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
                                Remover
                              </Button>
                            </div>
                          </li>
                        ))}
                      </ul>
                    )}
                  </Card>
                );
              })}
            </div>

            {slots.length === 0 && canCreate && (
              <Alert tone="info" title="Nenhum horário liberado">
                Enquanto a grade de {activity?.name} estiver vazia, os alunos não conseguem agendar nesta atividade.
              </Alert>
            )}
          </>
        ))}

      {activities.length > 0 && <TimeBlocksSection activities={activities} />}

      <Modal
        open={showForm}
        onClose={isSaving ? () => undefined : closeForm}
        title={editing ? 'Editar horário' : 'Novo horário'}
        description={
          activity
            ? `${activity.name}: o horário se repete toda semana, no dia escolhido.`
            : 'O horário se repete toda semana, no dia escolhido.'
        }
        size="sm"
        footer={
          <>
            <Button variant="secondary" onClick={closeForm} disabled={isSaving}>
              Cancelar
            </Button>
            <Button type="submit" form="horario" loading={isSaving}>
              {formWarnings.length > 0 ? 'Confirmar e salvar' : editing ? 'Salvar' : 'Liberar horário'}
            </Button>
          </>
        }
      >
        <form id="horario" onSubmit={handleSubmit} className="space-y-4" noValidate>
          <Select label="Dia da semana" value={form.dayOfWeek} onChange={(e) => update({ dayOfWeek: Number(e.target.value) })}>
            {WEEKDAYS.map((d) => (
              <option key={d.value} value={d.value}>
                {d.label}
              </option>
            ))}
          </Select>
          <div className="grid grid-cols-2 gap-4">
            <Input
              label="Início"
              type="time"
              value={form.startTime}
              onChange={(e) => onStartChange(e.target.value)}
              leading={<CalendarClock className="h-[18px] w-[18px]" strokeWidth={1.75} />}
              required
            />
            <Input
              label="Fim"
              type="time"
              value={form.endTime}
              onChange={(e) => {
                setEndTouched(true);
                update({ endTime: e.target.value });
              }}
              hint={activity && !editing ? `Duração padrão: ${durationLabel(activity.defaultDurationMinutes)}` : undefined}
              required
            />
          </div>
          <Input
            label="Lotação do horário (opcional)"
            type="number"
            min={1}
            value={form.capacity}
            placeholder={`Padrão: ${activity?.defaultCapacity ?? 1}`}
            hint={`Deixe vazio para usar a lotação padrão da atividade (${pessoas(activity?.defaultCapacity ?? 1)}).`}
            onChange={(e) => update({ capacity: e.target.value })}
            leading={<Users className="h-[18px] w-[18px]" strokeWidth={1.75} />}
          />
          <Select
            label="Responsável"
            value={form.professionalId}
            onChange={(e) => update({ professionalId: e.target.value })}
            hint={
              professionalOptions.length === 0
                ? 'Cadastre profissionais na tela Profissionais.'
                : 'O mesmo profissional não pode ter dois horários no mesmo período.'
            }
          >
            <option value="">{defaultProfessionalOption}</option>
            {professionalOptions.map((p) => (
              <option key={p.id} value={p.id}>
                {p.isActive ? p.name : `${p.name} (inativo)`}
              </option>
            ))}
          </Select>
          {formWarnings.length > 0 && (
            <Alert tone="warning" title="Este horário já tem aulas marcadas">
              {formWarnings.join(' ')} Clique em “Confirmar e salvar” para continuar.
            </Alert>
          )}
          {formError && <Alert tone="error">{formError}</Alert>}
        </form>
      </Modal>

      <ConfirmDialog
        open={pending !== null}
        title={pending?.title ?? ''}
        message={pending?.warnings.join(' ')}
        confirmLabel="Remover"
        tone="danger"
        loading={isConfirming}
        onConfirm={confirmPending}
        onCancel={() => setPending(null)}
      />
    </div>
  );
}
