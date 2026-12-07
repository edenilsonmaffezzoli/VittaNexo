import clsx from 'clsx';

interface Option<T extends string> {
  value: T;
  label: string;
}

interface SegmentedControlProps<T extends string> {
  value: T;
  onChange: (value: T) => void;
  options: Option<T>[];
  label: string;
}

/** Abas de filtro com semântica de tablist. */
export function SegmentedControl<T extends string>({ value, onChange, options, label }: SegmentedControlProps<T>) {
  return (
    <div role="tablist" aria-label={label} className="inline-flex rounded-md border border-border-subtle/80 bg-white p-1 shadow-sm">
      {options.map((opt) => {
        const active = opt.value === value;
        return (
          <button
            key={opt.value}
            type="button"
            role="tab"
            aria-selected={active}
            onClick={() => onChange(opt.value)}
            className={clsx(
              'h-9 rounded-sm px-4 text-body-sm font-medium transition-colors duration-150',
              active ? 'bg-brand-ink text-white shadow-sm' : 'text-text-secondary hover:bg-brand-ink/5 hover:text-text-primary',
            )}
          >
            {opt.label}
          </button>
        );
      })}
    </div>
  );
}
