import React, { useState } from 'react';
import { KeyboardAvoidingView, Platform, ScrollView, StyleSheet, Text, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import { LogOut } from 'lucide-react-native';
import { useAuth } from '../../src/contexts/AuthContext';
import { AppButton, AppCard, ChangePasswordForm, Logo } from '../../src/components';
import { colors, spacing, text } from '../../src/theme';

/**
 * Criação de senha nova no primeiro acesso (ou depois de uma redefinição).
 * Ao concluir, a sessão sai da troca obrigatória e a navegação leva ao Início.
 */
export default function ChangePasswordScreen() {
  const { user, changePassword, logout } = useAuth();
  const [isLeaving, setIsLeaving] = useState(false);

  const handleLogout = async () => {
    setIsLeaving(true);
    try {
      await logout();
    } finally {
      setIsLeaving(false);
    }
  };

  return (
    <SafeAreaView style={styles.safe} edges={['top', 'bottom']}>
      <KeyboardAvoidingView style={styles.flex} behavior={Platform.OS === 'ios' ? 'padding' : 'height'}>
        <ScrollView contentContainerStyle={styles.scroll} keyboardShouldPersistTaps="handled">
          <View style={styles.content}>
            <View style={styles.header}>
              <Logo variant="horizontal" width={140} />
            </View>

            <AppCard>
              <Text style={text.title}>Crie sua senha</Text>
              <Text style={[text.bodySm, styles.subtitle]}>
                {user?.username ? `Olá, ${user.username}. ` : ''}
                Você entrou com uma senha provisória. Para continuar, crie uma senha só sua.
              </Text>

              <ChangePasswordForm currentLabel="Senha provisória" submitLabel="Salvar nova senha" onSubmit={changePassword} />
            </AppCard>

            <AppButton
              title="Sair"
              icon={LogOut}
              variant="tertiary"
              onPress={handleLogout}
              loading={isLeaving}
              style={styles.logout}
              accessibilityHint="Encerra a sessão e volta para o login"
            />
          </View>
        </ScrollView>
      </KeyboardAvoidingView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  safe: {
    flex: 1,
    backgroundColor: colors.surface.default,
  },
  flex: {
    flex: 1,
  },
  scroll: {
    flexGrow: 1,
    justifyContent: 'center',
    padding: spacing[6],
  },
  content: {
    width: '100%',
    maxWidth: 420,
    alignSelf: 'center',
  },
  header: {
    alignItems: 'center',
    marginBottom: spacing[8],
  },
  subtitle: {
    marginTop: spacing[2],
    marginBottom: spacing[6],
  },
  logout: {
    alignSelf: 'center',
  },
});
