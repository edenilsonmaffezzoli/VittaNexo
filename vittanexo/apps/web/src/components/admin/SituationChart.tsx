import { Pie, PieChart, Tooltip } from 'recharts';
import type { DashboardSituations } from '../../services/admin';
import { SITUATION_ITEMS, situationSummary, situationTotal } from '../../lib/adminDashboard';

/** Rosca com a quantidade de Clientes ativos em cada situação financeira (Requisito 7.4). */
export function SituationChart({ situations }: { situations: DashboardSituations }) {
  const total = situationTotal(situations);
  const data =
    total > 0
      ? SITUATION_ITEMS.map((item) => ({ name: item.label, value: situations[item.key], fill: item.color }))
      : [{ name: 'Sem Clientes ativos', value: 1, fill: 'var(--color-skeleton)' }];

  return (
    <div className="flex w-full flex-col items-center justify-center gap-6 sm:flex-row sm:gap-10 lg:flex-col lg:gap-6 xl:flex-row xl:gap-10">
      <div role="img" aria-label={situationSummary(situations)} className="relative h-44 w-44 shrink-0">
        <PieChart responsive accessibilityLayer={false} style={{ width: '100%', height: '100%' }}>
          <Pie
            data={data}
            dataKey="value"
            nameKey="name"
            innerRadius="68%"
            outerRadius="100%"
            paddingAngle={total > 0 ? 2 : 0}
            stroke="none"
            startAngle={90}
            endAngle={-270}
            isAnimationActive={false}
          />
          {total > 0 && (
            <Tooltip
              formatter={(value) => [`${value} ${Number(value) === 1 ? 'Cliente' : 'Clientes'}`]}
              contentStyle={{ borderRadius: 12, border: '1px solid var(--color-border-subtle)', boxShadow: 'var(--shadow-md)', fontSize: 13 }}
            />
          )}
        </PieChart>
        <div className="pointer-events-none absolute inset-0 flex flex-col items-center justify-center" aria-hidden="true">
          <span className="tabular font-display text-metric text-text-primary">{total}</span>
          <span className="text-caption text-text-secondary">{total === 1 ? 'ativo' : 'ativos'}</span>
        </div>
      </div>

      <ul className="w-full min-w-0 max-w-xs flex-1 space-y-3" aria-hidden="true">
        {SITUATION_ITEMS.map((item) => (
          <li key={item.key} className="flex items-center justify-between gap-3 text-body-sm">
            <span className="flex items-center gap-2 text-text-secondary">
              <span className="h-3 w-3 rounded-full" style={{ background: item.color }} />
              {item.label}
            </span>
            <span className="tabular font-semibold text-text-primary">{situations[item.key]}</span>
          </li>
        ))}
      </ul>

      <table className="sr-only">
        <caption>Clientes ativos por situação financeira</caption>
        <thead>
          <tr>
            <th scope="col">Situação</th>
            <th scope="col">Clientes</th>
          </tr>
        </thead>
        <tbody>
          {SITUATION_ITEMS.map((item) => (
            <tr key={item.key}>
              <th scope="row">{item.label}</th>
              <td>{situations[item.key]}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
