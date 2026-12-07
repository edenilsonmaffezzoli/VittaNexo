import { Platform, TextStyle, ViewStyle } from 'react-native';
import { MD3LightTheme, configureFonts } from 'react-native-paper';
import tokens from './tokens.json';

// Tokens da identidade VittaNexo (Pulso Vivo). Fonte: brand kit 04-design-system/tokens.json.

/** Famílias carregadas em app/_layout.tsx. Cada peso é uma família própria no Android. */
export const fonts = {
  regular: 'Inter_400Regular',
  medium: 'Inter_500Medium',
  semibold: 'Inter_600SemiBold',
  bold: 'Inter_700Bold',
  displaySemibold: 'Manrope_600SemiBold',
  display: 'Manrope_700Bold',
  displayExtrabold: 'Manrope_800ExtraBold',
} as const;

export const colors = tokens.colors;
export const spacing = tokens.spacing;
export const radius = tokens.radius;
export { tokens };

/** Cor oficial com opacidade (fundo suave de badges e ícones). */
export function alpha(hex: string, opacity: number): string {
  const a = Math.round(opacity * 255).toString(16).padStart(2, '0');
  return `${hex}${a}`;
}

/** Escala tipográfica semântica (mesma do web). */
export const text = {
  display: { fontFamily: fonts.display, fontSize: 36, lineHeight: 42, letterSpacing: -0.6, color: colors.text.primary },
  title: { fontFamily: fonts.display, fontSize: 28, lineHeight: 34, letterSpacing: -0.4, color: colors.text.primary },
  heading: { fontFamily: fonts.displaySemibold, fontSize: 20, lineHeight: 26, letterSpacing: -0.2, color: colors.text.primary },
  metric: { fontFamily: fonts.displaySemibold, fontSize: 28, lineHeight: 32, color: colors.text.primary, fontVariant: ['tabular-nums'] },
  body: { fontFamily: fonts.regular, fontSize: 16, lineHeight: 24, color: colors.text.primary },
  bodyStrong: { fontFamily: fonts.semibold, fontSize: 16, lineHeight: 24, color: colors.text.primary },
  bodySm: { fontFamily: fonts.regular, fontSize: 14, lineHeight: 20, color: colors.text.secondary },
  label: { fontFamily: fonts.medium, fontSize: 14, lineHeight: 20, color: colors.text.primary },
  caption: { fontFamily: fonts.medium, fontSize: 12, lineHeight: 16, color: colors.text.secondary },
  overline: { fontFamily: fonts.semibold, fontSize: 11, lineHeight: 14, letterSpacing: 1.4, textTransform: 'uppercase', color: colors.text.link },
} satisfies Record<string, TextStyle>;

export const shadow = {
  sm: Platform.select<ViewStyle>({
    ios: { shadowColor: colors.brand.ink, shadowOffset: { width: 0, height: 2 }, shadowOpacity: 0.06, shadowRadius: 8 },
    default: { elevation: 1 },
  }),
  md: Platform.select<ViewStyle>({
    ios: { shadowColor: colors.brand.ink, shadowOffset: { width: 0, height: 8 }, shadowOpacity: 0.1, shadowRadius: 24 },
    default: { elevation: 4 },
  }),
};

const variant = (fontFamily: string, fontSize: number, lineHeight: number, letterSpacing = 0) => ({
  fontFamily,
  fontSize,
  lineHeight,
  letterSpacing,
  // O peso vem da família (Inter_600SemiBold etc.). "normal" evita negrito sintético.
  fontWeight: 'normal' as const,
});

const fontConfig = {
  displayLarge: variant(fonts.display, 36, 42, -0.6),
  displayMedium: variant(fonts.display, 32, 38, -0.5),
  displaySmall: variant(fonts.display, 28, 34, -0.4),
  headlineLarge: variant(fonts.display, 28, 34, -0.4),
  headlineMedium: variant(fonts.displaySemibold, 24, 30, -0.3),
  headlineSmall: variant(fonts.displaySemibold, 20, 26, -0.2),
  titleLarge: variant(fonts.displaySemibold, 20, 26, -0.2),
  titleMedium: variant(fonts.semibold, 16, 22),
  titleSmall: variant(fonts.semibold, 14, 20),
  bodyLarge: variant(fonts.regular, 16, 24),
  bodyMedium: variant(fonts.regular, 14, 20),
  bodySmall: variant(fonts.regular, 12, 16),
  labelLarge: variant(fonts.semibold, 14, 20),
  labelMedium: variant(fonts.medium, 12, 16),
  labelSmall: variant(fonts.medium, 11, 14),
};

export const theme = {
  ...MD3LightTheme,
  colors: {
    ...MD3LightTheme.colors,
    // Ação principal em coral com conteúdo marinho (4,9:1). Branco sobre coral seria 3,0:1.
    primary: colors.brand.coral,
    onPrimary: colors.brand.ink,
    primaryContainer: alpha(colors.brand.coral, 0.15),
    onPrimaryContainer: colors.brand.ink,
    secondary: colors.brand.teal,
    onSecondary: colors.text.inverse,
    secondaryContainer: alpha(colors.brand.mint, 0.6),
    onSecondaryContainer: colors.brand.ink,
    tertiary: colors.brand.teal,
    onTertiary: colors.text.inverse,
    tertiaryContainer: colors.brand.mint,
    onTertiaryContainer: colors.brand.ink,
    error: colors.state.error,
    onError: colors.text.inverse,
    errorContainer: alpha(colors.state.error, 0.1),
    onErrorContainer: colors.brand.ink,
    background: colors.surface.default,
    onBackground: colors.text.primary,
    surface: colors.surface.raised,
    onSurface: colors.text.primary,
    surfaceVariant: colors.surface.default,
    onSurfaceVariant: colors.text.secondary,
    outline: colors.border.subtle,
    outlineVariant: colors.border.subtle,
    shadow: colors.brand.ink,
    scrim: colors.brand.ink,
    inverseSurface: colors.brand.ink,
    inverseOnSurface: colors.text.inverse,
    inversePrimary: colors.brand.coral,
    surfaceDisabled: alpha(colors.brand.ink, 0.08),
    onSurfaceDisabled: alpha(colors.brand.ink, 0.38),
    backdrop: alpha(colors.brand.ink, 0.4),
    elevation: {
      level0: 'transparent',
      level1: colors.surface.raised,
      level2: colors.surface.raised,
      level3: colors.surface.raised,
      level4: colors.surface.raised,
      level5: colors.surface.raised,
    },
  },
  fonts: configureFonts({ config: fontConfig }),
  // Componentes próprios definem o raio explicitamente (12 px controles, 18 px cards).
  roundness: 3,
};

export type AppTheme = typeof theme;
