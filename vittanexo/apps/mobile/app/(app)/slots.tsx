import React, { useCallback, useEffect, useRef, useState } from 'react';
import { Pressable, RefreshControl, ScrollView, StyleSheet, Text, View } from 'react-native';
import { Modal, Portal } from 'react-native-paper';
import { CalendarClock, Clock, Pencil, Plus, Trash2, UserRound, Users } from 'lucide-react-native';
import {
  api,
  Activity,
  AvailableSlot,
  AvailableSlotGrid,
  Professional,
  SaveAvailableSlotRequest,
  getErrorMessage,
} from '../../src/services/api';
import { AppButton, AppCard, AppInput, Badge, ConfirmDialog, ErrorMessage, InlineAlert, Loading } from '../../src/components';
import { colors, fonts, radius, spacing, text } from '../../src/theme';
import { formatTime } from '../../src/lib/format';
import {
  WEEKDAYS,
  addMinutes,
  deleteWarnings,
  editWarnings,
  professionalChangeWarning,
  professionalLabel,
  slotRange,
  suggestedTimes,
  weekdayLabel,
} from '../../src/lib/slots';

interface SlotForm {
  dayOfWeek: number;
  startTime: string;
  endTime: string;
  capacity: string;
  /** Responsável próprio; null usa o padrão da atividade. */
  professionalId: string | null;
}

interface PendingDelete {
  title: string;
  warnings: string[];
  slot: AvailableSlot;
}

const TIME = /^([01]\d|2[0-3]):([0-5]\d)$/;

// Aceita "1730" ou "17:30" e mostra sempre HH:MM.
const maskTime = (value: string) => {
  const digits = value.replace(/\D/g, '').slice(0, 4);
  return digits.length > 2 ? `${digits.slice(0, 2)}:${digits.slice(2)}` : digits;
};

const newForm = (dayOfWeek: number, durationMinutes: number): SlotForm => {
  const { start, end } = suggestedTimes(new Date(), durationMinutes);
  return { dayOfWeek, startTime: start, endTime: end, capacity: '', professionalId: null };
};

const pessoas = (n: number) => (n === 1 ? '1 pessoa' : `${n} pessoas`);
const shortDay = (label: string) => label.slice(0, 3);

/**
 * Grade semanal de horários liberados, uma atividade por vez (somente Cliente).
 * O cadastro das atividades e dos profissionais fica no portal.
 */
