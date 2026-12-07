import { Routes, Route, Navigate } from 'react-router';
import { AuthProvider, useAuth } from './contexts/AuthContext';
import { Loading, ToastProvider } from './components';
import { Layout } from './components/Layout';

// Pages
import Login from './pages/Login';
import ForgotPassword from './pages/ForgotPassword';
import Dashboard from './pages/Dashboard';
import Schedule from './pages/Schedule';
import Payments from './pages/Payments';
import Profile from './pages/Profile';
import AdminDashboard from './pages/AdminDashboard';
import AdminStudents from './pages/AdminStudents';
import AdminSchedule from './pages/AdminSchedule';
import AdminPayments from './pages/AdminPayments';
import AdminSlots from './pages/AdminSlots';

function ProtectedRoute({ children }: { children: React.ReactNode }) {
  const { isAuthenticated, isLoading } = useAuth();

  if (isLoading) {
    return <Loading fullScreen message="Carregando..." />;
  }

  if (!isAuthenticated) {
    return <Navigate to="/login" replace />;
  }

  return <Layout>{children}</Layout>;
}

function AdminRoute({ children }: { children: React.ReactNode }) {
  const { user, isLoading } = useAuth();

  if (isLoading) {
    return <Loading fullScreen message="Carregando..." />;
  }

  if (user?.role !== 'Admin') {
    return <Navigate to="/dashboard" replace />;
  }

  return <>{children}</>;
}

function AppRoutes() {
  const { isAuthenticated, isLoading, user } = useAuth();

  if (isLoading) {
    return <Loading fullScreen message="Carregando..." />;
  }

  return (
    <Routes>
      {/* Public Routes */}
      <Route path="/login" element={isAuthenticated ? <Navigate to="/dashboard" replace /> : <Login />} />
      <Route path="/forgot-password" element={isAuthenticated ? <Navigate to="/dashboard" replace /> : <ForgotPassword />} />
      
      {/* Protected Routes */}
      <Route path="/dashboard" element={
        <ProtectedRoute>
          {user?.role === 'Admin' ? <AdminDashboard /> : <Dashboard />}
        </ProtectedRoute>
      } />
      <Route path="/schedule" element={
        <ProtectedRoute>
          {user?.role === 'Admin' ? <AdminSchedule /> : <Schedule />}
        </ProtectedRoute>
      } />
      <Route path="/payments" element={
        <ProtectedRoute>
          {user?.role === 'Admin' ? <AdminPayments /> : <Payments />}
        </ProtectedRoute>
      } />
      <Route path="/profile" element={
        <ProtectedRoute>
          <Profile />
        </ProtectedRoute>
      } />

      {/* Admin Routes */}
      <Route path="/admin/students" element={
        <ProtectedRoute>
          <AdminRoute>
            <AdminStudents />
          </AdminRoute>
        </ProtectedRoute>
      } />

      <Route path="/admin/slots" element={
        <ProtectedRoute>
          <AdminRoute>
            <AdminSlots />
          </AdminRoute>
        </ProtectedRoute>
      } />

      {/* Default redirect */}
      <Route path="/" element={<Navigate to={isAuthenticated ? "/dashboard" : "/login"} replace />} />
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}

export default function App() {
  return (
    <AuthProvider>
      <ToastProvider>
        <AppRoutes />
      </ToastProvider>
    </AuthProvider>
  );
}