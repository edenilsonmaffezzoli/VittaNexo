import { ReactNode } from 'react';
import { Logo } from './Logo';

/** Moldura das telas públicas: painel de marca (desktop) e área do formulário. */
export function AuthShell({ title, description, children }: { title: string; description?: string; children: ReactNode }) {
  return (
    <div className="grid min-h-screen bg-surface-default lg:grid-cols-[minmax(0,1fr)_minmax(0,1.1fr)]">
      {/* Painel de marca. Fundo #0E1726 = fundo da versão negativa oficial. */}
      <aside className="relative hidden overflow-hidden bg-surface-brand text-white lg:flex lg:flex-col lg:justify-between lg:p-12 xl:p-16">
        <Logo variant="negative" width={232} />

        <svg className="pointer-events-none absolute -bottom-40 -right-40 h-[560px] w-[560px] text-brand-mint" viewBox="0 0 560 560" fill="none" aria-hidden="true">
          {[120, 190, 260].map((r, i) => (
            <circle key={r} cx="280" cy="280" r={r} stroke="currentColor" strokeWidth="1.5" opacity={0.18 - i * 0.05} />
          ))}
          <circle cx="280" cy="280" r="6" fill="#F26B5B" opacity=".8" />
        </svg>

        <div className="relative max-w-md">
          <p className="text-caption font-semibold uppercase tracking-[0.2em] text-brand-mint">Vida em conexão</p>
          <p className="mt-4 font-display text-display text-white">Mais clareza para cuidar do que importa.</p>
          <p className="mt-4 text-body text-white/70">Gestão de aulas e mensalidades.</p>
        </div>
      </aside>

      <main className="flex items-center justify-center px-5 py-10 sm:px-10">
        <div className="w-full max-w-[400px] animate-fade-in">
          <div className="mb-10 flex justify-center lg:hidden">
            <Logo variant="vertical" width={168} />
          </div>
          <h1 className="text-title text-text-primary">{title}</h1>
          {description && <p className="mt-2 text-body-sm text-text-secondary">{description}</p>}
          <div className="mt-8">{children}</div>
        </div>
      </main>
    </div>
  );
}
