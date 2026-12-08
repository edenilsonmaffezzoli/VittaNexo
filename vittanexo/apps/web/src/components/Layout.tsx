import { useState } from 'react';
import { NavLink, useLocation, useNavigate } from 'react-router';
import clsx from 'clsx';
import { BarChart3, Building2, CalendarClock, CalendarDays, Contact, Home, Layers, LogOut, Menu, UserRound, Users, Wallet, X } from 'lucide-react';
import { useAuth, UserRole } from '../contexts/AuthContext';
import { Logo } from './Logo';
import { ClientBillingBanner } from './ClientBillingBanner';
import { initials } from '../lib/format';
import { roleLabel } from '../lib/session';

const studentLinks = [
  { to: '/dashboard', label: 'Início', icon: Home },
  { to: '/schedule', label: 'Minha agenda', icon: CalendarDays },
  { to: '/payments', label: 'Mensalidades', icon: Wallet },
  { to: '/profile', label: 'Perfil', icon: UserRound },
];

const clientLinks = [
  { to: '/dashboard', label: 'Painel', icon: BarChart3 },
  { to: '/schedule', label: 'Agenda geral', icon: CalendarDays },
  { to: '/slots', label: 'Horários', icon: CalendarClock },
  { to: '/activities', label: 'Atividades', icon: Layers },
  { to: '/professionals', label: 'Profissionais', icon: Contact },
  { to: '/students', label: 'Alunos', icon: Users },
  { to: '/payments', label: 'Financeiro', icon: Wallet },
  { to: '/profile', label: 'Perfil', icon: UserRound },
];

const adminLinks = [
  // "end" evita que o Painel (/admin) fique ativo nas telas de Clientes (/admin/clients).
  { to: '/admin', label: 'Painel', icon: BarChart3, end: true },
  { to: '/admin/clients', label: 'Clientes', icon: Building2 },
  { to: '/profile', label: 'Perfil', icon: UserRound },
];

type NavLinkItem = { to: string; label: string; icon: typeof Home; end?: boolean };

/** Menu, rótulo da seção e nome do perfil para cada perfil (Requisitos 14.1 a 14.3). */
const roleNav: Record<UserRole, { links: NavLinkItem[]; section: string }> = {
  Admin: { links: adminLinks, section: 'Plataforma' },
  Client: { links: clientLinks, section: 'Gestão' },
  Student: { links: studentLinks, section: 'Minha conta' },
};

function NavItems({ links, onNavigate }: { links: NavLinkItem[]; onNavigate?: () => void }) {
  return (
    <nav aria-label="Navegação principal" className="flex flex-col gap-1">
      {links.map(({ to, label, icon: Icon, end }) => (
        <NavLink
          key={to}
          to={to}
          end={end}
          onClick={onNavigate}
          className={({ isActive }) =>
            clsx(
              'group relative flex h-11 items-center gap-3 rounded-md px-3 text-body-sm font-medium transition-colors duration-150',
              isActive ? 'bg-surface-default text-text-primary' : 'text-text-secondary hover:bg-surface-default/70 hover:text-text-primary',
            )
          }
        >
          {({ isActive }) => (
            <>
              <span
                className={clsx(
                  'absolute left-0 top-1/2 h-5 w-[3px] -translate-y-1/2 rounded-r-full bg-brand-coral transition-opacity',
                  isActive ? 'opacity-100' : 'opacity-0',
                )}
                aria-hidden="true"
              />
              <Icon
                className={clsx('h-5 w-5 transition-colors', isActive ? 'text-brand-coral' : 'text-text-secondary group-hover:text-text-primary')}
                strokeWidth={1.75}
                aria-hidden="true"
              />
              {label}
            </>
          )}
        </NavLink>
      ))}
    </nav>
  );
}

