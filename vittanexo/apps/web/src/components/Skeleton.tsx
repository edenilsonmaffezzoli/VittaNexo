import clsx from 'clsx';
import { Card } from './Card';

export function Skeleton({ className }: { className?: string }) {
  return (
    <div className={clsx('relative overflow-hidden rounded-sm bg-skeleton', className)} aria-hidden="true">
      <div className="absolute inset-0 -translate-x-full animate-shimmer bg-gradient-to-r from-transparent via-white/60 to-transparent" />
    </div>
  );
}

/** Esqueleto genérico de página: cabeçalho, indicadores e lista. */
export function PageSkeleton({ stats = 3, rows = 4, label = 'Carregando' }: { stats?: number; rows?: number; label?: string }) {
  return (
    <div className="space-y-6" role="status" aria-label={label}>
      <div className="space-y-2">
        <Skeleton className="h-8 w-56" />
        <Skeleton className="h-4 w-80 max-w-full" />
      </div>
      {stats > 0 && (
        <div className={clsx('grid gap-4', stats >= 4 ? 'sm:grid-cols-2 xl:grid-cols-4' : 'sm:grid-cols-3')}>
          {Array.from({ length: stats }).map((_, i) => (
            <Card key={i}>
              <Skeleton className="h-4 w-24" />
              <Skeleton className="mt-4 h-8 w-20" />
            </Card>
          ))}
        </div>
      )}
      <Card padding="none" className="divide-y divide-border-subtle/70">
        {Array.from({ length: rows }).map((_, i) => (
          <div key={i} className="flex items-center gap-4 p-5">
            <Skeleton className="h-11 w-11 rounded-md" />
            <div className="flex-1 space-y-2">
              <Skeleton className="h-4 w-1/3" />
              <Skeleton className="h-3 w-1/4" />
            </div>
            <Skeleton className="h-6 w-20 rounded-pill" />
          </div>
        ))}
      </Card>
      <span className="sr-only">{label}...</span>
    </div>
  );
}
