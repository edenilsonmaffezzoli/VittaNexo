import { useId } from 'react';
import clsx from 'clsx';
import { AlertCircle } from 'lucide-react';
import { Badge } from './Badge';
import { Button } from './Button';
import { fieldClasses } from '../lib/fieldClasses';
import { EnrollmentRow, WEEKLY_FREQUENCY_MAX, WEEKLY_FREQUENCY_MIN } from '../lib/enrollments';

interface EnrollmentsFieldProps {
  /** Linhas da seção; `null` enquanto as Atividades carregam. */
  rows: EnrollmentRow[] | null;
  onChange: (rows: EnrollmentRow[]) => void;
  /** Erro ao carregar as Atividades. */
  loadError?: string;
  onRetry?: () => void;
  /** Erro de validação da seção (local ou da API). */
  error?: string;
  /** Atividade com o erro, para marcar o campo. */
  errorActivityId?: string;
  disabled?: boolean;
}

/**
 * Seção "Atividades" do formulário de Aluno (Requisito 3.8): uma linha por Atividade ativa, com
 * a frequência semanal, e as Matrículas em Atividades inativas só para leitura e remoção (3.5).
 */
export function EnrollmentsField({ rows, onChange, loadError, onRetry, error, errorActivityId, disabled }: EnrollmentsFieldProps) {
  const baseId = useId();
  const errorId = `${baseId}-erro`;

  const update = (activityId: string, patch: Partial<EnrollmentRow>) =>
    rows && onChange(rows.map((r) => (r.activityId === activityId ? { ...r, ...patch } : r)));

  const remove = (activityId: string) => rows && onChange(rows.filter((r) => r.activityId !== activityId));

  const activeRows = rows?.filter((r) => r.activityIsActive) ?? [];
  const inactiveRows = rows?.filter((r) => !r.activityIsActive) ?? [];

  return (
    <fieldset className="space-y-3 border-t border-border-subtle/70 pt-5" aria-describedby={error ? errorId : undefined}>
      <legend className="mb-1 text-caption font-semibold uppercase tracking-[0.12em] text-text-secondary">Atividades</legend>

      {loadError ? (
        <div className="flex flex-wrap items-center gap-3 text-body-sm text-state-error">
          <span>{loadError}</span>
          {onRetry && (
            <Button variant="tertiary" size="sm" onClick={onRetry}>
              Tentar novamente
            </Button>
          )}
        </div>
      ) : rows === null ? (
        <p className="text-body-sm text-text-secondary" role="status">Carregando atividades…</p>
      ) : (
        <>
          {activeRows.length === 0 && (
            <p className="text-body-sm text-text-secondary">Nenhuma atividade ativa. Cadastre uma atividade no menu Atividades.</p>
          )}

          {activeRows.length > 0 && (
            <ul className="divide-y divide-border-subtle/70 rounded-md border border-border-subtle/70">
              {activeRows.map((row) => {
                const checkId = `${baseId}-${row.activityId}-mat`;
                const freqId = `${baseId}-${row.activityId}-freq`;
                const hasError = !!error && errorActivityId === row.activityId;
                return (
                  <li key={row.activityId} className="flex min-h-14 items-center justify-between gap-3 px-3.5 py-2">
                    <label htmlFor={checkId} className="flex min-w-0 flex-1 cursor-pointer items-center gap-3">
                      <input
                        id={checkId}
                        type="checkbox"
                        checked={row.enrolled}
                        disabled={disabled}
                        onChange={(e) => update(row.activityId, { enrolled: e.target.checked })}
                        className="h-[18px] w-[18px] shrink-0 cursor-pointer accent-brand-teal"
                      />
                      <span className="min-w-0">
                        <span className="block truncate text-body-sm font-medium text-text-primary">{row.activityName}</span>
                        {/* Fora do nome acessível: o leitor de tela já anuncia o estado do checkbox */}
                        <span className="block text-caption text-text-secondary" aria-hidden="true">
                          {row.enrolled ? 'Matriculado' : 'Não matriculado'}
                        </span>
                      </span>
                    </label>
                    {row.enrolled && (
                      <div className="flex shrink-0 items-center gap-2">
                        {/* Largura no contêiner: fieldClasses traz w-full, que venceria um w-16 no próprio campo */}
                        <div className="w-16 shrink-0">
                        <input
                          id={freqId}
                          type="number"
                          inputMode="numeric"
                          // Sem min/max nativos: o navegador barraria o envio antes da mensagem da seção.
                          title={`De ${WEEKLY_FREQUENCY_MIN} a ${WEEKLY_FREQUENCY_MAX} aulas por semana`}
                          value={row.frequency}
                          disabled={disabled}
                          onChange={(e) => update(row.activityId, { frequency: e.target.value })}
                          aria-label={`Aulas por semana em ${row.activityName}`}
                          aria-invalid={hasError || undefined}
                          aria-describedby={hasError ? errorId : undefined}
                          className={clsx(fieldClasses(hasError), 'h-10 px-2.5 text-center tabular')}
                        />
                        </div>
                        <span className="text-caption text-text-secondary" aria-hidden="true">aulas/semana</span>
                      </div>
                    )}
                  </li>
                );
              })}
            </ul>
          )}

          {inactiveRows.length > 0 && (
            <ul className="divide-y divide-border-subtle/70 rounded-md border border-dashed border-border-subtle">
              {inactiveRows.map((row) => (
                <li key={row.activityId} className="flex min-h-14 items-center justify-between gap-3 px-3.5 py-2">
                  <div className="min-w-0">
                    <div className="flex flex-wrap items-center gap-2">
                      <span className="truncate text-body-sm font-medium text-text-secondary">{row.activityName}</span>
                      <Badge label="Atividade inativa" tone="neutral" />
                    </div>
                    <span className="tabular block text-caption text-text-secondary">{row.frequency} aulas/semana</span>
                  </div>
                  <Button
                    variant="tertiary"
                    size="sm"
                    disabled={disabled}
                    onClick={() => remove(row.activityId)}
                    aria-label={`Remover matrícula em ${row.activityName}`}
                  >
                    Remover
                  </Button>
                </li>
              ))}
            </ul>
          )}
        </>
      )}

      {error && (
        <p id={errorId} role="alert" className="flex items-start gap-1.5 text-caption text-state-error">
          <AlertCircle className="mt-px h-3.5 w-3.5 shrink-0" aria-hidden="true" />
          {error}
        </p>
      )}
    </fieldset>
  );
}
