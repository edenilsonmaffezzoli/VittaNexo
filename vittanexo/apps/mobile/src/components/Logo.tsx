import React from 'react';
import { View, ViewStyle } from 'react-native';
import { SvgXml } from 'react-native-svg';
import { LOGOS, LogoVariant } from '../brand/logos';

interface LogoProps {
  variant?: LogoVariant;
  /** Largura em pontos. Mínimo de marca: 120 no horizontal e 24 no símbolo. */
  width: number;
  style?: ViewStyle;
}

export function Logo({ variant = 'horizontal', width, style }: LogoProps) {
  const logo = LOGOS[variant];
  const height = Math.round(width / logo.ratio);
  return (
    <View style={style} accessible accessibilityRole="image" accessibilityLabel="VittaNexo">
      <SvgXml xml={logo.xml} width={width} height={height} />
    </View>
  );
}
