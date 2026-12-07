import React, { useState } from 'react';
import { Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import { Modal, Portal } from 'react-native-paper';
import { Clock } from 'lucide-react-native';
import { api, getErrorMessage } from '../services/api';
import { AppButton } from './Button';
import { AppInput } from './Input';
import { InlineAlert } from './Alert';
import { colors, fonts, radius, spacing, text } from '../theme';

// Duração padrão do endpoint POST /api/schedulings (CreateSchedulingRequest.DurationInMinutes).
const DURATION_MINUTES = 60;
const DAYS_AHEAD = 14;

const pad = (n: number) => String(n).padStart(2, '0');
const toIsoDate = (d: Date) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;

interface ScheduleClassSheetProps {
  visible: boolean;
  studentId?: string;
  onDismiss: () => void;
  onScheduled: () => void;
}

/**
 * Agendamento de uma aula avulsa. Regras de frequência, conflito, bloqueio e pendência
 * são validadas pela API; a tela só mostra a resposta.
 */
export function ScheduleClassSheet({ visible, studentId, onDismiss, onScheduled }: ScheduleClassSheetProps) {
  // Próximos 14 dias a partir de hoje (recalculado a cada abertura).
  const base = new Date();
  const days = Array.from({ length: DAYS_AHEAD }, (_, i) => new Date(base.getFullYear(), base.getMonth(), base.getDate() + i));

  const [date, setDate] = useState(() => toIsoDate(new Date()));
  const [time, setTime] = useState('');
  const [error, setError] = useState('');
  const [isSaving, setIsSaving] = useState(false);

  // O formulário volta ao estado inicial ao fechar, para abrir sempre limpo.
  const reset = () => {
    setDate(toIsoDate(new Date()));
    setTime('');
    setError('');
  };

  const close = () => {
    reset();
    onDismiss();
  };

  // Aceita "1730" ou "17:30" e mostra sempre HH:MM.
  const onTimeChange = (value: string) => {
    const digits = value.replace(/\D/g, '').slice(0, 4);
    setTime(digits.length > 2 ? `${digits.slice(0, 2)}:${digits.slice(2)}` : digits);
    setError('');
  };

  const handleSubmit = async () => {
    if (!studentId) {
      setError('Aluno não identificado. Entre novamente.');
      return;
    }
    const match = /^([01]\d|2[0-3]):([0-5]\d)$/.exec(time);
    if (!match) {
      setError('Informe o horário no formato HH:MM, por exemplo 17:30.');
      return;
    }
    setIsSaving(true);
    setError('');
    try {
      await api.post('/api/schedulings', {
        studentId,
        scheduledDate: date,
        startTime: `${time}:00`,
        durationInMinutes: DURATION_MINUTES,
      });
      reset();
      onScheduled();
    } catch (err) {
      setError(getErrorMessage(err, 'Não foi possível agendar a aula.'));
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <Portal>
      <Modal visible={visible} onDismiss={isSaving ? undefined : close} contentContainerStyle={styles.sheet}>
        <View style={styles.handle} />
        <Text style={text.heading}>Agendar aula</Text>
        <Text style={[text.bodySm, styles.subtitle]}>Escolha o dia e o horário de início. A aula dura {DURATION_MINUTES} minutos.</Text>

        <Text style={[text.label, styles.label]}>Dia</Text>
        <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={styles.days}>
          {days.map((d) => {
            const iso = toIsoDate(d);
            const active = iso === date;
            const weekday = d.toLocaleDateString('pt-BR', { weekday: 'short' }).replace('.', '').toUpperCase();
            return (
              <Pressable
                key={iso}
                onPress={() => {
                  setDate(iso);
                  setError('');
                }}
                accessibilityRole="button"
                accessibilityState={{ selected: active }}
                accessibilityLabel={d.toLocaleDateString('pt-BR', { weekday: 'long', day: 'numeric', month: 'long' })}
                style={[styles.day, active && styles.dayActive]}
              >
                <Text style={[styles.dayWeek, active && styles.dayTextActive]}>{weekday}</Text>
                <Text style={[styles.dayNumber, active && styles.dayTextActive]}>{pad(d.getDate())}</Text>
              </Pressable>
            );
          })}
        </ScrollView>

        <AppInput
          label="Horário de início (HH:MM)"
          value={time}
          onChangeText={onTimeChange}
          icon={Clock}
          keyboardType="number-pad"
          maxLength={5}
          returnKeyType="done"
          onSubmitEditing={handleSubmit}
        />

        {error ? <InlineAlert tone="error" message={error} /> : null}

        <AppButton title="Agendar" onPress={handleSubmit} loading={isSaving} fullWidth size="large" />
        <AppButton title="Cancelar" variant="tertiary" onPress={close} disabled={isSaving} fullWidth style={styles.cancel} />
      </Modal>
    </Portal>
  );
}

const styles = StyleSheet.create({
  sheet: {
    backgroundColor: colors.surface.raised,
    padding: spacing[6],
    margin: spacing[4],
    borderRadius: radius.lg,
  },
  handle: {
    alignSelf: 'center',
    width: 36,
    height: 4,
    borderRadius: 2,
    backgroundColor: colors.border.subtle,
    marginBottom: spacing[4],
  },
  subtitle: {
    marginTop: spacing[1],
  },
  label: {
    marginTop: spacing[5],
    marginBottom: spacing[2],
  },
  days: {
    gap: spacing[2],
    paddingBottom: spacing[4],
  },
  day: {
    width: 56,
    height: 64,
    borderRadius: radius.md,
    borderWidth: 1,
    borderColor: colors.border.subtle,
    backgroundColor: colors.surface.raised,
    alignItems: 'center',
    justifyContent: 'center',
  },
  dayActive: {
    backgroundColor: colors.brand.ink,
    borderColor: colors.brand.ink,
  },
  dayWeek: {
    fontFamily: fonts.medium,
    fontSize: 11,
    letterSpacing: 0.6,
    color: colors.text.secondary,
  },
  dayNumber: {
    fontFamily: fonts.display,
    fontSize: 20,
    lineHeight: 24,
    color: colors.text.primary,
  },
  dayTextActive: {
    color: colors.text.inverse,
  },
  cancel: {
    marginTop: spacing[2],
  },
});

