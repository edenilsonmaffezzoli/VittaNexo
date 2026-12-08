import React, { useEffect, useState } from 'react';
import { ActivityIndicator, Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import { Modal, Portal } from 'react-native-paper';
import { Clock, UserRound } from 'lucide-react-native';
import { api, DaySlot, MyActivity, getErrorMessage } from '../services/api';
import { AppButton } from './Button';
import { InlineAlert } from './Alert';
import { alpha, colors, fonts, radius, spacing, text } from '../theme';
import { NO_ENROLLMENT_MESSAGE, daySlotStatus, professionalLabel, slotDuration, slotRange } from '../lib/slots';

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
 * Agendamento de uma aula avulsa: primeiro a atividade, depois o dia e um dos horários liberados
 * dessa atividade. Matrícula, limite semanal, lotação, bloqueio e pendência são validados pela API;
 * a tela só mostra a resposta.
 */
export function ScheduleClassSheet({ visible, studentId, onDismiss, onScheduled }: ScheduleClassSheetProps) {
  // Próximos 14 dias a partir de hoje (recalculado a cada abertura).
  const base = new Date();
  const days = Array.from({ length: DAYS_AHEAD }, (_, i) => new Date(base.getFullYear(), base.getMonth(), base.getDate() + i));

  const [activities, setActivities] = useState<MyActivity[] | null>(null);
  const [activityId, setActivityId] = useState<string | null>(null);
  const [date, setDate] = useState(() => toIsoDate(new Date()));
  const [slots, setSlots] = useState<DaySlot[]>([]);
  const [isLoadingSlots, setIsLoadingSlots] = useState(false);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [error, setError] = useState('');
  const [isSaving, setIsSaving] = useState(false);

  // Muda para recarregar os horários do mesmo dia (por exemplo, depois de uma recusa da API).
  const [reloadKey, setReloadKey] = useState(0);

  // Atividades com Matrícula e o uso na semana, a cada abertura.
  useEffect(() => {
    if (!visible) return;
    let cancelled = false;
    api
      .get<MyActivity[]>('/api/activities/mine')
      .then((response) => {
        if (cancelled) return;
        setActivities(response.data);
        // Com uma Matrícula só, ela já vem escolhida.
        setActivityId((current) =>
          current && response.data.some((a) => a.activityId === current)
            ? current
            : response.data.length === 1
              ? response.data[0].activityId
              : null,
        );
      })
      .catch((err) => {
        if (cancelled) return;
        setActivities([]);
        setError(getErrorMessage(err, 'Não foi possível carregar as suas atividades.'));
      });
    return () => {
      cancelled = true;
    };
  }, [visible, reloadKey]);

  // Horários do dia da atividade escolhida.
  useEffect(() => {
    if (!visible || !activityId) return;
    let cancelled = false;
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga de dados ao abrir e ao trocar a atividade ou o dia
    setIsLoadingSlots(true);
    api
      .get<DaySlot[]>('/api/availableslots/day', { params: { date, activityId } })
      .then((response) => {
        if (!cancelled) setSlots(response.data);
      })
      .catch((err) => {
        if (cancelled) return;
        setSlots([]);
        setError(getErrorMessage(err, 'Não foi possível carregar os horários do dia.'));
      })
      .finally(() => {
        if (!cancelled) setIsLoadingSlots(false);
      });
    // Resposta de um dia ou atividade anterior que chegue depois da troca é descartada.
    return () => {
      cancelled = true;
    };
  }, [visible, activityId, date, reloadKey]);

  const selected = slots.find((s) => s.id === selectedId) ?? null;

  // O formulário volta ao estado inicial ao fechar, para abrir sempre limpo.
  const reset = () => {
    setActivities(null);
    setActivityId(null);
    setDate(toIsoDate(new Date()));
    setSelectedId(null);
    setSlots([]);
    setError('');
  };

  const close = () => {
    reset();
    onDismiss();
  };

  const chooseActivity = (id: string) => {
    if (id === activityId) return;
    setActivityId(id);
    setSlots([]);
    setSelectedId(null);
    setError('');
  };

  const handleSubmit = async () => {
    if (!studentId) {
      setError('Aluno não identificado. Entre novamente.');
      return;
    }
    if (!activityId) {
      setError('Escolha a atividade.');
      return;
    }
    if (!selected) {
      setError('Escolha um dos horários liberados.');
      return;
    }
    setIsSaving(true);
    setError('');
    try {
      await api.post('/api/schedulings', {
        studentId,
        activityId,
        scheduledDate: date,
        startTime: selected.startTime,
        durationInMinutes: slotDuration(selected),
      });
      reset();
      onScheduled();
    } catch (err) {
      setError(getErrorMessage(err, 'Não foi possível agendar a aula.'));
      setReloadKey((k) => k + 1);
    } finally {
      setIsSaving(false);
    }
  };

  const noEnrollment = activities !== null && activities.length === 0 && !error;

  return (
    <Portal>
      <Modal visible={visible} onDismiss={isSaving ? undefined : close} contentContainerStyle={styles.sheet}>
        <ScrollView keyboardShouldPersistTaps="handled">
          <View style={styles.handle} />
          <Text style={text.heading}>Agendar aula</Text>

          {activities === null ? (
            <ActivityIndicator color={colors.brand.teal} style={styles.loading} accessibilityLabel="Carregando atividades" />
          ) : noEnrollment ? (
            <InlineAlert tone="info" message={NO_ENROLLMENT_MESSAGE} style={styles.noEnrollment} />
          ) : (
            <>
              <Text style={[text.bodySm, styles.subtitle]}>Escolha a atividade, o dia e um dos horários liberados.</Text>

              <Text style={[text.label, styles.label]}>Atividade</Text>
              <View style={styles.activities} accessibilityRole="radiogroup" accessibilityLabel="Atividade">
                {activities.map((a) => {
                  const active = a.activityId === activityId;
                  return (
                    <Pressable
                      key={a.activityId}
                      onPress={() => chooseActivity(a.activityId)}
                      accessibilityRole="radio"
                      aria-checked={active}
                      accessibilityLabel={`${a.activityName}, ${a.usedThisWeek} de ${a.weeklyFrequency} nesta semana`}
                      style={[styles.activity, active && styles.activityActive]}
                    >
                      <Text style={[styles.activityName, active && styles.textInverse]} numberOfLines={1}>
                        {a.activityName}
                      </Text>
                      <Text style={[text.caption, active && styles.textInverseMuted]}>
                        {a.usedThisWeek} de {a.weeklyFrequency} nesta semana
                      </Text>
                    </Pressable>
                  );
                })}
              </View>

              {activityId && (
                <>
                  <Text style={[text.label, styles.labelTight]}>Dia</Text>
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
                            setSelectedId(null);
                            setError('');
                          }}
                          accessibilityRole="button"
                          aria-selected={active}
                          accessibilityLabel={d.toLocaleDateString('pt-BR', { weekday: 'long', day: 'numeric', month: 'long' })}
                          style={[styles.day, active && styles.dayActive]}
                        >
                          <Text style={[styles.dayWeek, active && styles.textInverse]}>{weekday}</Text>
                          <Text style={[styles.dayNumber, active && styles.textInverse]}>{pad(d.getDate())}</Text>
                        </Pressable>
                      );
                    })}
                  </ScrollView>

                  <Text style={[text.label, styles.labelTight]}>Horário</Text>
                  {isLoadingSlots ? (
                    <ActivityIndicator color={colors.brand.teal} style={styles.loading} accessibilityLabel="Carregando horários" />
                  ) : slots.length === 0 ? (
                    <Text style={[text.bodySm, styles.empty]}>Nenhum horário liberado neste dia. Escolha outra data.</Text>
                  ) : (
                    <View style={styles.slots}>
                      {slots.map((slot) => {
                        const active = slot.id === selectedId;
                        const responsible = professionalLabel(slot.professionalName);
                        return (
                          <Pressable
                            key={slot.id}
                            disabled={!slot.available}
                            onPress={() => {
                              setSelectedId(slot.id);
                              setError('');
                            }}
                            accessibilityRole="radio"
                            aria-checked={active}
                            aria-disabled={!slot.available}
                            accessibilityLabel={`${slotRange(slot)}, ${slot.professionalName ? `com ${responsible}` : responsible}, ${daySlotStatus(slot)}`}
                            style={[styles.slot, active && styles.slotActive, !slot.available && styles.slotDisabled]}
                          >
                            <View style={styles.slotTime}>
                              <Clock size={14} color={colors.text.secondary} strokeWidth={1.75} />
                              <Text style={styles.slotRange}>{slotRange(slot)}</Text>
                            </View>
                            <View style={styles.slotTime}>
                              <UserRound size={12} color={colors.text.secondary} strokeWidth={1.75} />
                              <Text style={[text.caption, styles.slotResponsible]} numberOfLines={2}>
                                {responsible}
                              </Text>
                            </View>
                            <Text style={[text.caption, slot.available && styles.slotFree]}>{daySlotStatus(slot)}</Text>
                          </Pressable>
                        );
                      })}
                    </View>
                  )}
                </>
              )}
            </>
          )}

          {error ? <InlineAlert tone="error" message={error} style={styles.error} /> : null}

          {!noEnrollment && activities !== null && (
            <AppButton title="Agendar" onPress={handleSubmit} loading={isSaving} disabled={!selected} fullWidth size="large" />
          )}
          <AppButton
            title={noEnrollment ? 'Fechar' : 'Cancelar'}
            variant="tertiary"
            onPress={close}
            disabled={isSaving}
            fullWidth
            style={styles.cancel}
          />
        </ScrollView>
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
    maxHeight: '90%',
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
  noEnrollment: {
    marginTop: spacing[4],
    marginBottom: spacing[2],
  },
  label: {
    marginTop: spacing[5],
    marginBottom: spacing[2],
  },
  activities: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: spacing[2],
    marginBottom: spacing[4],
  },
  activity: {
    minWidth: '48%',
    flexGrow: 1,
    minHeight: 56,
    borderRadius: radius.md,
    borderWidth: 1,
    borderColor: colors.border.subtle,
    backgroundColor: colors.surface.raised,
    paddingHorizontal: spacing[3],
    paddingVertical: spacing[2],
    justifyContent: 'center',
    gap: 2,
  },
  activityActive: {
    backgroundColor: colors.brand.ink,
    borderColor: colors.brand.ink,
  },
  activityName: {
    fontFamily: fonts.semibold,
    fontSize: 15,
    color: colors.text.primary,
  },
  textInverse: {
    color: colors.text.inverse,
  },
  textInverseMuted: {
    color: alpha('#FFFFFF', 0.75),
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
  cancel: {
    marginTop: spacing[2],
  },
  labelTight: {
    marginBottom: spacing[2],
  },
  loading: {
    marginVertical: spacing[4],
  },
  empty: {
    marginBottom: spacing[4],
  },
  error: {
    marginBottom: spacing[4],
  },
  slots: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: spacing[2],
    marginBottom: spacing[4],
  },
  slot: {
    width: '48%',
    minHeight: 72,
    borderRadius: radius.md,
    borderWidth: 1,
    borderColor: colors.border.subtle,
    backgroundColor: colors.surface.raised,
    paddingHorizontal: spacing[3],
    paddingVertical: spacing[2],
    justifyContent: 'center',
    gap: 2,
  },
  slotActive: {
    borderColor: colors.brand.teal,
    borderWidth: 2,
    backgroundColor: alpha(colors.brand.mint, 0.4),
  },
  slotDisabled: {
    opacity: 0.55,
  },
  slotTime: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing[1],
  },
  slotRange: {
    fontFamily: fonts.semibold,
    fontSize: 15,
    color: colors.text.primary,
    fontVariant: ['tabular-nums'],
  },
  slotFree: {
    color: colors.state.success,
  },
  slotResponsible: {
    flexShrink: 1,
  },
});
