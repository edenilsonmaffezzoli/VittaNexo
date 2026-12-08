import React from 'react';
import { ActivityIndicator, Pressable, StyleSheet, Text, View, ViewStyle } from 'react-native';
import type { LucideIcon } from 'lucide-react-native';
import { alpha, colors, fonts, radius, spacing } from '../theme';

type Variant = 'primary' | 'secondary' | 'tertiary' | 'danger';
type LegacyVariant = 'outline' | 'text';

interface AppButtonProps {
  title: string;
  onPress?: () => void;
  loading?: boolean;
  disabled?: boolean;
  variant?: Variant | LegacyVariant;
  size?: 'small' | 'medium' | 'large';
  fullWidth?: boolean;
  icon?: LucideIcon;
  style?: ViewStyle;
  /** Rótulo lido pelo leitor de tela quando o título sozinho não basta. Padrão: o título. */
  accessibilityLabel?: string;
  accessibilityHint?: string;
}

const resolve = (v: Variant | LegacyVariant): Variant => (v === 'outline' ? 'secondary' : v === 'text' ? 'tertiary' : v);

const palette: Record<Variant, { bg: string; bgPressed: string; fg: string; border?: string }> = {
  // Coral com rótulo marinho: 4,9:1 (WCAG AA).
  primary: { bg: colors.brand.coral, bgPressed: alpha(colors.brand.coral, 0.85), fg: colors.brand.ink },
  secondary: { bg: colors.surface.raised, bgPressed: alpha(colors.brand.ink, 0.05), fg: colors.brand.ink, border: alpha(colors.brand.ink, 0.25) },
  tertiary: { bg: 'transparent', bgPressed: alpha(colors.brand.mint, 0.5), fg: colors.text.link },
  danger: { bg: colors.surface.raised, bgPressed: alpha(colors.state.error, 0.06), fg: colors.state.error, border: alpha(colors.state.error, 0.4) },
};

const heights = { small: 40, medium: 48, large: 52 };

export function AppButton({
  title,
  onPress,
  loading = false,
  disabled = false,
  variant = 'primary',
  size = 'medium',
  fullWidth = false,
  icon: Icon,
  style,
  accessibilityLabel,
  accessibilityHint,
}: AppButtonProps) {
  const p = palette[resolve(variant)];
  const isDisabled = disabled || loading;
  return (
    <Pressable
      onPress={onPress}
      disabled={isDisabled}
      accessibilityRole="button"
      accessibilityLabel={accessibilityLabel ?? title}
      accessibilityHint={accessibilityHint}
      accessibilityState={{ disabled: isDisabled, busy: loading }}
      hitSlop={size === 'small' ? 4 : 0}
      style={({ pressed }) => [
        styles.base,
        {
          height: heights[size],
          paddingHorizontal: size === 'small' ? spacing[3] : spacing[5],
          backgroundColor: pressed ? p.bgPressed : p.bg,
          borderColor: p.border ?? 'transparent',
          borderWidth: p.border ? 1 : 0,
          opacity: isDisabled ? 0.5 : 1,
          transform: [{ scale: pressed ? 0.98 : 1 }],
        },
        fullWidth && styles.fullWidth,
        style,
      ]}
    >
      <View style={styles.content}>
        {loading ? <ActivityIndicator size="small" color={p.fg} /> : Icon ? <Icon size={18} color={p.fg} strokeWidth={1.75} /> : null}
        <Text style={[styles.label, { color: p.fg, fontSize: size === 'large' ? 16 : 14 }]} numberOfLines={1}>
          {title}
        </Text>
      </View>
    </Pressable>
  );
}

const styles = StyleSheet.create({
  base: {
    borderRadius: radius.md,
    alignItems: 'center',
    justifyContent: 'center',
    alignSelf: 'flex-start',
  },
  fullWidth: {
    alignSelf: 'stretch',
  },
  content: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing[2],
  },
  label: {
    fontFamily: fonts.semibold,
  },
});
