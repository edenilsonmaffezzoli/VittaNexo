import React, { useCallback, useEffect, useState } from 'react';
import { Pressable, RefreshControl, ScrollView, StyleSheet, Text, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import { useRouter } from 'expo-router';
import { CalendarClock, CalendarDays, CalendarPlus, Users } from 'lucide-react-native';
import { useAuth } from '../../src/contexts/AuthContext';
import { api, ClientAccount, MyActivity, Student, Scheduling, getErrorMessage } from '../../src/services/api';
import {
  AppButton,
  AppCard,
  Badge,
  ClientBillingBanner,
  ErrorMessage,
  InlineAlert,
  Loading,
  Logo,
  StatCard,
} from '../../src/components';
import { alpha, colors, fonts, radius, spacing, text } from '../../src/theme';
import { dateParts, formatDateLong, formatTime, initials, schedulingStatus, toIsoDate } from '../../src/lib/format';
import { NEW_SCHEDULING_ROUTE } from '../../src/lib/routes';
import { NO_ENROLLMENT_MESSAGE, activityLine } from '../../src/lib/slots';
import { CANCEL_BUTTON_HEIGHT, cancelAccessibilityLabel, isCancellable, useCancelScheduling } from '../../src/hooks/useCancelScheduling';

// Quantidade de aulas listadas no Início. A lista completa fica na Agenda.
const MAX_ITEMS = 5;

export default function HomeScreen() {
  const { user } = useAuth();
  // O Cliente (estúdio) não tem cadastro de aluno: tem um Início próprio.
  return user?.role === 'Client' ? <ClientHome /> : <StudentHome />;
}

/** Início do Cliente: conta com o VittaNexo, uso do limite de alunos e aulas de hoje. */
function ClientHome() {
  const router = useRouter();
  const { user } = useAuth();

  const [account, setAccount] = useState<ClientAccount | null>(null);
  const [todayCount, setTodayCount] = useState(0);
  const [isLoading, setIsLoading] = useState(true);
  const [isRefreshing, setIsRefreshing] = useState(false);
  const [error, setError] = useState('');

  const fetchData = useCallback(async () => {
    try {
      const today = toIsoDate();
      const [accountResponse, todayResponse] = await Promise.all([
        api.get<ClientAccount>('/api/client/me'),
        api.get<Scheduling[]>('/api/schedulings', { params: { startDate: today, endDate: today } }),
      ]);
      setAccount(accountResponse.data);
      // Aulas que acontecem hoje: agendadas e já concluídas (sem canceladas e transferidas).
      setTodayCount(todayResponse.data.filter((s) => s.status === 'Scheduled' || s.status === 'Completed').length);
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao carregar dados'));
    } finally {
      setIsLoading(false);
      setIsRefreshing(false);
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga inicial: o estado só muda depois do await, com a resposta
    fetchData();
  }, [fetchData]);

  const retry = () => {
    setError('');
    fetchData();
  };

  const onRefresh = () => {
    setIsRefreshing(true);
    fetchData();
  };

  if (isLoading) {
    return <Loading fullScreen message="Carregando dados..." />;
  }

  if (error) {
    return <ErrorMessage message={error} onRetry={retry} />;
  }

  const name = account?.tradeName || user?.username || '';
  const active = account?.activeStudents ?? 0;
  const max = account?.maxStudents ?? 0;
  const atLimit = max > 0 && active >= max;

  return (
    <SafeAreaView style={styles.safe} edges={['top']}>
      <ScrollView
        style={styles.container}
        contentContainerStyle={styles.content}
        refreshControl={<RefreshControl refreshing={isRefreshing} onRefresh={onRefresh} tintColor={colors.brand.teal} colors={[colors.brand.teal]} />}
      >
        <View style={styles.topBar}>
          <Logo variant="horizontal" width={132} />
          <View style={styles.avatar} accessibilityElementsHidden importantForAccessibility="no-hide-descendants">
            <Text style={styles.avatarText}>{initials(name)}</Text>
          </View>
        </View>

        <Text style={text.overline}>Início</Text>
        <Text style={[text.title, styles.greeting]}>Olá, {name}</Text>

        <ClientBillingBanner account={account} />

        <View style={styles.statsRow}>
          <StatCard label="Alunos ativos" value={`${active} de ${max}`} icon={Users} tone={atLimit ? 'warning' : 'teal'} />
          <StatCard label="Aulas hoje" value={todayCount} icon={CalendarDays} tone="ink" />
        </View>
        {atLimit && <Text style={[text.caption, styles.limitNote]}>Limite de alunos do plano atingido.</Text>}

        <AppCard>
          <Text style={[text.heading, styles.shortcutsTitle]}>Atalhos</Text>
          <AppButton title="Ver agenda" icon={CalendarDays} variant="secondary" onPress={() => router.push('/(app)/schedule')} fullWidth />
          <AppButton
            title="Horários liberados"
            icon={CalendarClock}
            variant="secondary"
            onPress={() => router.push('/(app)/slots')}
            fullWidth
            style={styles.shortcutGap}
          />
        </AppCard>
      </ScrollView>
    </SafeAreaView>
  );
}

/** Início do Aluno. */
function StudentHome() {
  const router = useRouter();
  const { user } = useAuth();

  const [student, setStudent] = useState<Student | null>(null);
  const [enrollments, setEnrollments] = useState<MyActivity[]>([]);
  const [upcoming, setUpcoming] = useState<Scheduling[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [isRefreshing, setIsRefreshing] = useState(false);
  const [error, setError] = useState('');

  const fetchData = useCallback(async () => {
    try {
      // Dados do aluno e uso de cada Matrícula na semana
      const [studentResponse, enrollmentsResponse] = await Promise.all([
        api.get<Student>('/api/students/me'),
        api.get<MyActivity[]>('/api/activities/mine'),
      ]);
      setStudent(studentResponse.data);
      setEnrollments(enrollmentsResponse.data);

      // Buscar próximas aulas
      const today = toIsoDate();
      const scheduleResponse = await api.get('/api/schedulings/my', {
        params: { startDate: today },
      });

      setUpcoming(scheduleResponse.data.filter((s: Scheduling) => s.status === 'Scheduled'));
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao carregar dados'));
    } finally {
      setIsLoading(false);
      setIsRefreshing(false);
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga inicial: o estado só muda depois do await, com a resposta
    fetchData();
  }, [fetchData]);

  // Depois de cancelar, recarrega a lista e os cartões de frequência (GET /api/activities/mine).
  const { cancel, cancellingId, feedback } = useCancelScheduling(fetchData);

  const retry = () => {
    setError('');
    fetchData();
  };

  const onRefresh = () => {
    setIsRefreshing(true);
    fetchData();
  };

  if (isLoading) {
    return <Loading fullScreen message="Carregando dados..." />;
  }

  if (error) {
    return <ErrorMessage message={error} onRetry={retry} />;
  }

  const isOverdue = student?.paymentStatus === 'Acesso com pendência';
  const name = student?.name || user?.username || '';

  return (
    <SafeAreaView style={styles.safe} edges={['top']}>
      <ScrollView
        style={styles.container}
        contentContainerStyle={styles.content}
        refreshControl={<RefreshControl refreshing={isRefreshing} onRefresh={onRefresh} tintColor={colors.brand.teal} colors={[colors.brand.teal]} />}
      >
        {/* Cabeçalho com a marca */}
        <View style={styles.topBar}>
          <Logo variant="horizontal" width={132} />
          <View style={styles.avatar} accessibilityElementsHidden importantForAccessibility="no-hide-descendants">
            <Text style={styles.avatarText}>{initials(name)}</Text>
          </View>
        </View>

        <Text style={text.overline}>Início</Text>
        <Text style={[text.title, styles.greeting]}>Olá, {name.split(' ')[0]}</Text>

        {isOverdue && (
          <InlineAlert
            tone="warning"
            title="Acesso com pendência"
            message="Você possui mensalidades pendentes. Agendar, cancelar e transferir aulas ficam bloqueados até a regularização."
          />
        )}

        {/* Agendamentos do aluno: primeira informação após o login */}
        <AppCard padded={false} style={styles.listCard}>
          <View style={[styles.cardHeader, styles.listHeader]}>
            <View style={styles.flex}>
              <Text style={text.heading}>Meus agendamentos</Text>
              <Text style={text.caption}>
                {upcoming.length === 0 ? 'Você não tem aulas agendadas.' : `${upcoming.length} aula(s) a partir de hoje`}
              </Text>
            </View>
            <CalendarDays size={18} color={colors.text.secondary} strokeWidth={1.75} />
          </View>

          {feedback && <InlineAlert tone={feedback.tone} message={feedback.message} style={styles.listAlert} />}

          {upcoming.length === 0 ? (
            <View style={styles.noClass}>
              <CalendarDays size={20} color={colors.brand.teal} strokeWidth={1.75} />
              <Text style={text.bodySm}>Nenhuma aula agendada</Text>
            </View>
          ) : (
            upcoming.slice(0, MAX_ITEMS).map((s, i) => {
              const parts = dateParts(s.scheduledDate);
              const status = schedulingStatus(s.status);
              const showCancel = user?.role === 'Student' && isCancellable(s);
              return (
                // O botão "Cancelar" fica fora da área tocável que abre a Agenda (sem Pressable aninhado).
                <View key={s.id} style={i > 0 && styles.classRowBorder}>
                  <Pressable
                    onPress={() => router.push('/(app)/schedule')}
                    accessibilityRole="button"
                    accessibilityLabel={`${formatDateLong(s.scheduledDate)}, ${formatTime(s.startTime)}`}
                    style={({ pressed }) => [styles.classRow, showCancel && styles.classRowWithAction, pressed && styles.pressed]}
                  >
                    <View style={[styles.dateBlock, i > 0 && styles.dateBlockLight]}>
                      <Text style={[styles.dateWeekday, i > 0 && styles.dateTextDark]}>{parts.weekday}</Text>
                      <Text style={[styles.dateDay, i > 0 && styles.dateDayDark]}>{parts.day}</Text>
                    </View>
                    <View style={styles.flex}>
                      <Text style={text.bodyStrong} numberOfLines={1}>
                        {formatDateLong(s.scheduledDate)}
                      </Text>
                      <Text style={[text.bodySm, styles.time]}>
                        {formatTime(s.startTime)} – {formatTime(s.endTime)}
                      </Text>
                      <Text style={text.caption} numberOfLines={2}>
                        {activityLine(s)}
                      </Text>
                    </View>
                    <Badge label={status.label} tone={status.tone} />
                  </Pressable>
                  {showCancel && (
                    <View style={styles.classActions}>
                      <AppButton
                        title="Cancelar"
                        variant="danger"
                        size="small"
                        onPress={() => cancel(s)}
                        loading={cancellingId === s.id}
                        disabled={cancellingId !== null}
                        accessibilityLabel={cancelAccessibilityLabel(s)}
                        style={styles.cancelButton}
                      />
                    </View>
                  )}
                </View>
              );
            })
          )}

          <View style={styles.listFooter}>
            <AppButton title="Ver agenda" variant="secondary" size="small" onPress={() => router.push('/(app)/schedule')} />
          </View>
        </AppCard>
        {/* Frequência semanal: um cartão por Matrícula em atividade ativa */}
        {enrollments.length === 0 ? (
          <InlineAlert tone="info" message={NO_ENROLLMENT_MESSAGE} />
        ) : (
          enrollments.map((e) => {
            const progress = e.weeklyFrequency > 0 ? Math.min(1, Math.max(0, e.usedThisWeek / e.weeklyFrequency)) : 0;
            return (
              <AppCard key={e.activityId}>
                <View style={styles.cardHeader}>
                  <View style={styles.flex}>
                    <Text style={text.heading} numberOfLines={1}>
                      {e.activityName}
                    </Text>
                    <Text style={text.caption}>Aulas nesta semana</Text>
                  </View>
                  <Text style={text.bodySm}>
                    <Text style={styles.usedNumber}>{e.usedThisWeek}</Text> / {e.weeklyFrequency}
                  </Text>
                </View>
                <View
                  style={styles.track}
                  accessibilityRole="progressbar"
                  accessibilityLabel={`Aulas de ${e.activityName} utilizadas na semana`}
                  accessibilityValue={{ min: 0, max: e.weeklyFrequency, now: e.usedThisWeek }}
                >
                  <View style={[styles.bar, { width: `${progress * 100}%` }]} />
                </View>
                <Text style={[text.bodySm, styles.remaining]}>
                  {e.remainingThisWeek === 0
                    ? 'Limite da semana atingido'
                    : e.remainingThisWeek === 1
                      ? '1 aula restante nesta semana'
                      : `${e.remainingThisWeek} aulas restantes nesta semana`}
                </Text>
              </AppCard>
            );
          })
        )}

        {/* Situação */}
        <AppCard style={styles.statusCard}>
          <Text style={text.label}>Situação da conta</Text>
          <Badge label={student?.paymentStatus || 'Regular'} tone={isOverdue ? 'error' : 'success'} />
        </AppCard>

        {/* Ação rápida */}
        {!isOverdue && (
          <AppButton title="Agendar aula" icon={CalendarPlus} onPress={() => router.push(NEW_SCHEDULING_ROUTE)} fullWidth size="large" />
        )}
      </ScrollView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  safe: {
    flex: 1,
    backgroundColor: colors.surface.default,
  },
  container: {
    flex: 1,
  },
  content: {
    padding: spacing[5],
    paddingBottom: spacing[8],
  },
  flex: {
    flex: 1,
  },
  topBar: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    marginBottom: spacing[6],
  },
  avatar: {
    width: 40,
    height: 40,
    borderRadius: 20,
    backgroundColor: colors.brand.ink,
    alignItems: 'center',
    justifyContent: 'center',
  },
  avatarText: {
    fontFamily: fonts.display,
    fontSize: 14,
    color: colors.text.inverse,
  },
  greeting: {
    marginTop: spacing[1],
    marginBottom: spacing[5],
  },
  cardHeader: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    marginBottom: spacing[4],
  },
  dateBlock: {
    width: 52,
    height: 56,
    borderRadius: radius.md,
    backgroundColor: colors.brand.ink,
    alignItems: 'center',
    justifyContent: 'center',
  },
  dateWeekday: {
    fontFamily: fonts.medium,
    fontSize: 11,
    letterSpacing: 0.6,
    color: alpha('#FFFFFF', 0.7),
  },
  dateDay: {
    fontFamily: fonts.display,
    fontSize: 22,
    lineHeight: 26,
    color: colors.text.inverse,
  },
  time: {
    marginTop: 2,
  },
  noClass: {
    marginHorizontal: spacing[5],
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing[3],
    padding: spacing[4],
    borderRadius: radius.md,
    backgroundColor: colors.surface.default,
  },
  listCard: {
    paddingVertical: spacing[2],
  },
  listHeader: {
    paddingHorizontal: spacing[5],
    paddingTop: spacing[3],
    marginBottom: spacing[2],
  },
  classRow: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing[3],
    paddingHorizontal: spacing[5],
    paddingVertical: spacing[3],
  },
  classRowBorder: {
    borderTopWidth: StyleSheet.hairlineWidth,
    borderTopColor: colors.border.subtle,
  },
  classRowWithAction: {
    paddingBottom: spacing[2],
  },
  classActions: {
    // Alinhado ao texto da aula: padding da linha + bloco da data (52) + espaço.
    paddingLeft: spacing[5] + 52 + spacing[3],
    paddingRight: spacing[5],
    paddingBottom: spacing[3],
  },
  cancelButton: {
    height: CANCEL_BUTTON_HEIGHT,
  },
  listAlert: {
    marginHorizontal: spacing[5],
    marginBottom: spacing[3],
  },
  pressed: {
    backgroundColor: colors.surface.default,
  },
  dateBlockLight: {
    backgroundColor: alpha(colors.brand.mint, 0.35),
    borderWidth: 1,
    borderColor: colors.brand.mint,
  },
  dateTextDark: {
    color: colors.text.secondary,
  },
  dateDayDark: {
    color: colors.text.primary,
  },
  listFooter: {
    paddingHorizontal: spacing[5],
    paddingTop: spacing[3],
    paddingBottom: spacing[3],
  },
  usedNumber: {
    fontFamily: fonts.displaySemibold,
    fontSize: 20,
    color: colors.text.primary,
  },
  track: {
    height: 8,
    borderRadius: 4,
    backgroundColor: alpha(colors.brand.ink, 0.07),
    overflow: 'hidden',
  },
  bar: {
    height: '100%',
    borderRadius: 4,
    backgroundColor: colors.brand.teal,
  },
  remaining: {
    marginTop: spacing[3],
  },
  statusCard: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
  },
  statsRow: {
    flexDirection: 'row',
    gap: spacing[3],
  },
  limitNote: {
    marginTop: -spacing[2],
    marginBottom: spacing[4],
  },
  shortcutsTitle: {
    marginBottom: spacing[3],
  },
  shortcutGap: {
    marginTop: spacing[2],
  },
});
