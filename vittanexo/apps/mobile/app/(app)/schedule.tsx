import React, { useCallback, useEffect, useState } from 'react';
import { Alert, Pressable, RefreshControl, ScrollView, StyleSheet, Text, View } from 'react-native';
import { FAB, Modal, Portal } from 'react-native-paper';
import { useLocalSearchParams, useRouter } from 'expo-router';
import { CalendarDays, ChevronRight, History, Plus, Repeat } from 'lucide-react-native';
import { useAuth } from '../../src/contexts/AuthContext';
import { api, Scheduling, getErrorMessage } from '../../src/services/api';
import { AppButton, AppCard, Badge, EmptyState, ErrorMessage, InlineAlert, Loading, ScheduleClassSheet } from '../../src/components';
import { CANCEL_BUTTON_HEIGHT, cancelAccessibilityLabel, isCancellable, useCancelScheduling } from '../../src/hooks/useCancelScheduling';
import { alpha, colors, fonts, radius, shadow, spacing, text } from '../../src/theme';
import { dateParts, formatDateLong, formatTime, schedulingStatus, toIsoDate } from '../../src/lib/format';
import { activityLine, professionalLabel } from '../../src/lib/slots';

type TabType = 'upcoming' | 'past';

export default function ScheduleScreen() {
  const router = useRouter();
  const { user } = useAuth();
  // O Cliente (estúdio) vê a agenda de todos os alunos; o Aluno, só a dele.
  const isClient = user?.role === 'Client';
  // Só o Aluno agenda pelo App: o agendamento usa o aluno da sessão.
  const canSelfSchedule = !isClient;
  // Cancelamento em um toque direto na lista: só para o Aluno.
  const isStudent = user?.role === 'Student';

  const [activeTab, setActiveTab] = useState<TabType>('upcoming');
  const [schedulings, setSchedulings] = useState<Scheduling[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [isRefreshing, setIsRefreshing] = useState(false);
  const [error, setError] = useState('');
  const [selectedScheduling, setSelectedScheduling] = useState<Scheduling | null>(null);
  const [showModal, setShowModal] = useState(false);
  const [isProcessing, setIsProcessing] = useState(false);
  const { agendar } = useLocalSearchParams<{ agendar?: string }>();
  const [manualOpen, setManualOpen] = useState(false);
  // Aberto pelo botão da tela ou pelo link do Início (?agendar=1).
  const showSchedule = manualOpen || agendar === '1';

  const closeSchedule = () => {
    setManualOpen(false);
    if (agendar) router.setParams({ agendar: undefined });
  };

  const handleScheduled = () => {
    closeSchedule();
    setActiveTab('upcoming');
    fetchSchedulings();
    Alert.alert('Aula agendada', 'Sua aula foi agendada.');
  };

  const fetchSchedulings = useCallback(async () => {
    try {
      const today = toIsoDate();

      const endpoint = isClient ? '/api/schedulings' : '/api/schedulings/my';

      const params = activeTab === 'upcoming' ? { startDate: today } : {};

      const response = await api.get(endpoint, { params });
      setSchedulings(response.data);
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao carregar agendamentos'));
    } finally {
      setIsLoading(false);
      setIsRefreshing(false);
    }
  }, [activeTab, isClient]);

  useEffect(() => {
    fetchSchedulings();
  }, [fetchSchedulings]);

  const { cancel: quickCancel, cancellingId, feedback, clearFeedback } = useCancelScheduling(fetchSchedulings);

  const changeTab = (tab: TabType) => {
    clearFeedback();
    setActiveTab(tab);
  };

  const retry = () => {
    setError('');
    fetchSchedulings();
  };

  const onRefresh = () => {
    setIsRefreshing(true);
    fetchSchedulings();
  };

  const handleCancel = async () => {
    if (!selectedScheduling) return;

    setIsProcessing(true);
    try {
      await api.post('/api/schedulings/cancel', {
        schedulingId: selectedScheduling.id,
        reason: 'Cancelado pelo usuário',
      });
      setShowModal(false);
      setSelectedScheduling(null);
      fetchSchedulings();
    } catch (err) {
      Alert.alert('Não foi possível cancelar', getErrorMessage(err, 'Erro ao cancelar'));
    } finally {
      setIsProcessing(false);
    }
  };

  if (isLoading) {
    return <Loading message="Carregando agenda..." style={styles.fill} />;
  }

  if (error) {
    return <ErrorMessage message={error} onRetry={retry} />;
  }

  const filteredSchedulings =
    activeTab === 'upcoming' ? schedulings.filter((s) => s.status === 'Scheduled') : schedulings.filter((s) => s.status !== 'Scheduled');

  return (
    <View style={styles.container}>
      {/* Controle segmentado */}
      <View style={styles.segmentWrap}>
        <View style={styles.segment} accessibilityRole="tablist">
          {(
            [
              ['upcoming', 'Próximas'],
              ['past', 'Histórico'],
            ] as const
          ).map(([value, label]) => {
            const active = activeTab === value;
            return (
              <Pressable
                key={value}
                onPress={() => changeTab(value)}
                accessibilityRole="tab"
                aria-selected={active}
                style={[styles.segmentItem, active && styles.segmentItemActive]}
              >
                <Text style={[styles.segmentText, active && styles.segmentTextActive]}>{label}</Text>
              </Pressable>
            );
          })}
        </View>
      </View>

      <ScrollView
        style={styles.fill}
        contentContainerStyle={styles.contentContainer}
        refreshControl={<RefreshControl refreshing={isRefreshing} onRefresh={onRefresh} tintColor={colors.brand.teal} colors={[colors.brand.teal]} />}
      >
        {feedback && <InlineAlert tone={feedback.tone} message={feedback.message} />}

        {filteredSchedulings.length === 0 ? (
          <AppCard>
            <EmptyState
              icon={activeTab === 'upcoming' ? CalendarDays : History}
              title="Nenhum agendamento"
              message={
                activeTab === 'upcoming'
                  ? isClient
                    ? 'Nenhuma aula agendada pelos alunos'
                    : 'Você não tem aulas agendadas'
                  : 'Nenhum histórico de aulas'
              }
              actionLabel={canSelfSchedule && activeTab === 'upcoming' ? 'Agendar aula' : undefined}
              onAction={canSelfSchedule && activeTab === 'upcoming' ? () => setManualOpen(true) : undefined}
            />
          </AppCard>
        ) : (
          filteredSchedulings.map((scheduling) => {
            const parts = dateParts(scheduling.scheduledDate);
            const status = schedulingStatus(scheduling.status);
            const cancelled = scheduling.status === 'Cancelled';
            const showCancel = isStudent && activeTab === 'upcoming' && isCancellable(scheduling);
            return (
              // O botão "Cancelar" fica fora da área tocável que abre os detalhes (sem Pressable aninhado),
              // assim o toque nele nunca abre o modal, inclusive no navegador.
              <AppCard key={scheduling.id} padded={false} style={styles.item}>
                <Pressable
                  onPress={() => {
                    setSelectedScheduling(scheduling);
                    setShowModal(true);
                  }}
                  accessibilityRole="button"
                  accessibilityLabel={`${formatDateLong(scheduling.scheduledDate)}, ${formatTime(scheduling.startTime)}, ${status.label}`}
                  style={({ pressed }) => [styles.row, showCancel && styles.rowWithAction, pressed && styles.pressed]}
                >
                  <View style={[styles.dateBlock, cancelled && styles.dateBlockMuted]}>
                    <Text style={styles.dateWeekday}>{parts.weekday}</Text>
                    <Text style={styles.dateDay}>{parts.day}</Text>
                  </View>
                  <View style={styles.rowBody}>
                    <Text style={[text.bodyStrong, cancelled && styles.muted]} numberOfLines={1}>
                      {isClient && scheduling.studentName ? scheduling.studentName : formatDateLong(scheduling.scheduledDate)}
                    </Text>
                    <View style={styles.rowMeta}>
                      <Text style={text.bodySm}>
                        {formatTime(scheduling.startTime)} – {formatTime(scheduling.endTime)}
                      </Text>
                      {scheduling.type === 'Recurring' && <Repeat size={13} color={colors.text.link} strokeWidth={1.75} />}
                    </View>
                    {/* Duas linhas: o nome do Responsável não pode sumir com nomes longos (9.3). */}
                    <Text style={[text.caption, styles.rowActivity]} numberOfLines={2}>
                      {activityLine(scheduling)}
                    </Text>
                    <Badge label={status.label} tone={status.tone} style={styles.rowBadge} />
                  </View>
                  <ChevronRight size={18} color={colors.text.secondary} strokeWidth={1.75} />
                </Pressable>
                {showCancel && (
                  <View style={styles.rowActions}>
                    <AppButton
                      title="Cancelar"
                      variant="danger"
                      size="small"
                      onPress={() => quickCancel(scheduling)}
                      loading={cancellingId === scheduling.id}
                      disabled={cancellingId !== null}
                      accessibilityLabel={cancelAccessibilityLabel(scheduling)}
                      style={styles.cancelButton}
                    />
                  </View>
                )}
              </AppCard>
            );
          })
        )}
      </ScrollView>

      {/* Ação principal: o Aluno agenda a própria aula. */}
      {canSelfSchedule && (
        <FAB
          icon={({ size }) => <Plus size={size} color={colors.brand.ink} strokeWidth={2} />}
          style={styles.fab}
          color={colors.brand.ink}
          onPress={() => setManualOpen(true)}
          label="Agendar"
          accessibilityLabel="Agendar aula"
        />
      )}

      {canSelfSchedule && (
        <ScheduleClassSheet visible={showSchedule} studentId={user?.studentId} onDismiss={closeSchedule} onScheduled={handleScheduled} />
      )}

      {/* Detalhes da aula */}
      <Portal>
        <Modal visible={showModal} onDismiss={() => setShowModal(false)} contentContainerStyle={styles.modal}>
          {selectedScheduling && (
            <View>
              <View style={styles.handle} />
              <Text style={text.heading}>Detalhes da aula</Text>

              <View style={styles.detailList}>
                {[
                  ['Data', formatDateLong(selectedScheduling.scheduledDate)],
                  ['Horário', `${formatTime(selectedScheduling.startTime)} – ${formatTime(selectedScheduling.endTime)}`],
                  ['Atividade', selectedScheduling.activityName],
                  ['Responsável', professionalLabel(selectedScheduling.professionalName)],
                  ...(isClient && selectedScheduling.studentName ? [['Aluno', selectedScheduling.studentName]] : []),
                ].map(([label, value]) => (
                  <View key={label} style={styles.detailRow}>
                    <Text style={text.bodySm}>{label}</Text>
                    <Text style={[text.label, styles.detailValue]}>{value}</Text>
                  </View>
                ))}
                <View style={[styles.detailRow, styles.detailRowLast]}>
                  <Text style={text.bodySm}>Status</Text>
                  <Badge label={schedulingStatus(selectedScheduling.status).label} tone={schedulingStatus(selectedScheduling.status).tone} />
                </View>
              </View>

              {selectedScheduling.status === 'Scheduled' && (
                <AppButton title="Cancelar aula" variant="danger" onPress={handleCancel} loading={isProcessing} fullWidth style={styles.modalAction} />
              )}

              <AppButton title="Fechar" variant="tertiary" onPress={() => setShowModal(false)} fullWidth />
            </View>
          )}
        </Modal>
      </Portal>
    </View>
  );
}

const styles = StyleSheet.create({
  container: {
    flex: 1,
    backgroundColor: colors.surface.default,
  },
  fill: {
    flex: 1,
  },
  segmentWrap: {
    paddingHorizontal: spacing[4],
    paddingBottom: spacing[3],
  },
  segment: {
    flexDirection: 'row',
    padding: 4,
    borderRadius: radius.md,
    backgroundColor: colors.surface.raised,
    borderWidth: StyleSheet.hairlineWidth,
    borderColor: colors.border.subtle,
    ...shadow.sm,
  },
  segmentItem: {
    flex: 1,
    minHeight: 40,
    alignItems: 'center',
    justifyContent: 'center',
    borderRadius: radius.sm,
  },
  segmentItemActive: {
    backgroundColor: colors.brand.ink,
  },
  segmentText: {
    fontFamily: fonts.medium,
    fontSize: 14,
    color: colors.text.secondary,
  },
  segmentTextActive: {
    color: colors.text.inverse,
  },
  contentContainer: {
    padding: spacing[4],
    paddingBottom: 112,
  },
  pressed: {
    opacity: 0.85,
  },
  item: {
    marginBottom: spacing[3],
  },
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing[4],
    padding: spacing[5],
    borderRadius: radius.lg,
  },
  rowWithAction: {
    paddingBottom: spacing[3],
  },
  rowActions: {
    // Alinhado ao texto da aula: padding do cartão + bloco da data (56) + espaço.
    paddingLeft: spacing[5] + 56 + spacing[4],
    paddingRight: spacing[5],
    paddingBottom: spacing[5],
  },
  cancelButton: {
    height: CANCEL_BUTTON_HEIGHT,
  },
  dateBlock: {
    width: 56,
    height: 60,
    borderRadius: radius.md,
    alignItems: 'center',
    justifyContent: 'center',
    backgroundColor: alpha(colors.brand.mint, 0.35),
    borderWidth: 1,
    borderColor: colors.brand.mint,
  },
  dateBlockMuted: {
    backgroundColor: colors.surface.default,
    borderColor: colors.border.subtle,
  },
  dateWeekday: {
    fontFamily: fonts.medium,
    fontSize: 11,
    letterSpacing: 0.6,
    color: colors.text.secondary,
  },
  dateDay: {
    fontFamily: fonts.display,
    fontSize: 22,
    lineHeight: 26,
    color: colors.text.primary,
  },
  rowBody: {
    flex: 1,
    minWidth: 0,
  },
  rowMeta: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing[2],
    marginTop: 2,
  },
  rowActivity: {
    marginTop: 2,
  },
  rowBadge: {
    marginTop: spacing[2],
  },
  muted: {
    color: colors.text.secondary,
    textDecorationLine: 'line-through',
  },
  fab: {
    position: 'absolute',
    right: spacing[4],
    bottom: spacing[4],
    backgroundColor: colors.brand.coral,
    borderRadius: radius.lg,
  },
  modal: {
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
  detailList: {
    marginTop: spacing[4],
    marginBottom: spacing[5],
  },
  detailRow: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    gap: spacing[4],
    paddingVertical: spacing[3],
    borderBottomWidth: StyleSheet.hairlineWidth,
    borderBottomColor: colors.border.subtle,
  },
  detailRowLast: {
    borderBottomWidth: 0,
  },
  detailValue: {
    flexShrink: 1,
    textAlign: 'right',
  },
  modalAction: {
    marginBottom: spacing[2],
  },
});
