import React, { useCallback, useEffect, useState } from 'react';
import { Alert, Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import { Switch } from 'react-native-paper';
import { useRouter } from 'expo-router';
import { Bell, ChevronRight, KeyRound, LogOut, LucideIcon } from 'lucide-react-native';
import { useAuth } from '../../src/contexts/AuthContext';
import { api, Student, getErrorMessage } from '../../src/services/api';
import { AppCard, Badge, ErrorMessage, Loading, Logo } from '../../src/components';
import { alpha, colors, fonts, radius, spacing, text } from '../../src/theme';
import { formatCurrency, initials } from '../../src/lib/format';

function RowItem({
  icon: Icon,
  title,
  description,
  onPress,
  right,
  danger = false,
}: {
  icon: LucideIcon;
  title: string;
  description?: string;
  onPress?: () => void;
  right?: React.ReactNode;
  danger?: boolean;
}) {
  const color = danger ? colors.state.error : colors.text.primary;
  return (
    <Pressable
      onPress={onPress}
      disabled={!onPress}
      accessibilityRole={onPress ? 'button' : undefined}
      style={({ pressed }) => [styles.item, pressed && styles.itemPressed]}
    >
      <View style={[styles.itemIcon, danger && { backgroundColor: alpha(colors.state.error, 0.08) }]}>
        <Icon size={18} color={danger ? colors.state.error : colors.text.secondary} strokeWidth={1.75} />
      </View>
      <View style={styles.itemBody}>
        <Text style={[text.label, { color }]}>{title}</Text>
        {description && <Text style={text.caption}>{description}</Text>}
      </View>
      {right}
    </Pressable>
  );
}

export default function ProfileScreen() {
  const router = useRouter();
  const { user, logout } = useAuth();

  const [student, setStudent] = useState<Student | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');
  const [notifications, setNotifications] = useState(true);

  const fetchStudent = useCallback(async () => {
    try {
      const response = await api.get('/api/students/me');
      setStudent(response.data);
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao carregar perfil'));
    } finally {
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga inicial: o estado só muda depois do await, com a resposta
    fetchStudent();
  }, [fetchStudent]);

  const retry = () => {
    setError('');
    fetchStudent();
  };

  const handleLogout = () => {
    Alert.alert('Sair', 'Tem certeza que deseja sair?', [
      { text: 'Cancelar', style: 'cancel' },
      {
        text: 'Sair',
        style: 'destructive',
        onPress: async () => {
          await logout();
          router.replace('/(auth)/login');
        },
      },
    ]);
  };

  if (isLoading) {
    return <Loading message="Carregando perfil..." style={styles.fill} />;
  }

  if (error) {
    return <ErrorMessage message={error} onRetry={retry} />;
  }

  const name = student?.name || user?.username || '';

  return (
    <ScrollView style={styles.container} contentContainerStyle={styles.content}>
      {/* Identificação */}
      <AppCard style={styles.header}>
        <View style={styles.avatarRing}>
          <View style={styles.avatar}>
            <Text style={styles.avatarText}>{initials(name)}</Text>
          </View>
        </View>
        <Text style={[text.heading, styles.center]}>{name}</Text>
        <Text style={[text.bodySm, styles.center]}>{student?.email || user?.username}</Text>
        <Badge label={user?.role === 'Admin' ? 'Administrador' : 'Aluno'} tone="brand" style={styles.role} />
      </AppCard>

      {/* Dados do aluno */}
      {student && (
        <AppCard>
          <Text style={[text.heading, styles.cardTitle]}>Informações do aluno</Text>
          {[
            ['Frequência semanal', `${student.weeklyFrequency} aulas`],
            ['Valor mensal', formatCurrency(student.monthlyAmount)],
            ['Vencimento', `Dia ${student.dueDay}`],
            ['Telefone', student.phone || 'Não cadastrado'],
          ].map(([label, value], i, arr) => (
            <View key={label} style={[styles.infoRow, i === arr.length - 1 && styles.infoRowLast]}>
              <Text style={text.bodySm}>{label}</Text>
              <Text style={text.label}>{value}</Text>
            </View>
          ))}
        </AppCard>
      )}

      {/* Configurações */}
      <AppCard padded={false} style={styles.listCard}>
        <Text style={[text.heading, styles.listTitle]}>Configurações</Text>
        <RowItem
          icon={Bell}
          title="Notificações"
          description="Receber lembretes de aulas"
          right={<Switch value={notifications} onValueChange={setNotifications} color={colors.brand.teal} />}
        />
      </AppCard>

      {/* Conta */}
      <AppCard padded={false} style={styles.listCard}>
        <Text style={[text.heading, styles.listTitle]}>Conta</Text>
        <RowItem
          icon={KeyRound}
          title="Alterar senha"
          description="Atualizar sua senha"
          onPress={() => {
            // Funcionalidade em desenvolvimento
          }}
          right={<ChevronRight size={18} color={colors.text.secondary} strokeWidth={1.75} />}
        />
        <View style={styles.separator} />
        <RowItem icon={LogOut} title="Sair" description="Encerrar sessão" onPress={handleLogout} danger />
      </AppCard>

      {/* Assinatura */}
      <View style={styles.footer}>
        <Logo variant="horizontal" width={120} />
        <Text style={[text.caption, styles.version]}>Versão 1.0.0 · © {new Date().getFullYear()} VittaNexo</Text>
      </View>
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
  content: {
    padding: spacing[4],
    paddingBottom: spacing[10],
  },
  header: {
    alignItems: 'center',
    paddingVertical: spacing[6],
  },
  avatarRing: {
    padding: 4,
    borderRadius: 48,
    backgroundColor: alpha(colors.brand.mint, 0.6),
    marginBottom: spacing[4],
  },
  avatar: {
    width: 80,
    height: 80,
    borderRadius: 40,
    backgroundColor: colors.brand.ink,
    alignItems: 'center',
    justifyContent: 'center',
  },
  avatarText: {
    fontFamily: fonts.display,
    fontSize: 28,
    color: colors.text.inverse,
  },
  center: {
    textAlign: 'center',
  },
  role: {
    marginTop: spacing[3],
    alignSelf: 'center',
  },
  cardTitle: {
    marginBottom: spacing[2],
  },
  infoRow: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'center',
    gap: spacing[4],
    paddingVertical: spacing[3],
    borderBottomWidth: StyleSheet.hairlineWidth,
    borderBottomColor: colors.border.subtle,
  },
  infoRowLast: {
    borderBottomWidth: 0,
  },
  listCard: {
    paddingVertical: spacing[3],
  },
  listTitle: {
    paddingHorizontal: spacing[5],
    paddingTop: spacing[2],
    paddingBottom: spacing[2],
  },
  item: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing[3],
    minHeight: 56,
    paddingHorizontal: spacing[5],
    paddingVertical: spacing[2],
  },
  itemPressed: {
    backgroundColor: colors.surface.default,
  },
  itemIcon: {
    width: 36,
    height: 36,
    borderRadius: radius.sm,
    alignItems: 'center',
    justifyContent: 'center',
    backgroundColor: alpha(colors.brand.ink, 0.05),
  },
  itemBody: {
    flex: 1,
  },
  separator: {
    height: StyleSheet.hairlineWidth,
    backgroundColor: colors.border.subtle,
    marginLeft: spacing[5] + 36 + spacing[3],
  },
  footer: {
    alignItems: 'center',
    marginTop: spacing[6],
    gap: spacing[2],
  },
  version: {
    textAlign: 'center',
  },
});
