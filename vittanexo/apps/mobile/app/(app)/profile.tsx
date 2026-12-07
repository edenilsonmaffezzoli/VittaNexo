import React, { useCallback, useEffect, useState } from 'react';
import { Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import { Modal, Portal, Switch } from 'react-native-paper';
import { Bell, ChevronRight, KeyRound, LogOut, LucideIcon } from 'lucide-react-native';
import { useAuth } from '../../src/contexts/AuthContext';
import { api, ClientAccount, Student, getErrorMessage } from '../../src/services/api';
import { AppCard, Badge, ChangePasswordForm, ConfirmDialog, ErrorMessage, InlineAlert, Loading, Logo } from '../../src/components';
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
  const { user, logout, changePassword } = useAuth();
  const isClient = user?.role === 'Client';

  const [student, setStudent] = useState<Student | null>(null);
  const [account, setAccount] = useState<ClientAccount | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');
  const [notifications, setNotifications] = useState(true);
  const [showPasswordSheet, setShowPasswordSheet] = useState(false);
  const [passwordChanged, setPasswordChanged] = useState(false);
  const [showLogoutDialog, setShowLogoutDialog] = useState(false);
  const [isLoggingOut, setIsLoggingOut] = useState(false);

  // O Cliente não tem cadastro de aluno: os dados vêm da conta do estúdio.
  const fetchProfile = useCallback(async () => {
    try {
      if (isClient) {
        const response = await api.get<ClientAccount>('/api/client/me');
        setAccount(response.data);
      } else {
        const response = await api.get<Student>('/api/students/me');
        setStudent(response.data);
      }
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao carregar perfil'));
    } finally {
      setIsLoading(false);
    }
  }, [isClient]);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga inicial: o estado só muda depois do await, com a resposta
    fetchProfile();
  }, [fetchProfile]);

  const retry = () => {
    setError('');
    fetchProfile();
  };

  const openPasswordSheet = () => {
    setPasswordChanged(false);
    setShowPasswordSheet(true);
  };

  // Uma rejeição fica no formulário, que mostra a mensagem da API.
  const handleChangePassword = async (currentPassword: string, newPassword: string) => {
    await changePassword(currentPassword, newPassword);
    setShowPasswordSheet(false);
    setPasswordChanged(true);
  };

  // Confirmação com o diálogo do app: o Alert do React Native não abre no navegador.
  // Ao encerrar a sessão, o layout raiz leva para o login.
  const handleLogout = async () => {
    setIsLoggingOut(true);
    try {
      await logout();
    } finally {
      setIsLoggingOut(false);
      setShowLogoutDialog(false);
    }
  };

  if (isLoading) {
    return <Loading message="Carregando perfil..." style={styles.fill} />;
  }

  if (error) {
    return <ErrorMessage message={error} onRetry={retry} />;
  }

  const name = (isClient ? account?.tradeName : student?.name) || user?.username || '';
  const subtitle = isClient ? user?.username : student?.email || user?.username;

  return (
    <View style={styles.fill}>
      <ScrollView style={styles.container} contentContainerStyle={styles.content}>
        {passwordChanged ? <InlineAlert tone="success" message="Senha alterada." /> : null}

        {/* Identificação */}
        <AppCard style={styles.header}>
          <View style={styles.avatarRing}>
            <View style={styles.avatar}>
              <Text style={styles.avatarText}>{initials(name)}</Text>
            </View>
          </View>
          <Text style={[text.heading, styles.center]}>{name}</Text>
          <Text style={[text.bodySm, styles.center]}>{subtitle}</Text>
          <Badge label={isClient ? 'Cliente' : 'Aluno'} tone="brand" style={styles.role} />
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
            onPress={openPasswordSheet}
            right={<ChevronRight size={18} color={colors.text.secondary} strokeWidth={1.75} />}
          />
          <View style={styles.separator} />
          <RowItem icon={LogOut} title="Sair" description="Encerrar sessão" onPress={() => setShowLogoutDialog(true)} danger />
        </AppCard>

        {/* Assinatura */}
        <View style={styles.footer}>
          <Logo variant="horizontal" width={120} />
          <Text style={[text.caption, styles.version]}>Versão 1.0.0 · © {new Date().getFullYear()} VittaNexo</Text>
        </View>
      </ScrollView>

      {/* Troca voluntária de senha (Requisito 13.2) */}
      <Portal>
        <Modal visible={showPasswordSheet} onDismiss={() => setShowPasswordSheet(false)} contentContainerStyle={styles.sheet}>
          <View style={styles.handle} />
          <Text style={text.heading}>Alterar senha</Text>
          <Text style={[text.bodySm, styles.sheetSubtitle]}>Informe a senha atual e escolha uma senha nova.</Text>
          <ChangePasswordForm
            onSubmit={handleChangePassword}
            currentLabel="Senha atual"
            submitLabel="Salvar nova senha"
            onCancel={() => setShowPasswordSheet(false)}
          />
        </Modal>
      </Portal>

      <ConfirmDialog
        visible={showLogoutDialog}
        title="Sair"
        message="Tem certeza que deseja sair?"
        confirmLabel="Sair"
        cancelLabel="Cancelar"
        tone="danger"
        loading={isLoggingOut}
        onConfirm={handleLogout}
        onCancel={() => setShowLogoutDialog(false)}
      />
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
  sheetSubtitle: {
    marginTop: spacing[1],
    marginBottom: spacing[5],
  },
});
