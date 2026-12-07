import React, { useEffect, useState } from 'react';
import { AccessibilityInfo, ActivityIndicator, Animated, StyleSheet, Text, View, ViewStyle } from 'react-native';
import { Logo } from './Logo';
import { colors, spacing, text } from '../theme';

interface LoadingProps {
  message?: string;
  size?: 'small' | 'large';
  /** Tela cheia com o símbolo da marca. */
  fullScreen?: boolean;
  style?: ViewStyle;
}

export function Loading({ message = 'Carregando...', size = 'large', fullScreen = false, style }: LoadingProps) {
  const [pulse] = useState(() => new Animated.Value(1));

  useEffect(() => {
    if (!fullScreen) return;
    let loop: Animated.CompositeAnimation | undefined;
    AccessibilityInfo.isReduceMotionEnabled().then((reduce) => {
      if (reduce) return;
      loop = Animated.loop(
        Animated.sequence([
          Animated.timing(pulse, { toValue: 0.55, duration: 700, useNativeDriver: true }),
          Animated.timing(pulse, { toValue: 1, duration: 700, useNativeDriver: true }),
        ]),
      );
      loop.start();
    });
    return () => loop?.stop();
  }, [fullScreen, pulse]);

  if (fullScreen) {
    return (
      <View style={[styles.fullScreen, style]} accessibilityRole="progressbar" accessibilityLabel={message}>
        <Animated.View style={{ opacity: pulse }}>
          <Logo variant="symbol" width={72} />
        </Animated.View>
        {message ? <Text style={[text.bodySm, styles.message]}>{message}</Text> : null}
      </View>
    );
  }

  return (
    <View style={[styles.container, style]} accessibilityRole="progressbar" accessibilityLabel={message}>
      <ActivityIndicator size={size} color={colors.brand.teal} />
      {message ? <Text style={[text.bodySm, styles.message]}>{message}</Text> : null}
    </View>
  );
}

const styles = StyleSheet.create({
  fullScreen: {
    flex: 1,
    justifyContent: 'center',
    alignItems: 'center',
    backgroundColor: colors.surface.default,
  },
  container: {
    padding: spacing[6],
    alignItems: 'center',
    justifyContent: 'center',
  },
  message: {
    marginTop: spacing[4],
    textAlign: 'center',
  },
});
