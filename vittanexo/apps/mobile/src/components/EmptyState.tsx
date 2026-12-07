import React from 'react';
import { StyleSheet, Text, View, ViewStyle } from 'react-native';
import { Inbox, LucideIcon } from 'lucide-react-native';
import { AppButton } from './Button';
import { alpha, colors, spacing, text } from '../theme';

interface EmptyStateProps {
  icon?: LucideIcon;
  title: string;
  message?: string;
  actionLabel?: string;
  onAction?: () => void;
  style?: ViewStyle;
}

export function EmptyState({ icon: Icon = Inbox, title, message, actionLabel, onAction, style }: EmptyStateProps) {
  return (
    <View style={[styles.container, style]}>
      <View style={styles.ring}>
        <View style={styles.icon}>
          <Icon size={28} color={colors.brand.teal} strokeWidth={1.75} />
        </View>
      </View>
      <Text style={[text.heading, styles.center]}>{title}</Text>
      {message && <Text style={[text.bodySm, styles.center, styles.message]}>{message}</Text>}
      {actionLabel && onAction && <AppButton title={actionLabel} onPress={onAction} style={styles.button} />}
    </View>
  );
}

const styles = StyleSheet.create({
  container: {
    alignItems: 'center',
    justifyContent: 'center',
    paddingVertical: spacing[10],
    paddingHorizontal: spacing[6],
  },
  ring: {
    padding: 6,
    borderRadius: 40,
    borderWidth: 1,
    borderColor: colors.brand.mint,
    marginBottom: spacing[5],
  },
  icon: {
    width: 64,
    height: 64,
    borderRadius: 32,
    alignItems: 'center',
    justifyContent: 'center',
    backgroundColor: alpha(colors.brand.mint, 0.5),
  },
  center: {
    textAlign: 'center',
  },
  message: {
    marginTop: spacing[2],
    maxWidth: 300,
  },
  button: {
    marginTop: spacing[6],
    alignSelf: 'center',
  },
});
