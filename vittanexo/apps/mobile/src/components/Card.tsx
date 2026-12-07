import React, { ReactNode } from 'react';
import { StyleSheet, View, ViewStyle } from 'react-native';
import { colors, radius, shadow, spacing } from '../theme';

interface AppCardProps {
  children: ReactNode;
  style?: ViewStyle | ViewStyle[];
  padded?: boolean;
  /** Mantido por compatibilidade. Cards usam a sombra sm do brand kit. */
  elevated?: boolean;
}

export function AppCard({ children, style, padded = true }: AppCardProps) {
  return <View style={[styles.card, padded && styles.padded, style]}>{children}</View>;
}

const styles = StyleSheet.create({
  card: {
    backgroundColor: colors.surface.raised,
    borderRadius: radius.lg,
    borderWidth: StyleSheet.hairlineWidth,
    borderColor: colors.border.subtle,
    marginBottom: spacing[4],
    ...shadow.sm,
  },
  padded: {
    padding: spacing[5],
  },
});
