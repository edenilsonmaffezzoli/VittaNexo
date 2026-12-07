import React, { useCallback, useEffect, useState } from 'react';
import { Pressable, RefreshControl, ScrollView, StyleSheet, Text, View } from 'react-native';
import { Modal, Portal } from 'react-native-paper';
import { CalendarClock, Clock, Pencil, Plus, Trash2, Users } from 'lucide-react-native';
import { api, AvailableSlot, AvailableSlotGrid, SaveAvailableSlotRequest, getErrorMessage } from '../../src/services/api';
import { AppButton, AppCard, AppInput, Badge, ConfirmDialog, ErrorMessage, InlineAlert, Loading } from '../../src/components';
import { colors, fonts, radius, spacing, text } from '../../src/theme';
import { formatTime } from '../../src/lib/format';
import {
  WEEKDAYS,
  addMinutes,
  defaultCapacityWarnings,
  deleteWarnings,
  editWarnings,
  slotRange,
  suggestedTimes,
  weekdayLabel,
} from '../../src/lib/slots';

interface SlotForm {
  dayOfWeek: number;
  startTime: string;
  endTime: string;
  capacity: string;
}

type Pending =
  | { kind: 'delete'; title: string; warnings: string[]; slot: AvailableSlot }
  | { kind: 'default'; title: string; warnings: string[]; value: number };

const TIME = /^([01]\d|2[0-3]):([0-5]\d)$/;

// Aceita "1730" ou "17:30" e mostra sempre HH:MM.
const maskTime = (value: string) => {
  const digits = value.replace(/\D/g, '').slice(0, 4);
  return digits.length > 2 ? `${digits.slice(0, 2)}:${digits.slice(2)}` : digits;
};

const newForm = (dayOfWeek = 1): SlotForm => {
  const { start, end } = suggestedTimes();
  return { dayOfWeek, startTime: start, endTime: end, capacity: '' };
};

const pessoas = (n: number) => (n === 1 ? '1 pessoa' : `${n} pessoas`);
const shortDay = (label: string) => label.slice(0, 3);

