import clsx from 'clsx';

/** Classes visuais compartilhadas por campos de formulário (input, select, date). */
export const fieldClasses = (hasError: boolean) =>
  clsx(
    'h-11 w-full rounded-md border bg-white px-3.5 text-body-sm text-text-primary placeholder:text-text-secondary/70',
    'transition-[border-color,box-shadow] duration-150 ease-calm',
    'focus:outline-hidden focus:ring-[3px] focus:ring-focus focus:ring-offset-0',
    'disabled:cursor-not-allowed disabled:bg-skeleton/50',
    hasError ? 'border-state-error focus:border-state-error' : 'border-border-subtle hover:border-text-secondary/50 focus:border-brand-teal',
  );
