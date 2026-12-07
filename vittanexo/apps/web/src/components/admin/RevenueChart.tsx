import { Bar, BarChart, CartesianGrid, Tooltip, XAxis, YAxis } from 'recharts';
import type { DashboardRevenueMonth } from '../../services/admin';
import { formatCurrency } from '../../lib/format';
import { formatCurrencyCompact, formatMonthLong, formatMonthShort, revenueSummary } from '../../lib/adminDashboard';

const SERIES = [
  // Cores com contraste de pelo menos 3:1 sobre o branco.
  { key: 'expected', label: 'Previsto', color: 'var(--color-text-secondary)' },
  { key: 'received', label: 'Recebido', color: 'var(--color-brand-teal)' },
] as const;

const TICK = { fontSize: 12, fill: 'var(--color-text-secondary)' };

/** Barras agrupadas de previsto e recebido por mês do período (Requisitos 7.2 e 7.3). */
export function RevenueChart({ revenue }: { revenue: DashboardRevenueMonth[] }) {
  const data = revenue.map((r) => ({ ...r, label: formatMonthShort(r.year, r.month) }));

  return (
    <div>
      <ul className="mb-4 flex flex-wrap gap-x-5 gap-y-2 text-body-sm text-text-secondary" aria-hidden="true">
        {SERIES.map((s) => (
          <li key={s.key} className="flex items-center gap-2">
            <span className="h-3 w-3 rounded-[3px]" style={{ background: s.color }} />
            {s.label}
          </li>
        ))}
      </ul>

      <div role="img" aria-label={revenueSummary(revenue)} className="h-64 w-full sm:h-72">
        <BarChart
          responsive
          accessibilityLayer={false}
          data={data}
          margin={{ top: 4, right: 4, bottom: 0, left: 0 }}
          barCategoryGap="22%"
          barGap={3}
          style={{ width: '100%', height: '100%' }}
        >
          <CartesianGrid vertical={false} stroke="var(--color-border-subtle)" strokeDasharray="3 3" />
          <XAxis dataKey="label" tick={TICK} tickLine={false} axisLine={{ stroke: 'var(--color-border-subtle)' }} tickMargin={8} />
          <YAxis
            tick={TICK}
            tickLine={false}
            axisLine={false}
            width={72}
            allowDecimals={false}
            tickFormatter={(value: number) => formatCurrencyCompact(value)}
          />
          <Tooltip
            cursor={{ fill: 'var(--color-brand-ink)', fillOpacity: 0.04 }}
            formatter={(value) => formatCurrency(Number(value))}
            labelFormatter={(_, payload) => {
              const item = payload?.[0]?.payload as DashboardRevenueMonth | undefined;
              return item ? formatMonthLong(item.year, item.month) : '';
            }}
            contentStyle={{
              borderRadius: 12,
              border: '1px solid var(--color-border-subtle)',
              boxShadow: 'var(--shadow-md)',
              fontSize: 13,
            }}
            labelStyle={{ color: 'var(--color-text-primary)', fontWeight: 600, marginBottom: 4 }}
          />
          {SERIES.map((s) => (
            <Bar key={s.key} dataKey={s.key} name={s.label} fill={s.color} radius={[4, 4, 0, 0]} maxBarSize={28} />
          ))}
        </BarChart>
      </div>

      <table className="sr-only">
        <caption>Receita por mês</caption>
        <thead>
          <tr>
            <th scope="col">Mês</th>
            <th scope="col">Previsto</th>
            <th scope="col">Recebido</th>
          </tr>
        </thead>
        <tbody>
          {revenue.map((r) => (
            <tr key={`${r.year}-${r.month}`}>
              <th scope="row">{formatMonthLong(r.year, r.month)}</th>
              <td>{formatCurrency(r.expected)}</td>
              <td>{formatCurrency(r.received)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
