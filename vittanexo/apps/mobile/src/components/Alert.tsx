import React, { ReactNode } from 'react';
import { StyleSheet, Text, View, ViewStyle } from 'react-native';
import { AlertTriangle, CheckCircle2, Info, XCircle } from 'lucide-react-native';
import { alpha, colors, fonts, radius, spacing, text } from '../theme';

type Tone = 'info' | 'success' | 'warning' | 'error';

const config = {
  info: { color: colors.state.info, icon: Info },
  success: { color: colors.state.success, icon: CheckCircle2 },
  warning: { color: colors.state.warning, icon: AlertTriangle },
  error: { color: colors.state.error, icon: XCircle },
};

interface InlineAlertProps {
  tone?: Tone;
  title?: string;
  message?: string;
  children?: ReactNode;
  style?: ViewStyle;
}

/** Aviso dentro da tela. Combina cor, ícone e texto (o texto fica em marinho). */
export function InlineAlert({ tone = 'info', title, message, children, style }: InlineAlertProps) {
  const c = config[tone];
  const Icon = c.icon;
  return (
    <View
      style={[styles.box, { backgroundColor: alpha(c.color, tone === 'warning' ? 0.1 : 0.07), borderColor: alpha(c.color, 0.3) }, style]}
      accessibilityRole={tone === 'error' || tone === 'warning' ? 'alert' : 'text'}
    >
      <Icon size={20} color={c.color} strokeWidth={1.75} style={styles.icon} />
      <View style={styles.body}>
        {title && <Text style={styles.title}>{title}</Text>}
        {message && <Text style={[text.bodySm, styles.message]}>{message}</Text>}
        {children}
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  box: {
    flexDirection: 'row',
    gap: spacing[3],
    padding: spacing[4],
    borderRadius: radius.md,
    borderWidth: 1,
    marginBottom: spacing[4],
  },
  icon: {
    marginTop: 1,
  },
  body: {
    flex: 1,
  },
  title: {
    fontFamily: fonts.semibold,
    fontSize: 14,
    lineHeight: 20,
    color: colors.text.primary,
  },
  message: {
    color: colors.text.primary,
    marginTop: 2,
  },
});