export default function SlotsScreen() {
  const [activities, setActivities] = useState<Activity[]>([]);
  const [professionals, setProfessionals] = useState<Professional[]>([]);
  const [activityId, setActivityId] = useState<string | null>(null);
  const [grid, setGrid] = useState<AvailableSlotGrid | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [isRefreshing, setIsRefreshing] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');

  const [editing, setEditing] = useState<AvailableSlot | null>(null);
  const [showForm, setShowForm] = useState(false);
  const [form, setForm] = useState<SlotForm>(newForm(1, 60));
  const [endTouched, setEndTouched] = useState(false);
  const [formError, setFormError] = useState('');
  const [formWarnings, setFormWarnings] = useState<string[]>([]);
  const [isSaving, setIsSaving] = useState(false);

  const [pending, setPending] = useState<PendingDelete | null>(null);
  const [isConfirming, setIsConfirming] = useState(false);

  // Atividade escolhida agora: descarta a resposta de uma grade pedida antes da troca de atividade.
  const currentActivity = useRef<string | null>(null);

  const fetchBase = useCallback(async () => {
    try {
      const [activitiesResponse, professionalsResponse] = await Promise.all([
        api.get<Activity[]>('/api/activities', { params: { active: true } }),
        api.get<Professional[]>('/api/professionals', { params: { active: true } }),
      ]);
      const list = activitiesResponse.data;
      setActivities(list);
      setProfessionals(professionalsResponse.data);
      // Mantém a atividade escolhida enquanto ela continuar ativa; senão, a primeira da lista.
      setActivityId((current) => (current && list.some((a) => a.id === current) ? current : (list[0]?.id ?? null)));
      setError('');
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao carregar as atividades'));
    } finally {
      setIsLoading(false);
      setIsRefreshing(false);
    }
  }, []);

  const fetchGrid = useCallback(async (id: string) => {
    try {
      const response = await api.get<AvailableSlotGrid>('/api/availableslots', { params: { activityId: id } });
      if (currentActivity.current === id) setGrid(response.data);
    } catch (err) {
      if (currentActivity.current === id) setError(getErrorMessage(err, 'Erro ao carregar os horários'));
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga inicial: o estado só muda depois do await, com a resposta
    fetchBase();
  }, [fetchBase]);

  useEffect(() => {
    currentActivity.current = activityId;
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga da grade ao trocar de atividade: o estado só muda depois do await
    if (activityId) fetchGrid(activityId);
  }, [activityId, fetchGrid]);

  const retry = () => {
    setError('');
    setIsLoading(true);
    fetchBase();
    if (activityId) fetchGrid(activityId);
  };

  const onRefresh = () => {
    setIsRefreshing(true);
    fetchBase();
    if (activityId) fetchGrid(activityId);
  };

  const selectActivity = (id: string) => {
    if (id === activityId) return;
    setNotice('');
    setActivityId(id);
  };

  // A grade só aparece quando a resposta é da atividade escolhida.
  const activeGrid = grid && grid.activity.id === activityId ? grid : null;
  const activity = activeGrid?.activity ?? activities.find((a) => a.id === activityId) ?? null;
  const slots = activeGrid?.slots ?? [];
  const overCapacity = slots.filter((s) => s.overCapacityDays > 0);
  const defaultCapacity = activity?.defaultCapacity ?? 1;
  const defaultDuration = activity?.defaultDurationMinutes ?? 60;

  const professionalName = (id: string | null) =>
    id === null ? (activity?.defaultProfessionalName ?? null) : (professionals.find((p) => p.id === id)?.name ?? null);

  // ---------- Formulário ----------

  const openNew = (dayOfWeek = 1) => {
    setEditing(null);
    setForm(newForm(dayOfWeek, defaultDuration));
    setEndTouched(false);
    setFormError('');
    setFormWarnings([]);
    setShowForm(true);
  };

  const openEdit = (slot: AvailableSlot) => {
    setEditing(slot);
    setForm({
      dayOfWeek: slot.dayOfWeek,
      startTime: formatTime(slot.startTime),
      endTime: formatTime(slot.endTime),
      capacity: slot.capacity === null ? '' : String(slot.capacity),
      professionalId: slot.professionalId,
    });
    setEndTouched(true);
    setFormError('');
    setFormWarnings([]);
    setShowForm(true);
  };

  const closeForm = () => {
    setShowForm(false);
    setEditing(null);
  };

  // Qualquer mudança exige rever os avisos de novo.
  const update = (patch: Partial<SlotForm>) => {
    setForm((f) => ({ ...f, ...patch }));
    setFormError('');
    setFormWarnings([]);
  };

  // O fim acompanha o início (+ duração padrão da atividade) até o Cliente mexer nele.
  const onStartChange = (value: string) => {
    const start = maskTime(value);
    update({ startTime: start, ...(!endTouched && TIME.test(start) ? { endTime: addMinutes(start, defaultDuration) } : {}) });
  };

  const saveSlot = async (request: SaveAvailableSlotRequest) => {
    setIsSaving(true);
    try {
      if (editing) {
        await api.put(`/api/availableslots/${editing.id}`, request);
        setNotice('Horário atualizado.');
      } else {
        await api.post('/api/availableslots', request);
        setNotice('Horário liberado.');
      }
      closeForm();
      fetchGrid(request.activityId);
    } catch (err) {
      setFormError(getErrorMessage(err, 'Não foi possível salvar o horário.'));
    } finally {
      setIsSaving(false);
    }
  };

  const handleSubmit = async () => {
    if (!activity) return;
    if (!TIME.test(form.startTime) || !TIME.test(form.endTime)) {
      setFormError('Informe o início e o fim no formato HH:MM, por exemplo 18:00.');
      return;
    }
    if (form.endTime <= form.startTime) {
      setFormError('O fim precisa ser depois do início.');
      return;
    }
    const capacity = form.capacity.trim() === '' ? null : Number(form.capacity);
    if (capacity !== null && (!Number.isInteger(capacity) || capacity < 1)) {
      setFormError('A lotação precisa ser um número inteiro a partir de 1, ou ficar vazia para usar a padrão.');
      return;
    }
    const request: SaveAvailableSlotRequest = {
      // A atividade do horário não muda na edição.
      activityId: editing ? editing.activityId : activity.id,
      dayOfWeek: form.dayOfWeek,
      startTime: `${form.startTime}:00`,
      endTime: `${form.endTime}:00`,
      capacity,
      professionalId: form.professionalId,
    };

    // Avisos já mostrados: o segundo toque ("Confirmar e salvar") salva.
    if (formWarnings.length > 0 || !editing) {
      saveSlot(request);
      return;
    }

    const warnings = editWarnings(
      editing,
      { dayOfWeek: form.dayOfWeek, startTime: form.startTime, endTime: form.endTime, capacity },
      defaultCapacity,
    );
    if (form.professionalId !== editing.professionalId) {
      setIsSaving(true);
      try {
        const preview = await api.get<{ affectedBookings: number }>(`/api/availableslots/${editing.id}/professional-change-preview`, {
          params: form.professionalId ? { professionalId: form.professionalId } : {},
        });
        warnings.push(...professionalChangeWarning(preview.data.affectedBookings, professionalName(form.professionalId)));
      } catch (err) {
        setFormError(getErrorMessage(err, 'Não foi possível conferir as aulas marcadas deste horário.'));
        return;
      } finally {
        setIsSaving(false);
      }
    }
    if (warnings.length > 0) {
      setFormWarnings(warnings);
      return;
    }
    saveSlot(request);
  };

  // ---------- Remover ----------

  const askDelete = (slot: AvailableSlot) => {
    const warnings = deleteWarnings(slot);
    setPending({
      title: `Remover ${weekdayLabel(slot.dayOfWeek).toLowerCase()}, ${slotRange(slot)}?`,
      warnings: warnings.length > 0 ? warnings : ['O horário deixa de aparecer para os alunos agendarem.'],
      slot,
    });
  };

  const confirmDelete = async () => {
    if (!pending) return;
    setIsConfirming(true);
    try {
      await api.delete(`/api/availableslots/${pending.slot.id}`);
      setNotice('Horário removido da grade.');
      fetchGrid(pending.slot.activityId);
    } catch (err) {
      setNotice(getErrorMessage(err, 'Não foi possível remover o horário.'));
    } finally {
      setIsConfirming(false);
      setPending(null);
    }
  };

  if (isLoading) {
    return <Loading message="Carregando horários..." style={styles.fill} />;
  }

  if (error) {
    return <ErrorMessage message={error} onRetry={retry} />;
  }

  const refresh = (
    <RefreshControl refreshing={isRefreshing} onRefresh={onRefresh} tintColor={colors.brand.teal} colors={[colors.brand.teal]} />
  );

  if (activities.length === 0) {
    return (
      <ScrollView style={styles.container} contentContainerStyle={styles.content} refreshControl={refresh}>
        <InlineAlert
          tone="info"
          title="Nenhuma atividade ativa"
          message="Cadastre uma atividade no portal para montar a grade."
        />
      </ScrollView>
    );
  }

  const responsibleOptions: { id: string | null; label: string }[] = [
    { id: null, label: `Padrão da atividade (${professionalLabel(activity?.defaultProfessionalName)})` },
    ...professionals.map((p) => ({ id: p.id, label: p.name })),
  ];

  return (
    <>
      <ScrollView style={styles.container} contentContainerStyle={styles.content} refreshControl={refresh}>
        <Text style={text.bodySm}>Grade semanal de cada atividade, que vale para todas as semanas. O aluno só agenda nos horários liberados aqui.</Text>

        <ScrollView
          horizontal
          showsHorizontalScrollIndicator={false}
          contentContainerStyle={styles.chips}
          accessibilityRole="tablist"
          accessibilityLabel="Atividade"
        >
          {activities.map((a) => {
            const active = a.id === activityId;
            return (
              <Pressable
                key={a.id}
                onPress={() => selectActivity(a.id)}
                accessibilityRole="tab"
                aria-selected={active}
                accessibilityLabel={a.name}
                style={[styles.chip, active && styles.chipActive]}
              >
                <Text style={[styles.chipText, active && styles.chipTextActive]} numberOfLines={1}>
                  {a.name}
                </Text>
              </Pressable>
            );
          })}
        </ScrollView>

        {activity && (
          <AppCard>
            <Text style={text.heading}>{activity.name}</Text>
            <View style={styles.defaults}>
              <Text style={text.bodySm}>Duração padrão: {activity.defaultDurationMinutes} min</Text>
              <Text style={text.bodySm}>Lotação padrão: {pessoas(activity.defaultCapacity)}</Text>
              <Text style={text.bodySm}>Responsável padrão: {professionalLabel(activity.defaultProfessionalName)}</Text>
            </View>
            <Text style={[text.caption, styles.defaultsNote]}>Altere os padrões da atividade no portal.</Text>
          </AppCard>
        )}

        <AppButton title="Novo horário" icon={Plus} onPress={() => openNew()} disabled={!activeGrid} fullWidth />

        {notice ? <InlineAlert tone="success" message={notice} /> : null}

        {!activeGrid ? (
          <Loading message="Carregando horários..." />
        ) : (
          <>
            {overCapacity.length > 0 && (
              <InlineAlert
                tone="warning"
                title="Horários acima da lotação"
                message={`${overCapacity.map((s) => `${weekdayLabel(s.dayOfWeek)} ${slotRange(s)}`).join(', ')} ${
                  overCapacity.length === 1 ? 'tem' : 'têm'
                } dia com mais alunos marcados que a lotação. Os agendamentos continuam; novos ficam bloqueados até abrir vaga.`}
              />
            )}

            {slots.length === 0 && (
              <InlineAlert
                tone="info"
                title="Nenhum horário liberado"
                message="Enquanto a grade desta atividade estiver vazia, os alunos não conseguem agendar nela."
              />
            )}

            {WEEKDAYS.map((day) => {
              const daySlots = slots.filter((s) => s.dayOfWeek === day.value);
              return (
                <AppCard key={day.value} padded={false}>
                  <View style={styles.dayHeader}>
                    <Text style={text.heading}>{day.label}</Text>
                    <AppButton title="Adicionar" icon={Plus} variant="tertiary" size="small" onPress={() => openNew(day.value)} />
                  </View>
                  {daySlots.length === 0 ? (
                    <Text style={[text.bodySm, styles.dayEmpty]}>Nenhum horário liberado.</Text>
                  ) : (
                    daySlots.map((slot) => (
                      <View key={slot.id} style={styles.slotRow}>
                        <View style={styles.slotInfo}>
                          <View style={styles.slotTitle}>
                            <Clock size={16} color={colors.text.secondary} strokeWidth={1.75} />
                            <Text style={styles.slotRange}>{slotRange(slot)}</Text>
                            {slot.overCapacityDays > 0 && <Badge label="Acima da lotação" tone="warning" />}
                          </View>
                          <Text style={text.caption}>
                            {slot.capacity === null ? `Padrão · até ${pessoas(slot.effectiveCapacity)}` : `Até ${pessoas(slot.effectiveCapacity)}`}
                            {slot.futureBookings > 0 && ` · ${slot.futureBookings} ${slot.futureBookings === 1 ? 'aula marcada' : 'aulas marcadas'}`}
                          </Text>
                          <Text style={text.caption}>
                            Responsável: {professionalLabel(slot.professionalName)}
                            {slot.professionalId === null && slot.professionalName ? ' (padrão)' : ''}
                          </Text>
                        </View>
                        <View style={styles.slotActions}>
                          <Pressable
                            onPress={() => openEdit(slot)}
                            accessibilityRole="button"
                            accessibilityLabel={`Editar ${day.label} ${slotRange(slot)}`}
                            hitSlop={8}
                            style={styles.iconButton}
                          >
                            <Pencil size={18} color={colors.text.link} strokeWidth={1.75} />
                          </Pressable>
                          <Pressable
                            onPress={() => askDelete(slot)}
                            accessibilityRole="button"
                            accessibilityLabel={`Remover ${day.label} ${slotRange(slot)}`}
                            hitSlop={8}
                            style={styles.iconButton}
                          >
                            <Trash2 size={18} color={colors.state.error} strokeWidth={1.75} />
                          </Pressable>
                        </View>
                      </View>
                    ))
                  )}
                </AppCard>
              );
            })}
          </>
        )}
      </ScrollView>

      <Portal>
        <Modal visible={showForm} onDismiss={isSaving ? undefined : closeForm} contentContainerStyle={styles.sheet}>
          <ScrollView keyboardShouldPersistTaps="handled">
            <Text style={text.heading}>{editing ? 'Editar horário' : 'Novo horário'}</Text>
            <Text style={[text.bodySm, styles.subtitle]}>
              {activity ? `${activity.name} · ` : ''}O horário se repete toda semana, no dia escolhido.
            </Text>

            <Text style={[text.label, styles.label]}>Dia da semana</Text>
            <View style={styles.days}>
              {WEEKDAYS.map((d) => {
                const active = d.value === form.dayOfWeek;
                return (
                  <Pressable
                    key={d.value}
                    onPress={() => update({ dayOfWeek: d.value })}
                    accessibilityRole="radio"
                    aria-checked={active}
                    accessibilityLabel={d.label}
                    style={[styles.day, active && styles.dayActive]}
                  >
                    <Text style={[styles.dayText, active && styles.dayTextActive]}>{shortDay(d.label)}</Text>
                  </Pressable>
                );
              })}
            </View>

            <View style={styles.times}>
              <View style={styles.flex}>
                <AppInput label="Início" value={form.startTime} onChangeText={onStartChange} icon={CalendarClock} keyboardType="number-pad" maxLength={5} />
              </View>
              <View style={styles.flex}>
                <AppInput
                  label="Fim"
                  value={form.endTime}
                  onChangeText={(v) => {
                    setEndTouched(true);
                    update({ endTime: maskTime(v) });
                  }}
                  keyboardType="number-pad"
                  maxLength={5}
                />
              </View>
            </View>

            <AppInput
              label="Lotação do horário (opcional)"
              value={form.capacity}
              onChangeText={(v) => update({ capacity: v.replace(/\D/g, '').slice(0, 3) })}
              icon={Users}
              keyboardType="number-pad"
              maxLength={3}
              placeholder={`Padrão: ${defaultCapacity}`}
              hint={`Deixe vazio para usar a lotação padrão da atividade (${pessoas(defaultCapacity)}).`}
            />

            <Text style={[text.label, styles.labelTight]}>Responsável</Text>
            <View style={styles.options} accessibilityRole="radiogroup" accessibilityLabel="Responsável">
              {responsibleOptions.map((option) => {
                const active = option.id === form.professionalId;
                return (
                  <Pressable
                    key={option.id ?? 'default'}
                    onPress={() => update({ professionalId: option.id })}
                    accessibilityRole="radio"
                    aria-checked={active}
                    accessibilityLabel={option.label}
                    style={[styles.option, active && styles.optionActive]}
                  >
                    <UserRound size={16} color={active ? colors.text.inverse : colors.text.secondary} strokeWidth={1.75} />
                    <Text style={[styles.optionText, active && styles.dayTextActive]}>{option.label}</Text>
                  </Pressable>
                );
              })}
            </View>

            {formWarnings.length > 0 ? (
              <InlineAlert
                tone="warning"
                title="Este horário já tem aulas marcadas"
                message={`${formWarnings.join(' ')} Toque em “Confirmar e salvar” para continuar.`}
                style={styles.alert}
              />
            ) : null}
            {formError ? <InlineAlert tone="error" message={formError} style={styles.alert} /> : null}

            <AppButton
              title={formWarnings.length > 0 ? 'Confirmar e salvar' : editing ? 'Salvar' : 'Liberar horário'}
              onPress={handleSubmit}
              loading={isSaving}
              fullWidth
              size="large"
            />
            <AppButton title="Cancelar" variant="tertiary" onPress={closeForm} disabled={isSaving} fullWidth style={styles.cancel} />
          </ScrollView>
        </Modal>
      </Portal>

      <ConfirmDialog
        visible={pending !== null}
        title={pending?.title ?? ''}
        message={pending?.warnings.join(' ')}
        confirmLabel="Remover"
        tone="danger"
        loading={isConfirming}
        onConfirm={confirmDelete}
        onCancel={() => setPending(null)}
      />
    </>
  );
}

const styles = StyleSheet.create({
  fill: {
    flex: 1,
    backgroundColor: colors.surface.default,
  },
  container: {
    flex: 1,
    backgroundColor: colors.surface.default,
  },
  content: {
    padding: spacing[4],
    gap: spacing[3],
    paddingBottom: spacing[8],
  },
  chips: {
    gap: spacing[2],
    paddingVertical: spacing[1],
  },
  chip: {
    minHeight: 40,
    maxWidth: 220,
    paddingHorizontal: spacing[4],
    borderRadius: radius.pill,
    borderWidth: 1,
    borderColor: colors.border.subtle,
    backgroundColor: colors.surface.raised,
    alignItems: 'center',
    justifyContent: 'center',
  },
  chipActive: {
    backgroundColor: colors.brand.ink,
    borderColor: colors.brand.ink,
  },
  chipText: {
    fontFamily: fonts.medium,
    fontSize: 14,
    color: colors.text.primary,
  },
  chipTextActive: {
    color: colors.text.inverse,
  },
  defaults: {
    marginTop: spacing[2],
    gap: 2,
  },
  defaultsNote: {
    marginTop: spacing[2],
  },
  dayHeader: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    paddingLeft: spacing[4],
    paddingRight: spacing[2],
    paddingVertical: spacing[2],
    borderBottomWidth: 1,
    borderBottomColor: colors.border.subtle,
  },
  dayEmpty: {
    paddingHorizontal: spacing[4],
    paddingVertical: spacing[3],
  },
  slotRow: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing[2],
    paddingHorizontal: spacing[4],
    paddingVertical: spacing[3],
    borderBottomWidth: 1,
    borderBottomColor: colors.border.subtle,
  },
  slotInfo: {
    flex: 1,
    gap: 2,
  },
  slotTitle: {
    flexDirection: 'row',
    alignItems: 'center',
    flexWrap: 'wrap',
    gap: spacing[2],
  },
  slotRange: {
    fontFamily: fonts.semibold,
    fontSize: 16,
    color: colors.text.primary,
    fontVariant: ['tabular-nums'],
  },
  slotActions: {
    flexDirection: 'row',
    gap: spacing[1],
  },
  iconButton: {
    width: 44,
    height: 44,
    borderRadius: radius.md,
    alignItems: 'center',
    justifyContent: 'center',
  },
  sheet: {
    backgroundColor: colors.surface.raised,
    padding: spacing[6],
    margin: spacing[4],
    borderRadius: radius.lg,
    maxHeight: '90%',
  },
  subtitle: {
    marginTop: spacing[1],
  },
  label: {
    marginTop: spacing[5],
    marginBottom: spacing[2],
  },
  labelTight: {
    marginBottom: spacing[2],
  },
  days: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: spacing[2],
    marginBottom: spacing[4],
  },
  day: {
    minWidth: 52,
    height: 44,
    paddingHorizontal: spacing[3],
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
  dayText: {
    fontFamily: fonts.medium,
    fontSize: 14,
    color: colors.text.primary,
  },
  dayTextActive: {
    color: colors.text.inverse,
  },
  options: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: spacing[2],
    marginBottom: spacing[4],
  },
  option: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing[2],
    minHeight: 44,
    // Nomes longos quebram a linha dentro da folha em vez de passar da borda.
    maxWidth: '100%',
    paddingHorizontal: spacing[3],
    paddingVertical: spacing[2],
    borderRadius: radius.md,
    borderWidth: 1,
    borderColor: colors.border.subtle,
    backgroundColor: colors.surface.raised,
  },
  optionActive: {
    backgroundColor: colors.brand.ink,
    borderColor: colors.brand.ink,
  },
  optionText: {
    fontFamily: fonts.medium,
    fontSize: 14,
    color: colors.text.primary,
    flexShrink: 1,
  },
  times: {
    flexDirection: 'row',
    gap: spacing[3],
  },
  flex: {
    flex: 1,
  },
  alert: {
    marginBottom: spacing[4],
  },
  cancel: {
    marginTop: spacing[2],
  },
});
