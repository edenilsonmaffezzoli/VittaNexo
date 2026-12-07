import React, { ReactNode } from 'react';
import { StyleSheet, Text, View, ViewStyle } from 'react-native';
import type { LucideIcon } from 'lucide-react-native';
import { AppCard } from './Card';
import { alpha, colors, radius, spacing, text } from '../theme';

type Tone = 'ink' | 'teal' | 'success' | 'warning' | 'error';

const tones: Record<Tone, { bg: string; fg: string }> = {
  ink: { bg: alpha(colors.brand.ink, 0.06), fg: colors.brand.ink },
  teal: { bg: alpha(colors.brand.mint, 0.6), fg: colors.brand.teal },
  success: { bg: alpha(colors.state.success, 0.1), fg: colors.state.success },
  warning: { bg: alpha(colors.state.warning, 0.15), fg: colors.brand.ink },
  error: { bg: alpha(colors.state.error, 0.1), fg: colors.state.error },
};

interface StatCardProps {
  label: string;
  value: ReactNode;
  icon: LucideIcon;
  tone?: Tone;
  style?: ViewStyle;
}

export function StatCard({ label, value, icon: Icon, tone = 'ink', style }: StatCardProps) {
  const t = tones[tone];
  return (
    <AppCard style={[styles.card, style ?? {}]}>
      <View style={styles.header}>
        {/* Duas linhas: em telas de 360 px, rótulos como "Alunos ativos" não cabem em uma ao lado do ícone. */}
        <Text style={[text.caption, styles.label]} numberOfLines={2}>
          {label}
        </Text>
        <View style={[styles.icon, { backgroundColor: t.bg }]}>
          <Icon size={16} color={t.fg} strokeWidth={1.75} />
        </View>
      </View>
      <Text style={[text.metric, styles.value]} numberOfLines={1} adjustsFontSizeToFit>
        {value}
      </Text>
    </AppCard>
  );
}

const styles = StyleSheet.create({
  card: {
    flex: 1,
    padding: spacing[4],
  },
  header: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    gap: spacing[2],
  },
  label: {
    flex: 1,
    fontSize: 13,
  },
  icon: {
    width: 30,
    height: 30,
    borderRadius: radius.sm,
    alignItems: 'center',
    justifyContent: 'center',
  },
  value: {
    marginTop: spacing[3],
    fontSize: 22,
    lineHeight: 28,
  },
});
