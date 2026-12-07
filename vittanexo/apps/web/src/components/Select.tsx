import { SelectHTMLAttributes, forwardRef, useId } from 'react';
import clsx from 'clsx';
import { ChevronDown } from 'lucide-react';
import { FieldMessage } from './Input';
import { fieldClasses } from '../lib/fieldClasses';

interface SelectProps extends SelectHTMLAttributes<HTMLSelectElement> {
  label?: string;
  error?: string;
  hint?: string;
}

export const Select = forwardRef<HTMLSelectElement, SelectProps>(
  ({ className, label, error, hint, id, children, ...props }, ref) => {
    const autoId = useId();
    const selectId = id ?? autoId;
    const messageId = `${selectId}-msg`;
    return (
      <div className="w-full">
        {label && (
          <label htmlFor={selectId} className="mb-1.5 block text-body-sm font-medium text-text-primary">
            {label}
          </label>
        )}
        <div className="relative">
          <select
            ref={ref}
            id={selectId}
            aria-invalid={error ? true : undefined}
            aria-describedby={error || hint ? messageId : undefined}
            className={clsx(fieldClasses(!!error), 'cursor-pointer appearance-none pr-10', className)}
            {...props}
          >
            {children}
          </select>
          <ChevronDown className="pointer-events-none absolute right-3 top-1/2 h-4 w-4 -translate-y-1/2 text-text-secondary" strokeWidth={1.75} aria-hidden="true" />
        </div>
        <FieldMessage id={messageId} error={error} hint={hint} />
      </div>
    );
  },
);

Select.displayName = 'Select';