/** Grade semanal de horários liberados e lotação (somente administrador). */
export default function SlotsScreen() {
  const [grid, setGrid] = useState<AvailableSlotGrid | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [isRefreshing, setIsRefreshing] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');

  const [defaultInput, setDefaultInput] = useState('');
  const [isSavingDefault, setIsSavingDefault] = useState(false);

  const [editing, setEditing] = useState<AvailableSlot | null>(null);
  const [showForm, setShowForm] = useState(false);
  const [form, setForm] = useState<SlotForm>(newForm());
  const [endTouched, setEndTouched] = useState(false);
  const [formError, setFormError] = useState('');
  const [formWarnings, setFormWarnings] = useState<string[]>([]);
  const [isSaving, setIsSaving] = useState(false);

  const [pending, setPending] = useState<Pending | null>(null);
  const [isConfirming, setIsConfirming] = useState(false);

  const fetchGrid = useCallback(async () => {
    try {
      const response = await api.get<AvailableSlotGrid>('/api/availableslots');
      setGrid(response.data);
      setDefaultInput(String(response.data.defaultCapacity));
      setError('');
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao carregar os horários'));
    } finally {
      setIsLoading(false);
      setIsRefreshing(false);
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga inicial: o estado só muda depois do await, com a resposta
    fetchGrid();
  }, [fetchGrid]);

  const retry = () => {
    setError('');
    fetchGrid();
  };

  const onRefresh = () => {
    setIsRefreshing(true);
    fetchGrid();
  };

  const defaultCapacity = grid?.defaultCapacity ?? 1;
  const slots = grid?.slots ?? [];
  const overCapacity = slots.filter((s) => s.overCapacityDays > 0);

  // ---------- Formulário ----------

  const openNew = (dayOfWeek = 1) => {
    setEditing(null);
    setForm(newForm(dayOfWeek));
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

  // O fim acompanha o início (+60 min) até o administrador mexer nele.
  const onStartChange = (value: string) => {
    const start = maskTime(value);
    update({ startTime: start, ...(!endTouched && TIME.test(start) ? { endTime: addMinutes(start, 60) } : {}) });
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
      fetchGrid();
    } catch (err) {
      setFormError(getErrorMessage(err, 'Não foi possível salvar o horário.'));
    } finally {
      setIsSaving(false);
    }
  };

  const handleSubmit = () => {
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
      dayOfWeek: form.dayOfWeek,
      startTime: `${form.startTime}:00`,
      endTime: `${form.endTime}:00`,
      capacity,
    };
    const warnings = editing
      ? editWarnings(editing, { dayOfWeek: form.dayOfWeek, startTime: form.startTime, endTime: form.endTime, capacity }, defaultCapacity)
      : [];
    if (warnings.length > 0 && formWarnings.length === 0) {
      setFormWarnings(warnings);
      return;
    }
    saveSlot(request);
  };

  // ---------- Lotação padrão ----------

  const saveDefault = async (value: number) => {
    setIsSavingDefault(true);
    try {
      await api.put('/api/availableslots/default-capacity', { defaultCapacity: value });
      setNotice('Lotação padrão atualizada.');
      fetchGrid();
    } catch (err) {
      setNotice('');
      setError(getErrorMessage(err, 'Não foi possível salvar a lotação padrão.'));
    } finally {
      setIsSavingDefault(false);
    }
  };

  const handleDefaultSubmit = () => {
    const value = Number(defaultInput);
    if (!Number.isInteger(value) || value < 1) {
      setNotice('A lotação padrão precisa ser um número inteiro a partir de 1.');
      return;
    }
    const warnings = defaultCapacityWarnings(slots, value);
    if (warnings.length > 0) {
      setPending({ kind: 'default', title: 'Mudar a lotação padrão?', warnings, value });
      return;
    }
    saveDefault(value);
  };

  // ---------- Remover ----------

  const askDelete = (slot: AvailableSlot) => {
    const warnings = deleteWarnings(slot);
    setPending({
      kind: 'delete',
      title: `Remover ${weekdayLabel(slot.dayOfWeek).toLowerCase()}, ${slotRange(slot)}?`,
      warnings: warnings.length > 0 ? warnings : ['O horário deixa de aparecer para os alunos agendarem.'],
      slot,
    });
  };

  const confirmPending = async () => {
    if (!pending) return;
    setIsConfirming(true);
    try {
      if (pending.kind === 'delete') {
        await api.delete(`/api/availableslots/${pending.slot.id}`);
        setNotice('Horário removido da grade.');
        fetchGrid();
      }
      if (pending.kind === 'default') await saveDefault(pending.value);
    } catch (err) {
      setNotice(getErrorMessage(err, 'Não foi possível concluir a ação.'));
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

  return (
    <>
      <ScrollView
        style={styles.container}
        contentContainerStyle={styles.content}
        refreshControl={<RefreshControl refreshing={isRefreshing} onRefresh={onRefresh} tintColor={colors.brand.teal} colors={[colors.brand.teal]} />}
      >
        <Text style={text.bodySm}>Grade semanal que vale para todas as semanas. O aluno só agenda nos horários liberados aqui.</Text>

        <AppButton title="Novo horário" icon={Plus} onPress={() => openNew()} fullWidth />

        {notice ? <InlineAlert tone="success" message={notice} /> : null}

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
          <InlineAlert tone="info" title="Nenhum horário liberado" message="Enquanto a grade estiver vazia, os alunos não conseguem agendar aulas." />
        )}

        <AppCard>
          <AppInput
            label="Lotação padrão (pessoas)"
            value={defaultInput}
            onChangeText={(v) => setDefaultInput(v.replace(/\D/g, '').slice(0, 3))}
            icon={Users}
            keyboardType="number-pad"
            maxLength={3}
            hint="Vale para os horários sem lotação própria; a lotação do horário tem prioridade."
          />
          <AppButton
            title="Salvar lotação padrão"
            variant="secondary"
            onPress={handleDefaultSubmit}
            loading={isSavingDefault}
            disabled={defaultInput === String(defaultCapacity)}
            fullWidth
          />
        </AppCard>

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
      </ScrollView>

      <Portal>
        <Modal visible={showForm} onDismiss={isSaving ? undefined : closeForm} contentContainerStyle={styles.sheet}>
          <ScrollView keyboardShouldPersistTaps="handled">
            <Text style={text.heading}>{editing ? 'Editar horário' : 'Novo horário'}</Text>
            <Text style={[text.bodySm, styles.subtitle]}>O horário se repete toda semana, no dia escolhido.</Text>

            <Text style={[text.label, styles.label]}>Dia da semana</Text>
            <View style={styles.days}>
              {WEEKDAYS.map((d) => {
                const active = d.value === form.dayOfWeek;
                return (
                  <Pressable
                    key={d.value}
                    onPress={() => update({ dayOfWeek: d.value })}
                    accessibilityRole="radio"
                    accessibilityState={{ selected: active }}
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
              hint={`Deixe vazio para usar a lotação padrão (${pessoas(defaultCapacity)}).`}
            />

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
        confirmLabel={pending?.kind === 'delete' ? 'Remover' : 'Confirmar'}
        tone={pending?.kind === 'delete' ? 'danger' : 'default'}
        loading={isConfirming}
        onConfirm={confirmPending}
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