function UserBlock({ onLogout }: { onLogout: () => void }) {
  const { user } = useAuth();
  return (
    <div className="flex items-center gap-3 rounded-md border border-border-subtle/70 bg-surface-default/60 p-3">
      <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-full bg-brand-ink font-display text-body-sm font-bold text-white">
        {initials(user?.username)}
      </span>
      <div className="min-w-0 flex-1">
        <p className="truncate text-body-sm font-semibold text-text-primary">{user?.username}</p>
        <p className="text-caption text-text-secondary">{roleLabel(user?.role)}</p>
      </div>
      <button
        type="button"
        onClick={onLogout}
        aria-label="Sair"
        title="Sair"
        className="flex h-9 w-9 items-center justify-center rounded-md text-text-secondary transition-colors hover:bg-state-error/10 hover:text-state-error"
      >
        <LogOut className="h-[18px] w-[18px]" strokeWidth={1.75} />
      </button>
    </div>
  );
}

export function Layout({ children }: { children: React.ReactNode }) {
  const location = useLocation();
  const navigate = useNavigate();
  const { user, logout } = useAuth();
  const [sidebarOpen, setSidebarOpen] = useState(false);

  const nav = roleNav[user?.role ?? 'Student'];
  const links = nav.links;

  const handleLogout = () => {
    logout();
    navigate('/login');
  };

  return (
    <div className="min-h-screen bg-surface-default">
      {/* Menu móvel */}
      {sidebarOpen && (
        <div className="fixed inset-0 z-50 lg:hidden" role="dialog" aria-modal="true" aria-label="Menu">
          <div className="absolute inset-0 animate-fade-in bg-brand-ink/40 backdrop-blur-[2px]" onClick={() => setSidebarOpen(false)} />
          <aside className="absolute inset-y-0 left-0 flex w-[280px] max-w-[85vw] animate-fade-in flex-col bg-white shadow-lg">
            <div className="flex h-16 items-center justify-between px-5">
              <Logo variant="horizontal" width={140} />
              <button
                type="button"
                onClick={() => setSidebarOpen(false)}
                aria-label="Fechar menu"
                className="flex h-10 w-10 items-center justify-center rounded-md text-text-secondary hover:bg-brand-ink/5"
              >
                <X className="h-5 w-5" strokeWidth={1.75} />
              </button>
            </div>
            <div className="flex-1 overflow-y-auto px-3 py-4">
              <NavItems links={links} onNavigate={() => setSidebarOpen(false)} />
            </div>
            <div className="p-3">
              <UserBlock onLogout={handleLogout} />
            </div>
          </aside>
        </div>
      )}

      {/* Sidebar */}
      <aside className="hidden border-r border-border-subtle/70 bg-white lg:fixed lg:inset-y-0 lg:left-0 lg:z-40 lg:flex lg:w-64 lg:flex-col">
        <div className="flex h-20 items-center px-6">
          <Logo variant="horizontal" width={164} />
        </div>
        <div className="flex-1 overflow-y-auto px-3 pt-2">
          <p className="px-3 pb-2 text-caption font-semibold uppercase tracking-[0.12em] text-text-secondary/80">
            {nav.section}
          </p>
          <NavItems links={links} />
        </div>
        <div className="p-3">
          <UserBlock onLogout={handleLogout} />
        </div>
      </aside>

      <div className="lg:pl-64">
        {/* Barra superior (telas menores) */}
        <header className="sticky top-0 z-30 flex h-16 items-center justify-between border-b border-border-subtle/70 bg-white/90 px-4 backdrop-blur-sm lg:hidden">
          <button
            type="button"
            onClick={() => setSidebarOpen(true)}
            aria-label="Abrir menu"
            className="flex h-10 w-10 items-center justify-center rounded-md text-text-primary hover:bg-brand-ink/5"
          >
            <Menu className="h-5 w-5" strokeWidth={1.75} />
          </button>
          <Logo variant="horizontal" width={132} />
          <span className="flex h-9 w-9 items-center justify-center rounded-full bg-brand-ink font-display text-caption font-bold text-white" aria-hidden="true">
            {initials(user?.username)}
          </span>
        </header>

        <main className="mx-auto w-full max-w-6xl px-4 py-6 sm:px-6 lg:px-10 lg:py-10">
          <ClientBillingBanner />
          <div key={location.pathname} className="animate-fade-in">
            {children}
          </div>
        </main>
      </div>
    </div>
  );
}
