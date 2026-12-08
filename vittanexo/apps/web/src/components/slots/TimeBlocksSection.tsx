import { useCallback, useEffect, useId, useState } from 'react';
import clsx from 'clsx';
import { Ban, CalendarClock, Plus } from 'lucide-react';
import { Alert } from '../Alert';
import { Badge } from '../Badge';
import { Button } from '../Button';
import { Card, CardHeader } from '../Card';
import { ErrorMessage } from '../ErrorMessage';
import { Input } from '../Input';
import { Modal } from '../Modal';
import { Select } from '../Select';
import { Skeleton } from '../Skeleton';
import { useToast } from '../Toast';
import { api, getErrorMessage, SaveTimeBlockRequest, TimeBlock } from '../../services/api';
import type { Activity } from '../../services/activities';
import { WEEKDAYS, slotRange, weekdayLabel, weekdayOrder } from '../../lib/slots';

const REASON_MAX = 500;
const STUDIO = '';

interface BlockForm {
  dayOfWeek: number;
  startTime: string;
  endTime: string;
  reason: string;
  /** Id da Atividade; vazio = todo o estúdio. */
  activityId: string;
}

const EMPTY_FORM: BlockForm = { dayOfWeek: 1, startTime: '12:00', endTime: '13:00', reason: '', activityId: STUDIO };

/** Escopo do Bloqueio (Requisitos 6.1 e 6.2). */
const blockScopeLabel = (block: Pick<TimeBlock, 'activityId' | 'activityName'>) =>
  block.activityId ? block.activityName ?? 'Atividade' : 'Todo o estúdio';

const byWeekAndTime = (a: TimeBlock, b: TimeBlock) =>
  weekdayOrder(a.dayOfWeek) - weekdayOrder(b.dayOfWeek) || a.startTime.localeCompare(b.startTime);

interface TimeBlocksSectionProps {
  /** Atividades do Cliente; o escopo do novo Bloqueio oferece só as ativas. */
  activities: Activity[];
}

/**
 * Bloqueios de horário do Cliente, do estúdio inteiro ou de uma Atividade (Requisito 6).
 * O Bloqueio não apaga a grade: os horários sobrepostos deixam de aceitar agendamentos.
 */
