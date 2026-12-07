import React, { useState } from 'react';
import { KeyboardAvoidingView, Platform, ScrollView, StyleSheet, Text, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import { useRouter } from 'expo-router';
import { ArrowLeft, Mail } from 'lucide-react-native';
import { getErrorMessage } from '../../src/services/api';
import { AppButton, AppInput, InlineAlert, Logo } from '../../src/components';
import { colors, spacing, text } from '../../src/theme';

export default function ForgotPasswordScreen() {
  const router = useRouter();

  const [email, setEmail] = useState('');
  const [isLoading, setIsLoading] = useState(false);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');

  const handleSubmit = async () => {
    if (!email.trim()) {
      setError('Por favor, informe seu e-mail');
      return;
    }

    setIsLoading(true);
    setError('');
    setMessage('');

    try {
      // Funcionalidade de recuperação de senha será implementada após aprovação de requisitos
      setMessage('Funcionalidade em desenvolvimento. Entre em contato com o administrador.');
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao processar solicitação'));
    } finally {
      setIsLoading(false);
    }
  };

  return (
    <SafeAreaView style={styles.safe} edges={['top', 'bottom']}>
      <KeyboardAvoidingView style={styles.flex} behavior={Platform.OS === 'ios' ? 'padding' : 'height'}>
        <ScrollView contentContainerStyle={styles.scroll} keyboardShouldPersistTaps="handled">
          <View style={styles.content}>
            <Logo variant="horizontal" width={140} style={styles.logo} />

            <Text style={text.title}>Recuperar senha</Text>
            <Text style={[text.bodySm, styles.subtitle]}>
              Informe seu e-mail cadastrado e enviaremos instruções para redefinir sua senha.
            </Text>

            <AppInput
              label="E-mail"
              value={email}
              onChangeText={(t) => {
                setEmail(t);
                setError('');
                setMessage('');
              }}
              icon={Mail}
              keyboardType="email-address"
              autoCapitalize="none"
              autoCorrect={false}
              autoComplete="email"
            />

            {error ? <InlineAlert tone="error" message={error} /> : null}
            {message ? <InlineAlert tone="info" message={message} /> : null}

            <AppButton title="Enviar" onPress={handleSubmit} loading={isLoading} fullWidth size="large" />
            <AppButton title="Voltar para login" icon={ArrowLeft} onPress={() => router.back()} variant="tertiary" style={styles.back} />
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
  logo: {
    marginBottom: spacing[10],
  },
  subtitle: {
    marginTop: spacing[2],
    marginBottom: spacing[6],
  },
  back: {
    marginTop: spacing[4],
    alignSelf: 'center',
  },
});
