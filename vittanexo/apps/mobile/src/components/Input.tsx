import React, { useState } from 'react';
import { StyleSheet, Text, TextInputProps as RNTextInputProps, View } from 'react-native';
import { TextInput } from 'react-native-paper';
import { AlertCircle, Eye, EyeOff, LucideIcon } from 'lucide-react-native';
import { colors, fonts, radius, spacing, text } from '../theme';

type PassThroughInputProps = Pick<
  RNTextInputProps,
  | 'keyboardType'
  | 'autoCapitalize'
  | 'autoCorrect'
  | 'autoComplete'
  | 'secureTextEntry'
  | 'textContentType'
  | 'returnKeyType'
  | 'onSubmitEditing'
  | 'maxLength'
  | 'placeholder'
  | 'accessibilityLabel'
>;

interface AppInputProps extends PassThroughInputProps {
  label: string;
  value: string;
  onChangeText: (text: string) => void;
  error?: string;
  hint?: string;
  icon?: LucideIcon;
  /** Mostra o botão de exibir/ocultar senha. */
  password?: boolean;
  disabled?: boolean;
  multiline?: boolean;
  numberOfLines?: number;
}

export function AppInput({
  label,
  value,
  onChangeText,
  error,
  hint,
  icon: Icon,
  password = false,
  disabled = false,
  multiline = false,
  numberOfLines = 1,
  secureTextEntry,
  ...props
}: AppInputProps) {
  const [visible, setVisible] = useState(false);
  const iconColor = error ? colors.state.error : colors.text.secondary;

  return (
    <View style={styles.container}>
      <TextInput
        mode="outlined"
        label={label}
        value={value}
        onChangeText={onChangeText}
        disabled={disabled}
        multiline={multiline}
        numberOfLines={numberOfLines}
        error={!!error}
        secureTextEntry={password ? !visible : secureTextEntry}
        outlineColor={colors.border.subtle}
        activeOutlineColor={colors.brand.teal}
        textColor={colors.text.primary}
        left={Icon ? <TextInput.Icon icon={({ size }) => <Icon size={size - 4} color={iconColor} strokeWidth={1.75} />} /> : undefined}
        right={
          password ? (
            <TextInput.Icon
              icon={({ size }) =>
                visible ? (
                  <EyeOff size={size - 4} color={colors.text.secondary} strokeWidth={1.75} />
                ) : (
                  <Eye size={size - 4} color={colors.text.secondary} strokeWidth={1.75} />
                )
              }
              onPress={() => setVisible(!visible)}
              accessibilityLabel={visible ? 'Ocultar senha' : 'Mostrar senha'}
            />
          ) : undefined
        }
        style={[styles.input, multiline && styles.multiline]}
        contentStyle={styles.content}
        outlineStyle={styles.outline}
        {...props}
      />
      {(error || hint) && (
        <View style={styles.message} accessibilityLiveRegion={error ? 'polite' : 'none'}>
          {error && <AlertCircle size={14} color={colors.state.error} strokeWidth={1.75} />}
          <Text style={[text.caption, error && { color: colors.state.error }]}>{error || hint}</Text>
        </View>
      )}
    </View>
  );
}

const styles = StyleSheet.create({
  container: {
    marginBottom: spacing[4],
  },
  input: {
    backgroundColor: colors.surface.raised,
    fontFamily: fonts.regular,
    fontSize: 15,
  },
  content: {
    fontFamily: fonts.regular,
  },
  multiline: {
    minHeight: 100,
  },
  outline: {
    borderRadius: radius.md,
  },
  message: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing[1],
    marginTop: spacing[1],
    paddingHorizontal: spacing[1],
  },
});
