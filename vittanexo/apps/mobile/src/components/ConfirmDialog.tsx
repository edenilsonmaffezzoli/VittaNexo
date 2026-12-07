import React from 'react';
import { StyleSheet, Text, View } from 'react-native';
import { Dialog, Portal } from 'react-native-paper';
import { AppButton } from './Button';
import { colors, radius, spacing, text } from '../theme';

interface ConfirmDialogProps {
  visible: boolean;
  title: string;
  message?: string;
  confirmLabel?: string;
  cancelLabel?: string;
  tone?: 'default' | 'danger';
  loading?: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}

/** Confirmação com o visual do app; a ação só roda depois de confirmar. */
export function ConfirmDialog({
  visible,
  title,
  message,
  confirmLabel = 'Confirmar',
  cancelLabel = 'Voltar',
  tone = 'default',
  loading = false,
  onConfirm,
  onCancel,
}: ConfirmDialogProps) {
  return (
    <Portal>
      <Dialog visible={visible} onDismiss={loading ? undefined : onCancel} style={styles.dialog}>
        <Dialog.Content>
          <Text style={text.heading}>{title}</Text>
          {message ? <Text style={[text.bodySm, styles.message]}>{message}</Text> : null}
        </Dialog.Content>
        <View style={styles.actions}>
          <AppButton title={confirmLabel} variant={tone === 'danger' ? 'danger' : 'primary'} onPress={onConfirm} loading={loading} fullWidth />
          <AppButton title={cancelLabel} variant="tertiary" onPress={onCancel} disabled={loading} fullWidth />
        </View>
      </Dialog>
    </Portal>
  );
}

const styles = StyleSheet.create({
  dialog: {
    backgroundColor: colors.surface.raised,
    borderRadius: radius.lg,
  },
  message: {
    marginTop: spacing[2],
  },
  actions: {
    gap: spacing[2],
    paddingHorizontal: spacing[6],
    paddingBottom: spacing[5],
  },
});
