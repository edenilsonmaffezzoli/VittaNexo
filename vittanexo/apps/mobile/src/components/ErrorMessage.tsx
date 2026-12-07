import React from 'react';
import { StyleSheet, Text, View, ViewStyle } from 'react-native';
import { RefreshCw, WifiOff } from 'lucide-react-native';
import { AppButton } from './Button';
import { alpha, colors, spacing, text } from '../theme';

interface ErrorMessageProps {
  title?: string;
  message: string;
  onRetry?: () => void;
  style?: ViewStyle;
}

export function ErrorMessage({ title = 'Não foi possível carregar', message, onRetry, style }: ErrorMessageProps) {
  return (
    <View style={[styles.container, style]} accessibilityRole="alert">
      <View style={styles.icon}>
        <WifiOff size={26} color={colors.state.error} strokeWidth={1.75} />
      </View>
      <Text style={[text.heading, styles.title]}>{title}</Text>
      <Text style={[text.bodySm, styles.message]}>{message}</Text>
      {onRetry && <AppButton title="Tentar novamente" variant="secondary" icon={RefreshCw} onPress={onRetry} style={styles.button} />}
    </View>
  );
}

const styles = StyleSheet.create({
  container: {
    flex: 1,
    alignItems: 'center',
    justifyContent: 'center',
    padding: spacing[8],
    backgroundColor: colors.surface.default,
  },
  icon: {
    width: 56,
    height: 56,
    borderRadius: 28,
    alignItems: 'center',
    justifyContent: 'center',
    backgroundColor: alpha(colors.state.error, 0.1),
    marginBottom: spacing[5],
  },
  title: {
    textAlign: 'center',
  },
  message: {
    textAlign: 'center',
    marginTop: spacing[2],
    maxWidth: 320,
  },
  button: {
    marginTop: spacing[6],
    alignSelf: 'center',
  },
});
