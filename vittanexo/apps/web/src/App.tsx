import { lazy, Suspense } from 'react';
import { Routes, Route, Navigate } from 'react-router';
import { AuthProvider, useAuth, UserRole } from './contexts/AuthContext';
import { ClientAccountProvider } from './contexts/ClientAccountContext';
import { Loading, PageSkeleton, ToastProvider } from './components';
import { Layout } from './components/Layout';
import { homePath } from './lib/session';

// Pages
import Login from './pages/Login';
import ForgotPassword from './pages/ForgotPassword';
import ChangePassword from './pages/ChangePassword';
import Dashboard from './pages/Dashboard';
import Schedule from './pages/Schedule';
import Payments from './pages/Payments';
import Profile from './pages/Profile';
import ClientDashboard from './pages/ClientDashboard';
import ClientStudents from './pages/ClientStudents';
import AdminSchedule from './pages/AdminSchedule';
import AdminPayments from './pages/AdminPayments';
import Activities from './pages/Activities';
import Professionals from './pages/Professionals';
import AdminClients from './pages/admin/AdminClients';
import AdminClientDetail from './pages/admin/AdminClientDetail';

// Carregado sob demanda: só o ADM usa os gráficos (Recharts), que ficam fora do pacote principal.
const AdminDashboard = lazy(() => import('./pages/admin/AdminDashboard'));
// A grade de Horários (com os Bloqueios) é só do Cliente; fora do pacote principal ele fica abaixo de 500 kB.
const AdminSlots = lazy(() => import('./pages/AdminSlots'));

const STUDIO_ROLES: UserRole[] = ['Client', 'Student'];

/** Exige sessão e, enquanto houver troca obrigatória, leva à criação de senha nova. */
function ProtectedRoute({ children }: { children: React.ReactNode }) {
  const { isAuthenticated, isLoading, mustChangePassword } = useAuth();

  if (isLoading) {
    return <Loading fullScreen message="Carregando..." />;
  }

  if (!isAuthenticated) {
    return <Navigate to="/login" replace />;
  }

  if (mustChangePassword) {
    return <Navigate to="/change-password" replace />;
  }

  return <Layout>{children}</Layout>;
}

/** Libera a tela só para os perfis informados; os demais vão para a tela inicial do próprio perfil. */
function RoleRoute({ roles, children }: { roles: UserRole[]; children: React.ReactNode }) {
  const { user } = useAuth();

  if (!user || !roles.includes(user.role)) {
    return <Navigate to={homePath(user?.role)} replace />;
  }

  return <>{children}</>;
}

function AppRoutes() {
  const { isAuthenticated, isLoading, user, mustChangePassword } = useAuth();

  if (isLoading) {
    return <Loading fullScreen message="Carregando..." />;
  }

  const home = !isAuthenticated ? '/login' : mustChangePassword ? '/change-password' : homePath(user?.role);
  const isStudent = user?.role === 'Student';

  return (
    <Routes>
      {/* Public Routes */}
      <Route path="/login" element={isAuthenticated ? <Navigate to={home} replace /> : <Login />} />
      <Route path="/forgot-password" element={isAuthenticated ? <Navigate to={home} replace /> : <ForgotPassword />} />

      {/* Criação de senha nova: só durante a troca obrigatória */}
      <Route
        path="/change-password"
        element={isAuthenticated && mustChangePassword ? <ChangePassword /> : <Navigate to={home} replace />}
      />

      {/* Cliente e Aluno */}
      <Route path="/dashboard" element={
        <ProtectedRoute>
          <RoleRoute roles={STUDIO_ROLES}>{isStudent ? <Dashboard /> : <ClientDashboard />}</RoleRoute>
        </ProtectedRoute>
      } />
      <Route path="/schedule" element={
        <ProtectedRoute>
          <RoleRoute roles={STUDIO_ROLES}>{isStudent ? <Schedule /> : <AdminSchedule />}</RoleRoute>
        </ProtectedRoute>
      } />
      <Route path="/payments" element={
        <ProtectedRoute>
          <RoleRoute roles={STUDIO_ROLES}>{isStudent ? <Payments /> : <AdminPayments />}</RoleRoute>
        </ProtectedRoute>
      } />

      {/* Cliente */}
      <Route path="/students" element={
        <ProtectedRoute>
          <RoleRoute roles={['Client']}>
            <ClientStudents />
          </RoleRoute>
        </ProtectedRoute>
      } />
      <Route path="/slots" element={
        <ProtectedRoute>
          <RoleRoute roles={['Client']}>
            <Suspense fallback={<PageSkeleton stats={0} rows={4} label="Carregando horários" />}>
              <AdminSlots />
            </Suspense>
          </RoleRoute>
        </ProtectedRoute>
      } />
      <Route path="/activities" element={
        <ProtectedRoute>
          <RoleRoute roles={['Client']}>
            <Activities />
          </RoleRoute>
        </ProtectedRoute>
      } />
      <Route path="/professionals" element={
        <ProtectedRoute>
          <RoleRoute roles={['Client']}>
            <Professionals />
          </RoleRoute>
        </ProtectedRoute>
      } />

      {/* ADM */}
      <Route path="/admin" element={
        <ProtectedRoute>
          <RoleRoute roles={['Admin']}>
            <Suspense fallback={<PageSkeleton stats={4} rows={3} label="Carregando painel" />}>
              <AdminDashboard />
            </Suspense>
          </RoleRoute>
        </ProtectedRoute>
      } />
      <Route path="/admin/clients" element={
        <ProtectedRoute>
          <RoleRoute roles={['Admin']}>
            <AdminClients />
          </RoleRoute>
        </ProtectedRoute>
      } />
      <Route path="/admin/clients/:id" element={
        <ProtectedRoute>
          <RoleRoute roles={['Admin']}>
            <AdminClientDetail />
          </RoleRoute>
        </ProtectedRoute>
      } />

      {/* Todos os perfis */}
      <Route path="/profile" element={
        <ProtectedRoute>
          <Profile />
        </ProtectedRoute>
      } />

      {/* Default redirect */}
      <Route path="/" element={<Navigate to={home} replace />} />
      <Route path="*" element={<Navigate to={home} replace />} />
    </Routes>
  );
}

export default function App() {
  return (
    <AuthProvider>
      <ClientAccountProvider>
        <ToastProvider>
          <AppRoutes />
        </ToastProvider>
      </ClientAccountProvider>
    </AuthProvider>
  );
}
