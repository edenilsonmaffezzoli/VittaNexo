import { ReactNode } from 'react';
import clsx from 'clsx';
import { Repeat, UserRound } from 'lucide-react';
import type { Scheduling } from '../services/api';
import { Badge } from './Badge';
import { dateParts, formatDateLong, formatTime } from '../lib/format';
import { schedulingStatus } from '../lib/status';

interface ScheduleItemProps {
  scheduling: Scheduling;
  /** Mostra o nome do aluno como título (agenda geral). */
  showStudent?: boolean;
  /** Mostra o bloco de data (listas com datas diferentes). */
  showDate?: boolean;
  actions?: ReactNode;
}

/** Linha de aula usada nas agendas do aluno e do Cliente. */
export function ScheduleItem({ scheduling, showStudent = false, showDate = true, actions }: ScheduleItemProps) {
  const status = schedulingStatus(scheduling.status);
  const parts = dateParts(scheduling.scheduledDate);
  const inactive = scheduling.status === 'Cancelled';

  return (
    <div className="flex flex-col gap-4 p-5 transition-colors hover:bg-surface-default/50 sm:flex-row sm:items-center">
      <div className="flex min-w-0 flex-1 items-center gap-4">
        {showDate ? (
          <div
            className={clsx(
              'flex h-14 w-14 shrink-0 flex-col items-center justify-center rounded-md border',
              inactive ? 'border-border-subtle bg-surface-default text-text-secondary' : 'border-brand-mint bg-brand-mint/30 text-brand-ink',
            )}
          >
            <span className="text-[11px] font-medium uppercase tracking-wide">{parts.weekday}</span>
            <span className="tabular font-display text-heading font-bold leading-none">{parts.day}</span>
          </div>
        ) : (
          <div className="tabular w-14 shrink-0 font-display text-heading text-text-primary">{formatTime(scheduling.startTime)}</div>
        )}

        <div className="min-w-0">
          <p className={clsx('truncate font-semibold', inactive ? 'text-text-secondary line-through decoration-text-secondary/40' : 'text-text-primary')}>
            {showStudent ? scheduling.studentName : formatDateLong(scheduling.scheduledDate)}
          </p>
          <p className="tabular mt-0.5 flex flex-wrap items-center gap-x-2 text-body-sm text-text-secondary">
            {formatTime(scheduling.startTime)} – {formatTime(scheduling.endTime)}
            {scheduling.type === 'Recurring' && (
              <span className="inline-flex items-center gap-1 text-text-link">
                <Repeat className="h-3.5 w-3.5" strokeWidth={1.75} aria-hidden="true" />
                Aula recorrente
              </span>
            )}
          </p>
          {/* Atividade e Responsável da aula (Requisito 9.2) */}
          {/* No celular, Atividade e Responsável ficam em linhas próprias: o separador não sobra no fim da linha. */}
          <p className="mt-0.5 flex min-w-0 flex-col text-body-sm sm:flex-row sm:flex-wrap sm:items-center sm:gap-x-2">
            <span className={clsx('font-medium', inactive ? 'text-text-secondary' : 'text-text-primary')}>{scheduling.activityName}</span>
            <span aria-hidden="true" className="hidden text-text-secondary sm:inline">·</span>
            <span className="inline-flex min-w-0 items-center gap-1 text-text-secondary">
              <UserRound className="h-3.5 w-3.5 shrink-0" strokeWidth={1.75} aria-hidden="true" />
              {scheduling.professionalName ? (
                <span className="truncate">com {scheduling.professionalName}</span>
              ) : (
                <span className="truncate">
                  <span className="sr-only">Responsável: </span>A definir
                </span>
              )}
            </span>
          </p>
        </div>
      </div>

      <div className="flex items-center justify-between gap-3 sm:justify-end">
        <Badge label={status.label} tone={status.tone} />
        {actions}
      </div>
    </div>
  );
}
