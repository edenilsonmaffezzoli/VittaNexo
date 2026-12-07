import { useCallback, useEffect, useState } from 'react';
import { CalendarClock, Clock, Pencil, Plus, Trash2, Users } from 'lucide-react';
import { api, AvailableSlot, AvailableSlotGrid, SaveAvailableSlotRequest, getErrorMessage } from '../services/api';
import { Alert, Badge, Button, Card, ConfirmDialog, ErrorMessage, Input, Modal, PageHeader, PageSkeleton, Select, useToast } from '../components';
import { formatTime } from '../lib/format';
import {
  WEEKDAYS,
  addMinutes,
  defaultCapacityWarnings,
  deleteWarnings,
  editWarnings,
  slotRange,
  suggestedTimes,
  weekdayLabel,
} from '../lib/slots';

interface SlotForm {
  dayOfWeek: number;
  startTime: string;
  endTime: string;
  capacity: string;
}

/** Ação esperando confirmação, com os avisos que o administrador precisa ver antes. */
type Pending =
  | { kind: 'delete'; title: string; warnings: string[]; slot: AvailableSlot }
  | { kind: 'default'; title: string; warnings: string[]; value: number };

const newForm = (dayOfWeek = 1): SlotForm => {
  const { start, end } = suggestedTimes();
  return { dayOfWeek, startTime: start, endTime: end, capacity: '' };
};

const pessoas = (n: number) => (n === 1 ? '1 pessoa' : `${n} pessoas`);

