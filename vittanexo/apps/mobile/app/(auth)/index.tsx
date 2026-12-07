import { Redirect } from 'expo-router';
import { useAuth } from '../../src/contexts/AuthContext';
import { Loading } from '../../src/components';

export default function AuthIndex() {
  const { isAuthenticated, isLoading } = useAuth();

  if (isLoading) {
    return <Loading fullScreen />;
  }

  if (isAuthenticated) {
    return <Redirect href="/(app)/home" />;
  }

  return <Redirect href="/(auth)/login" />;
}