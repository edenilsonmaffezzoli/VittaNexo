import React, { useCallback, useEffect, useState } from 'react';
import { RefreshControl, ScrollView, StyleSheet, Text, View } from 'react-native';
import { CircleCheck, Clock, Receipt } from 'lucide-react-native';
import { useAuth } from '../../src/contexts/AuthContext';
import { api, MonthlyPayment, getErrorMessage } from '../../src/services/api';
import { AppCard, Badge, EmptyState, ErrorMessage, Loading, StatCard } from '../../src/components';
import { colors, spacing, text } from '../../src/theme';
import { formatCurrency, formatMonth, paymentStatus } from '../../src/lib/format';

export default function PaymentsScreen() {
  const { user } = useAuth();
  return user?.role === 'Client' ? <ClientPayments /> : <StudentPayments />;
}

// Ordem dos grupos na lista do Cliente: primeiro o que precisa de atenção.
const STATUS_GROUPS = ['Overdue', 'Pending', 'Paid', 'Waived'] as const;
const GROUP_TITLES: Record<string, string> = {
  Overdue: 'Atrasadas',
  Pending: 'Pendentes',
  Paid: 'Pagas',
  Waived: 'Isentas',
};

/** Mensalidades dos alunos do estúdio, só para consulta. O registro de pagamento fica no Portal. */
function ClientPayments() {
  const [payments, setPayments] = useState<MonthlyPayment[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [isRefreshing, setIsRefreshing] = useState(false);
  const [error, setError] = useState('');

  const fetchPayments = useCallback(async () => {
    try {
      const response = await api.get<MonthlyPayment[]>('/api/payments');
      setPayments(response.data);
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao carregar mensalidades'));
    } finally {
      setIsLoading(false);
      setIsRefreshing(false);
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga inicial: o estado só muda depois do await, com a resposta
    fetchPayments();
  }, [fetchPayments]);

  const retry = () => {
    setError('');
    fetchPayments();
  };

  const onRefresh = () => {
    setIsRefreshing(true);
    fetchPayments();
  };

  if (isLoading) {
    return <Loading message="Carregando mensalidades..." style={styles.fill} />;
  }

  if (error) {
    return <ErrorMessage message={error} onRetry={retry} />;
  }

  const totalOpen = payments.filter((p) => p.status === 'Pending' || p.status === 'Overdue').reduce((sum, p) => sum + p.amount, 0);
  const totalPaid = payments.filter((p) => p.status === 'Paid').reduce((sum, p) => sum + (p.paidAmount || 0), 0);
  // Mais recentes primeiro; dentro do mês, por nome do aluno.
  const sorted = [...payments].sort(
    (a, b) => b.year - a.year || b.month - a.month || (a.studentName || '').localeCompare(b.studentName || '', 'pt-BR')
  );
  const groups = [
    ...STATUS_GROUPS.map((status) => ({ status, items: sorted.filter((p) => p.status === status) })),
    // Situação desconhecida (não deve acontecer) não some da lista.
    { status: 'Other', items: sorted.filter((p) => !(STATUS_GROUPS as readonly string[]).includes(p.status)) },
  ].filter((g) => g.items.length > 0);

  return (
    <ScrollView
      style={styles.container}
      contentContainerStyle={styles.content}
      refreshControl={<RefreshControl refreshing={isRefreshing} onRefresh={onRefresh} tintColor={colors.brand.teal} colors={[colors.brand.teal]} />}
    >
      <View style={styles.summaryRow}>
        <StatCard label="Recebido" value={formatCurrency(totalPaid)} icon={CircleCheck} tone="success" />
        <StatCard label="Em aberto" value={formatCurrency(totalOpen)} icon={Clock} tone={totalOpen > 0 ? 'warning' : 'ink'} />
      </View>
      <Text style={[text.caption, styles.readOnlyNote]}>Para registrar pagamentos, use o portal do VittaNexo.</Text>

      {groups.length === 0 ? (
        <AppCard>
          <EmptyState icon={Receipt} title="Nenhuma mensalidade" message="Os seus alunos ainda não têm mensalidades geradas" />
        </AppCard>
      ) : (
        groups.map((group) => (
          <View key={group.status}>
            <Text style={[text.heading, styles.sectionTitle]}>
              {GROUP_TITLES[group.status] ?? 'Outras'} ({group.items.length})
            </Text>
            <AppCard padded={false} style={styles.groupCard}>
              {group.items.map((payment, i) => {
                const status = paymentStatus(payment.status);
                return (
                  <View
                    key={payment.id}
                    style={[styles.clientRow, i > 0 && styles.clientRowBorder]}
                    accessible
                    accessibilityLabel={`${payment.studentName}, ${formatMonth(payment.month)} de ${payment.year}, ${formatCurrency(payment.amount)}, ${status.label}`}
                  >
                    <View style={styles.flex}>
                      <Text style={text.bodyStrong} numberOfLines={1}>
                        {payment.studentName}
                      </Text>
                      <Text style={text.caption}>
                        {formatMonth(payment.month)}/{payment.year} · {formatCurrency(payment.amount)}
                      </Text>
                    </View>
                    <Badge label={status.label} tone={status.tone} />
                  </View>
                );
              })}
            </AppCard>
          </View>
        ))
      )}
    </ScrollView>
  );
}

/** Mensalidades do próprio Aluno. */
function StudentPayments() {
  const [payments, setPayments] = useState<MonthlyPayment[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [isRefreshing, setIsRefreshing] = useState(false);
  const [error, setError] = useState('');

  const fetchPayments = useCallback(async () => {
    try {
      const response = await api.get('/api/payments/my');
      setPayments(response.data);
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao carregar pagamentos'));
    } finally {
      setIsLoading(false);
      setIsRefreshing(false);
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga inicial: o estado só muda depois do await, com a resposta
    fetchPayments();
  }, [fetchPayments]);

  const retry = () => {
    setError('');
    fetchPayments();
  };

  const onRefresh = () => {
    setIsRefreshing(true);
    fetchPayments();
  };

  if (isLoading) {
    return <Loading message="Carregando mensalidades..." style={styles.fill} />;
  }

  if (error) {
    return <ErrorMessage message={error} onRetry={retry} />;
  }

  const totalPending = payments.filter((p) => p.status === 'Pending' || p.status === 'Overdue').reduce((sum, p) => sum + p.amount, 0);
  const totalPaid = payments.filter((p) => p.status === 'Paid').reduce((sum, p) => sum + (p.paidAmount || 0), 0);

  return (
    <ScrollView
      style={styles.container}
      contentContainerStyle={styles.content}
      refreshControl={<RefreshControl refreshing={isRefreshing} onRefresh={onRefresh} tintColor={colors.brand.teal} colors={[colors.brand.teal]} />}
    >
      <View style={styles.summaryRow}>
        <StatCard label="Total pago" value={formatCurrency(totalPaid)} icon={CircleCheck} tone="success" />
        <StatCard label="Pendente" value={formatCurrency(totalPending)} icon={Clock} tone={totalPending > 0 ? 'warning' : 'ink'} />
      </View>

      {payments.length === 0 ? (
        <AppCard>
          <EmptyState icon={Receipt} title="Nenhuma mensalidade" message="Você não possui mensalidades cadastradas" />
        </AppCard>
      ) : (
        <>
          <Text style={[text.heading, styles.sectionTitle]}>Histórico de pagamentos</Text>

          {payments.map((payment) => {
            const status = paymentStatus(payment.status);
            const isPaid = payment.status === 'Paid';
            return (
              <AppCard key={payment.id}>
                <View style={styles.paymentHeader}>
                  <View style={styles.flex}>
                    <Text style={text.bodyStrong}>
                      {formatMonth(payment.month)}/{payment.year}
                    </Text>
                    <Text style={text.caption}>Vencimento: dia {payment.dueDay}</Text>
                  </View>
                  <Badge label={status.label} tone={status.tone} />
                </View>

                <View style={styles.details}>
                  <View style={styles.detailRow}>
                    <Text style={text.bodySm}>Valor</Text>
                    <Text style={[text.label, styles.tabular]}>{formatCurrency(payment.amount)}</Text>
                  </View>

                  {isPaid && (
                    <>
                      <View style={styles.detailRow}>
                        <Text style={text.bodySm}>Pago em</Text>
                        <Text style={text.label}>{payment.paidAt ? new Date(payment.paidAt).toLocaleDateString('pt-BR') : '-'}</Text>
                      </View>
                      <View style={styles.detailRow}>
                        <Text style={text.bodySm}>Valor pago</Text>
                        <Text style={[text.label, styles.tabular, styles.paid]}>{formatCurrency(payment.paidAmount || 0)}</Text>
                      </View>
                    </>
                  )}

                  {payment.paymentMethod && (
                    <View style={styles.detailRow}>
                      <Text style={text.bodySm}>Forma</Text>
                      <Text style={text.label}>{payment.paymentMethod}</Text>
                    </View>
                  )}
                </View>
              </AppCard>
            );
          })}
        </>
      )}
    </ScrollView>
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
  flex: {
    flex: 1,
  },
  content: {
    padding: spacing[4],
    paddingBottom: spacing[8],
  },
  summaryRow: {
    flexDirection: 'row',
    gap: spacing[3],
    marginBottom: spacing[2],
  },
  sectionTitle: {
    marginTop: spacing[2],
    marginBottom: spacing[3],
  },
  paymentHeader: {
    flexDirection: 'row',
    alignItems: 'flex-start',
    gap: spacing[3],
  },
  details: {
    marginTop: spacing[4],
    paddingTop: spacing[3],
    borderTopWidth: StyleSheet.hairlineWidth,
    borderTopColor: colors.border.subtle,
    gap: spacing[2],
  },
  detailRow: {
    flexDirection: 'row',
    justifyContent: 'space-between',
  },
  tabular: {
    fontVariant: ['tabular-nums'],
  },
  paid: {
    color: colors.state.success,
  },
  readOnlyNote: {
    marginBottom: spacing[2],
  },
  groupCard: {
    paddingVertical: spacing[1],
  },
  clientRow: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing[3],
    paddingHorizontal: spacing[5],
    paddingVertical: spacing[3],
  },
  clientRowBorder: {
    borderTopWidth: StyleSheet.hairlineWidth,
    borderTopColor: colors.border.subtle,
  },
});