export default function AdminSlots() {
  const toast = useToast();
  const [grid, setGrid] = useState<AvailableSlotGrid | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');

  const [defaultInput, setDefaultInput] = useState('');
  const [isSavingDefault, setIsSavingDefault] = useState(false);

  const [editing, setEditing] = useState<AvailableSlot | null>(null);
  const [showForm, setShowForm] = useState(false);
  const [form, setForm] = useState<SlotForm>(newForm());
  const [endTouched, setEndTouched] = useState(false);
  const [formError, setFormError] = useState('');
  // Avisos da alteração já mostrados no formulário: o segundo clique confirma.
  const [formWarnings, setFormWarnings] = useState<string[]>([]);
  const [isSaving, setIsSaving] = useState(false);

  const [pending, setPending] = useState<Pending | null>(null);
  const [isConfirming, setIsConfirming] = useState(false);

  const fetchGrid = useCallback(async () => {
    try {
      const response = await api.get<AvailableSlotGrid>('/api/availableslots');
      setGrid(response.data);
      setDefaultInput(String(response.data.defaultCapacity));
      setError('');
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao carregar os horários'));
    } finally {
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga de dados: o estado só muda depois do await, com a resposta
    fetchGrid();
  }, [fetchGrid]);

  const retry = () => {
    setError('');
    fetchGrid();
  };

  const defaultCapacity = grid?.defaultCapacity ?? 1;
  const slots = grid?.slots ?? [];
  const overCapacity = slots.filter((s) => s.overCapacityDays > 0);

  // ---------- Formulário de horário ----------

  const openNew = (dayOfWeek = 1) => {
    setEditing(null);
    setForm(newForm(dayOfWeek));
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

  // O fim acompanha o início (+60 min) até o administrador mexer nele.
  const onStartChange = (value: string) => {
    update({ startTime: value, ...(endTouched || !value ? {} : { endTime: addMinutes(value, 60) }) });
  };

  const saveSlot = async (request: SaveAvailableSlotRequest) => {
    setIsSaving(true);
    try {
      if (editing) {
        await api.put(`/api/availableslots/${editing.id}`, request);
        toast.success('Horário atualizado.');
      } else {
        await api.post('/api/availableslots', request);
        toast.success('Horário liberado.');
      }
      closeForm();
      fetchGrid();
      return true;
    } catch (err) {
      setFormError(getErrorMessage(err, 'Não foi possível salvar o horário.'));
      return false;
    } finally {
      setIsSaving(false);
    }
  };

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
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
    const request: SaveAvailableSlotRequest = {
      dayOfWeek: form.dayOfWeek,
      startTime: `${form.startTime}:00`,
      endTime: `${form.endTime}:00`,
      capacity,
    };
    const warnings = editing
      ? editWarnings(editing, { dayOfWeek: form.dayOfWeek, startTime: form.startTime, endTime: form.endTime, capacity }, defaultCapacity)
      : [];
    if (warnings.length > 0 && formWarnings.length === 0) {
      setFormWarnings(warnings);
      return;
    }
    saveSlot(request);
  };

  // ---------- Lotação padrão ----------

  const saveDefault = async (value: number) => {
    setIsSavingDefault(true);
    try {
      await api.put('/api/availableslots/default-capacity', { defaultCapacity: value });
      toast.success('Lotação padrão atualizada.');
      fetchGrid();
    } catch (err) {
      toast.error(getErrorMessage(err, 'Não foi possível salvar a lotação padrão.'));
    } finally {
      setIsSavingDefault(false);
    }
  };

  const handleDefaultSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    const value = Number(defaultInput);
    if (!Number.isInteger(value) || value < 1) {
      toast.error('A lotação padrão precisa ser um número inteiro a partir de 1.');
      return;
    }
    const warnings = defaultCapacityWarnings(slots, value);
    if (warnings.length > 0) {
      setPending({ kind: 'default', title: 'Mudar a lotação padrão?', warnings, value });
      return;
    }
    saveDefault(value);
  };

  // ---------- Remover ----------

  const deleteSlot = async (slot: AvailableSlot) => {
    try {
      await api.delete(`/api/availableslots/${slot.id}`);
      toast.success('Horário removido da grade.');
      fetchGrid();
    } catch (err) {
      toast.error(getErrorMessage(err, 'Não foi possível remover o horário.'));
    }
  };

  const askDelete = (slot: AvailableSlot) => {
    const warnings = deleteWarnings(slot);
    setPending({
      kind: 'delete',
      title: `Remover ${weekdayLabel(slot.dayOfWeek).toLowerCase()}, ${slotRange(slot)}?`,
      warnings: warnings.length > 0 ? warnings : ['O horário deixa de aparecer para os alunos agendarem.'],
      slot,
    });
  };

  const confirmPending = async () => {
    if (!pending) return;
    setIsConfirming(true);
    try {

      if (pending.kind === 'delete') await deleteSlot(pending.slot);
      if (pending.kind === 'default') await saveDefault(pending.value);
    } finally {
      setIsConfirming(false);
      setPending(null);
    }
  };

  const newButton = (
    <Button onClick={() => openNew()}>
      <Plus className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
      Novo horário
    </Button>
  );

  return (
    <div className="space-y-6">
      <PageHeader
        eyebrow="Agenda"
        title="Horários liberados"
        description="Grade semanal que vale para todas as semanas. O aluno só agenda nos horários liberados aqui."
        actions={newButton}
      />

      {isLoading ? (
        <PageSkeleton stats={0} rows={4} label="Carregando horários" />
      ) : error ? (
        <ErrorMessage message={error} onRetry={retry} />
      ) : (
        <>
          {overCapacity.length > 0 && (
            <Alert tone="warning" title="Horários acima da lotação">
              {overCapacity.map((s) => `${weekdayLabel(s.dayOfWeek)} ${slotRange(s)}`).join(', ')}{' '}
              {overCapacity.length === 1 ? 'tem' : 'têm'} dia com mais alunos marcados que a lotação. Os agendamentos continuam; novos ficam
              bloqueados até abrir vaga.
            </Alert>
          )}

          <Card>
            <form onSubmit={handleDefaultSubmit} className="flex flex-col gap-4 sm:flex-row sm:items-end">
              <div className="sm:w-56">
                <Input
                  label="Lotação padrão"
                  type="number"
                  min={1}
                  value={defaultInput}
                  onChange={(e) => setDefaultInput(e.target.value)}
                  leading={<Users className="h-[18px] w-[18px]" strokeWidth={1.75} />}
                  required
                />
              </div>
              <p className="flex-1 text-body-sm text-text-secondary sm:pb-3">
                Máximo de pessoas por horário. Vale para os horários sem lotação própria; a lotação do horário tem prioridade.
              </p>
              <Button type="submit" variant="secondary" loading={isSavingDefault} disabled={defaultInput === String(defaultCapacity)}>
                Salvar
              </Button>
            </form>
          </Card>

          <div className="grid gap-4 lg:grid-cols-2">
            {WEEKDAYS.map((day) => {
              const daySlots = slots.filter((s) => s.dayOfWeek === day.value);
              return (
                <Card key={day.value} padding="none" className="overflow-hidden">
                  <div className="flex items-center justify-between gap-3 border-b border-border-subtle/70 px-5 py-3">
                    <h2 className="font-display text-body font-semibold text-text-primary">{day.label}</h2>
                    <Button variant="tertiary" size="sm" onClick={() => openNew(day.value)} aria-label={`Novo horário: ${day.label}`}>
                      <Plus className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
                      Adicionar
                    </Button>
                  </div>
                  {daySlots.length === 0 ? (
                    <p className="px-5 py-4 text-body-sm text-text-secondary">Nenhum horário liberado.</p>
                  ) : (
                    <ul className="divide-y divide-border-subtle/70">
                      {daySlots.map((slot) => (
                        <li key={slot.id} className="flex flex-wrap items-center gap-x-4 gap-y-2 px-5 py-3">
                          <div className="flex min-w-0 flex-1 items-center gap-3">
                            <Clock className="h-[18px] w-[18px] shrink-0 text-text-secondary" strokeWidth={1.75} aria-hidden="true" />
                            <div className="min-w-0">
                              <p className="tabular flex flex-wrap items-center gap-2 whitespace-nowrap font-semibold text-text-primary">
                                {slotRange(slot)}
                                {slot.overCapacityDays > 0 && <Badge label="Acima da lotação" tone="warning" />}
                              </p>
                              <p className="text-caption text-text-secondary">
                                {slot.capacity === null ? `Padrão · até ${pessoas(slot.effectiveCapacity)}` : `Até ${pessoas(slot.effectiveCapacity)}`}
                                {slot.futureBookings > 0 &&
                                  ` · ${slot.futureBookings} ${slot.futureBookings === 1 ? 'aula marcada' : 'aulas marcadas'}`}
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

          {slots.length === 0 && (
            <Alert tone="info" title="Nenhum horário liberado">
              Enquanto a grade estiver vazia, os alunos não conseguem agendar aulas.
            </Alert>
          )}
        </>
      )}

      <Modal
        open={showForm}
        onClose={isSaving ? () => undefined : closeForm}
        title={editing ? 'Editar horário' : 'Novo horário'}
        description="O horário se repete toda semana, no dia escolhido."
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
              required
            />
          </div>
          <Input
            label="Lotação do horário (opcional)"
            type="number"
            min={1}
            value={form.capacity}
            placeholder={`Padrão: ${defaultCapacity}`}
            hint={`Deixe vazio para usar a lotação padrão (${pessoas(defaultCapacity)}).`}
            onChange={(e) => update({ capacity: e.target.value })}
            leading={<Users className="h-[18px] w-[18px]" strokeWidth={1.75} />}
          />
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
        confirmLabel={pending?.kind === 'delete' ? 'Remover' : 'Confirmar'}
        tone={pending?.kind === 'delete' ? 'danger' : 'default'}
        loading={isConfirming}
        onConfirm={confirmPending}
        onCancel={() => setPending(null)}
      />
    </div>
  );
}
