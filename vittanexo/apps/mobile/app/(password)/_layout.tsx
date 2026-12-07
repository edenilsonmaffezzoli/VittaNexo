import { Stack } from 'expo-router';
import { theme } from '../../src/theme';

/** Grupo liberado só enquanto a sessão está com troca obrigatória de senha. */
export default function PasswordLayout() {
  return (
    <Stack
      screenOptions={{
        headerShown: false,
        contentStyle: { backgroundColor: theme.colors.background },
      }}
    >
      <Stack.Screen name="change-password" />
    </Stack>
  );
}
