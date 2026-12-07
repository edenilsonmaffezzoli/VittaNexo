import { HTMLAttributes, ReactNode, forwardRef } from 'react';
import clsx from 'clsx';

interface CardProps extends HTMLAttributes<HTMLDivElement> {
  children: ReactNode;
  padding?: 'none' | 'sm' | 'md';
  interactive?: boolean;
}

const paddings = { none: '', sm: 'p-4', md: 'p-5 sm:p-6' };

export const Card = forwardRef<HTMLDivElement, CardProps>(
  ({ className, children, padding = 'md', interactive = false, ...props }, ref) => (
    <div
      ref={ref}
      className={clsx(
        'rounded-lg border border-border-subtle/70 bg-white shadow-sm',
        interactive && 'transition-[box-shadow,border-color] duration-200 ease-calm hover:border-border-subtle hover:shadow-md',
        paddings[padding],
        className,
      )}
      {...props}
    >
      {children}
    </div>
  ),
);

Card.displayName = 'Card';

export function CardHeader({ title, description, action }: { title: string; description?: string; action?: ReactNode }) {
  return (
    <div className="mb-5 flex items-start justify-between gap-4">
      <div>
        <h2 className="text-heading text-text-primary">{title}</h2>
        {description && <p className="mt-1 text-body-sm text-text-secondary">{description}</p>}
      </div>
      {action}
    </div>
  );
}