export function TimeBlocksSection({ activities }: TimeBlocksSectionProps) {
  const toast = useToast();
  const formId = useId();
  const [blocks, setBlocks] = useState<TimeBlock[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');
  const [showForm, setShowForm] = useState(false);
  const [form, setForm] = useState<BlockForm>(EMPTY_FORM);
  const [formError, setFormError] = useState('');
  const [isSaving, setIsSaving] = useState(false);
  const [togglingId, setTogglingId] = useState<string | null>(null);

  const load = useCallback(async () => {
    try {
      const response = await api.get<TimeBlock[]>('/api/timeblocks');
      setBlocks([...response.data].sort(byWeekAndTime));
      setError('');
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao carregar os bloqueios'));
    } finally {
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga de dados: o estado só muda depois do await, com a resposta
    load();
  }, [load]);

  const activeActivities = activities.filter((a) => a.isActive);

  const update = (patch: Partial<BlockForm>) => {
    setForm((f) => ({ ...f, ...patch }));
    setFormError('');
  };

  const openNew = () => {
    setForm(EMPTY_FORM);
    setFormError('');
    setShowForm(true);
  };

  const close = () => {
    if (!isSaving) setShowForm(false);
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!form.startTime || !form.endTime) {
      setFormError('Informe o início e o fim do bloqueio.');
      return;
    }
    if (form.endTime <= form.startTime) {
      setFormError('O fim precisa ser depois do início.');
      return;
    }
    const reason = form.reason.trim();
    if (reason.length > REASON_MAX) {
      setFormError(`O motivo deve ter no máximo ${REASON_MAX} caracteres.`);
      return;
    }
    const request: SaveTimeBlockRequest = {
      activityId: form.activityId === STUDIO ? null : form.activityId,
      dayOfWeek: form.dayOfWeek,
      startTime: `${form.startTime}:00`,
      endTime: `${form.endTime}:00`,
      reason: reason === '' ? null : reason,
    };
    setIsSaving(true);
    try {
      await api.post('/api/timeblocks', request);
      toast.success('Bloqueio criado.');
      setShowForm(false);
      load();
    } catch (err) {
      setFormError(getErrorMessage(err, 'Não foi possível criar o bloqueio.'));
    } finally {
      setIsSaving(false);
    }
  };

  const setActive = async (block: TimeBlock, active: boolean) => {
    setTogglingId(block.id);
    try {
      if (active) await api.post(`/api/timeblocks/${block.id}/activate`);
      else await api.delete(`/api/timeblocks/${block.id}`);
      toast.success(active ? 'Bloqueio reativado.' : 'Bloqueio desativado.');
      load();
    } catch (err) {
      toast.error(getErrorMessage(err, 'Não foi possível atualizar o bloqueio.'));
    } finally {
      setTogglingId(null);
    }
  };

  const describe = (block: TimeBlock) => `${weekdayLabel(block.dayOfWeek)}, ${slotRange(block)}`;

  return (
    <Card>
      <CardHeader
        title="Bloqueios"
        description="Períodos sem novos agendamentos, para o estúdio todo ou para uma atividade."
        action={
          <Button variant="secondary" size="sm" onClick={openNew}>
            <Plus className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
            Novo bloqueio
          </Button>
        }
      />

      {isLoading ? (
        <div className="space-y-2" aria-label="Carregando bloqueios">
          <Skeleton className="h-12 w-full" />
          <Skeleton className="h-12 w-full" />
        </div>
      ) : error ? (
        <ErrorMessage message={error} onRetry={load} />
      ) : blocks.length === 0 ? (
        <p className="text-body-sm text-text-secondary">Nenhum bloqueio cadastrado.</p>
      ) : (
        <ul className="-mx-5 divide-y divide-border-subtle/70 border-t border-border-subtle/70 sm:-mx-6" aria-label="Bloqueios">
          {blocks.map((block) => (
            <li key={block.id} className="flex flex-wrap items-center gap-x-4 gap-y-2 px-5 py-3 sm:px-6">
              <div className="flex min-w-56 flex-1 items-start gap-3">
                <Ban
                  className={clsx('mt-0.5 h-[18px] w-[18px] shrink-0', block.isActive ? 'text-state-error' : 'text-text-secondary')}
                  strokeWidth={1.75}
                  aria-hidden="true"
                />
                <div className="min-w-0">
                  <p className="tabular flex flex-wrap items-center gap-2 font-semibold text-text-primary">
                    <span className="whitespace-nowrap">{describe(block)}</span>
                    <Badge label={block.isActive ? 'Ativo' : 'Inativo'} tone={block.isActive ? 'warning' : 'neutral'} />
                  </p>
                  <p className="break-words text-caption text-text-secondary">
                    {blockScopeLabel(block)}
                    {block.reason ? ` · ${block.reason}` : ''}
                  </p>
                </div>
              </div>
              <Button
                variant={block.isActive ? 'tertiary' : 'secondary'}
                size="sm"
                loading={togglingId === block.id}
                onClick={() => setActive(block, !block.isActive)}
                aria-label={`${block.isActive ? 'Desativar' : 'Reativar'} bloqueio de ${describe(block)} (${blockScopeLabel(block)})`}
              >
                {block.isActive ? 'Desativar' : 'Reativar'}
              </Button>
            </li>
          ))}
        </ul>
      )}

      <Modal
        open={showForm}
        onClose={close}
        title="Novo bloqueio"
        description="Os horários sobrepostos deixam de aceitar agendamentos. As aulas já marcadas continuam."
        size="sm"
        footer={
          <>
            <Button variant="secondary" onClick={close} disabled={isSaving}>
              Cancelar
            </Button>
            <Button type="submit" form={formId} loading={isSaving}>
              Criar bloqueio
            </Button>
          </>
        }
      >
        <form id={formId} onSubmit={handleSubmit} className="space-y-4" noValidate>
          <Select
            label="Vale para"
            value={form.activityId}
            onChange={(e) => update({ activityId: e.target.value })}
            hint="Escolha uma atividade para bloquear só a agenda dela."
          >
            <option value={STUDIO}>Todo o estúdio</option>
            {activeActivities.map((a) => (
              <option key={a.id} value={a.id}>
                {a.name}
              </option>
            ))}
          </Select>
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
              onChange={(e) => update({ startTime: e.target.value })}
              leading={<CalendarClock className="h-[18px] w-[18px]" strokeWidth={1.75} />}
              required
            />
            <Input label="Fim" type="time" value={form.endTime} onChange={(e) => update({ endTime: e.target.value })} required />
          </div>
          <Input
            label="Motivo (opcional)"
            value={form.reason}
            maxLength={REASON_MAX}
            onChange={(e) => update({ reason: e.target.value })}
            placeholder="Ex.: manutenção da sala"
          />
          {formError && <Alert tone="error">{formError}</Alert>}
        </form>
      </Modal>
    </Card>
  );
}
