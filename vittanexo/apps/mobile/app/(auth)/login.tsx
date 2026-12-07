import React, { useState } from 'react';
import { KeyboardAvoidingView, Platform, Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import { useRouter } from 'expo-router';
import { Lock, UserRound } from 'lucide-react-native';
import { useAuth } from '../../src/contexts/AuthContext';
import { getErrorMessage } from '../../src/services/api';
import { AppButton, AppInput, InlineAlert, Logo } from '../../src/components';
import { colors, fonts, radius, spacing, text } from '../../src/theme';

export default function LoginScreen() {
  const router = useRouter();
  const { login, sessionNotice, clearSessionNotice } = useAuth();

  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [isLoading, setIsLoading] = useState(false);
  const [error, setError] = useState('');

  const handleLogin = async () => {
    if (!username.trim() || !password.trim()) {
      setError('Por favor, preencha todos os campos');
      return;
    }

    setIsLoading(true);
    setError('');
    clearSessionNotice();

    try {
      // Com a sessão gravada, a navegação do layout raiz leva ao Início
      // ou à criação de senha nova, quando a senha é provisória.
      await login(username, password);
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao fazer login. Verifique suas credenciais.'));
    } finally {
      setIsLoading(false);
    }
  };

  return (
    <SafeAreaView style={styles.safe} edges={['top', 'bottom']}>
      <KeyboardAvoidingView style={styles.flex} behavior={Platform.OS === 'ios' ? 'padding' : 'height'}>
        <ScrollView contentContainerStyle={styles.scroll} keyboardShouldPersistTaps="handled">
          <View style={styles.content}>
            <View style={styles.header}>
              <Logo variant="vertical" width={168} />
            </View>

            <Text style={text.title}>Entrar</Text>
            <Text style={[text.bodySm, styles.subtitle]}>Use o usuário e a senha que você recebeu do seu estúdio ou do VittaNexo.</Text>

            <AppInput
              label="Usuário"
              value={username}
              onChangeText={(t) => {
                setUsername(t);
                setError('');
              }}
              icon={UserRound}
              autoCapitalize="none"
              autoCorrect={false}
              autoComplete="username"
              textContentType="username"
              returnKeyType="next"
            />

            <AppInput
              label="Senha"
              value={password}
              onChangeText={(t) => {
                setPassword(t);
                setError('');
              }}
              icon={Lock}
              password
              autoComplete="password"
              textContentType="password"
              returnKeyType="go"
              onSubmitEditing={handleLogin}
            />

            <Pressable
              onPress={() => router.push('/(auth)/forgot-password')}
              accessibilityRole="link"
              hitSlop={10}
              style={styles.forgot}
            >
              <Text style={styles.link}>Esqueci minha senha</Text>
            </Pressable>

            {/* Sessão encerrada pela API (ex.: Cliente desativado pelo ADM). */}
            {sessionNotice && !error ? <InlineAlert tone="warning" message={sessionNotice} /> : null}
            {error ? <InlineAlert tone="error" message={error} /> : null}

            <AppButton title="Entrar" onPress={handleLogin} loading={isLoading} fullWidth size="large" />

            <View style={styles.demo}>
              <Text style={styles.demoTitle}>AMBIENTE DE DEMONSTRAÇÃO</Text>
              {/* O ADM usa só o Portal, por isso não aparece aqui. */}
              <Text style={styles.demoText}>
                <Text style={styles.demoLabel}>Cliente  </Text>clientedemo / senhacliente
              </Text>
              <Text style={styles.demoText}>
                <Text style={styles.demoLabel}>Aluno    </Text>usuarioteste / senhateste
              </Text>
            </View>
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
    marginBottom: spacing[10],
  },
  subtitle: {
    marginTop: spacing[2],
    marginBottom: spacing[6],
  },
  forgot: {
    alignSelf: 'flex-end',
    marginTop: -spacing[1],
    marginBottom: spacing[5],
  },
  link: {
    fontFamily: fonts.semibold,
    fontSize: 14,
    color: colors.text.link,
  },
  demo: {
    marginTop: spacing[8],
    padding: spacing[4],
    borderRadius: radius.md,
    borderWidth: 1,
    borderStyle: 'dashed',
    borderColor: colors.border.subtle,
    backgroundColor: colors.surface.raised,
  },
  demoTitle: {
    fontFamily: fonts.semibold,
    fontSize: 11,
    letterSpacing: 1.2,
    color: colors.text.secondary,
    marginBottom: spacing[2],
  },
  demoText: {
    fontFamily: Platform.select({ ios: 'Menlo', default: 'monospace' }),
    fontSize: 13,
    color: colors.text.primary,
    lineHeight: 20,
  },
  demoLabel: {
    fontFamily: fonts.regular,
    color: colors.text.secondary,
  },
});
