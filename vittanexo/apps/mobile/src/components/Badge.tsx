import React from 'react';
import { StyleSheet, Text, View, ViewStyle } from 'react-native';
import { alpha, colors, fonts, radius, spacing } from '../theme';

export type BadgeTone = 'success' | 'warning' | 'error' | 'info' | 'neutral' | 'brand';
type LegacyTone = 'default';

interface BadgeProps {
  label: string;
  tone?: BadgeTone;
  /** Aceito por compatibilidade. */
  variant?: BadgeTone | LegacyTone;
  style?: ViewStyle;
}

// Fundo com a cor oficial em baixa opacidade, ponto na cor do estado e texto marinho
// (o âmbar #B97818 não atinge 4,5:1 como texto).
const tones: Record<BadgeTone, { bg: string; dot: string }> = {
  success: { bg: alpha(colors.state.success, 0.1), dot: colors.state.success },
  warning: { bg: alpha(colors.state.warning, 0.15), dot: colors.state.warning },
  error: { bg: alpha(colors.state.error, 0.1), dot: colors.state.error },
  info: { bg: alpha(colors.state.info, 0.1), dot: colors.state.info },
  neutral: { bg: alpha(colors.brand.ink, 0.06), dot: colors.text.secondary },
  brand: { bg: alpha(colors.brand.mint, 0.6), dot: colors.brand.teal },
};

export function Badge({ label, tone, variant, style }: BadgeProps) {
  const resolved: BadgeTone = tone ?? (variant === 'default' || !variant ? 'neutral' : variant);
  const t = tones[resolved];
  return (
    <View style={[styles.badge, { backgroundColor: t.bg }, style]} accessible accessibilityLabel={label}>
      <View style={[styles.dot, { backgroundColor: t.dot }]} />
      <Text style={styles.text} numberOfLines={1}>
        {label}
      </Text>
    </View>
  );
}

const styles = StyleSheet.create({
  badge: {
    flexDirection: 'row',
    alignItems: 'center',
    alignSelf: 'flex-start',
    gap: 6,
    height: 26,
    paddingHorizontal: spacing[3],
    borderRadius: radius.pill,
  },
  dot: {
    width: 6,
    height: 6,
    borderRadius: 3,
  },
  text: {
    fontFamily: fonts.medium,
    fontSize: 12,
    color: colors.brand.ink,
  },
});
