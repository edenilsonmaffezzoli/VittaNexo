import React from 'react';
import { Pressable, StyleSheet } from 'react-native';
import { Tabs } from 'expo-router';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { CalendarClock, CalendarDays, Home, UserRound, Wallet } from 'lucide-react-native';
import { useAuth } from '../../src/contexts/AuthContext';
import { colors, fonts } from '../../src/theme';

export default function AppLayout() {
  const insets = useSafeAreaInsets();
  const { user } = useAuth();
  const isClient = user?.role === 'Client';
  // Altura com a área segura inferior (indicador de início do iPhone, barra de gestos do Android).
  const bottom = Math.max(insets.bottom, 8);
  // O Cliente tem 5 abas: em telas de 360 a 390 px, "Mensalidades" só cabe inteiro com rótulo
  // de 10 px e sem o recuo lateral fixo (5 px de cada lado) do botão padrão da aba.
  const compactLabels = isClient;

  return (
    <Tabs
      screenOptions={{
        // Item ativo: ícone coral (área grande) e rótulo marinho (texto pequeno precisa de contraste).
        tabBarActiveTintColor: colors.brand.coral,
        tabBarInactiveTintColor: colors.text.secondary,
        tabBarStyle: {
          backgroundColor: colors.surface.raised,
          borderTopColor: colors.border.subtle,
          height: 56 + bottom,
          paddingTop: 6,
          paddingBottom: bottom,
        },
        tabBarLabelStyle: {
          fontFamily: fonts.medium,
          fontSize: compactLabels ? 10 : 11,
          color: colors.text.primary,
        },
        tabBarItemStyle: { minHeight: 44 },
        // Botão da aba sem recuo lateral. O `href` fica de fora para o toque navegar pelo
        // roteador, sem abrir o link no navegador; a `ref` genérica não serve ao Pressable.
        ...(compactLabels
          ? {
              tabBarButton: ({ href: _href, ref: _ref, style, ...props }) => (
                <Pressable {...props} style={[style, styles.compactTab]} />
              ),
            }
          : null),
        headerStyle: { backgroundColor: colors.surface.default },
        headerTitleStyle: { fontFamily: fonts.display, fontSize: 20, color: colors.text.primary },
        headerTitleAlign: 'left',
        headerShadowVisible: false,
        sceneStyle: { backgroundColor: colors.surface.default },
      }}
    >
      <Tabs.Screen
        name="home"
        options={{
          title: 'Início',
          headerShown: false,
          tabBarIcon: ({ color, size }) => <Home size={size} color={color} strokeWidth={1.75} />,
        }}
      />
      <Tabs.Screen
        name="schedule"
        options={{
          title: 'Agenda',
          headerTitle: isClient ? 'Agenda geral' : 'Minha agenda',
          tabBarIcon: ({ color, size }) => <CalendarDays size={size} color={color} strokeWidth={1.75} />,
        }}
      />
      <Tabs.Screen
        name="slots"
        options={{
          title: 'Horários',
          headerTitle: 'Horários liberados',
          // Só o Cliente (estúdio) vê esta aba.
          href: isClient ? undefined : null,
          tabBarIcon: ({ color, size }) => <CalendarClock size={size} color={color} strokeWidth={1.75} />,
        }}
      />
      <Tabs.Screen
        name="payments"
        options={{
          title: 'Mensalidades',
          headerTitle: isClient ? 'Mensalidades dos alunos' : 'Mensalidades',
          tabBarIcon: ({ color, size }) => <Wallet size={size} color={color} strokeWidth={1.75} />,
        }}
      />
      <Tabs.Screen
        name="profile"
        options={{
          title: 'Perfil',
          headerTitle: 'Meu perfil',
          tabBarIcon: ({ color, size }) => <UserRound size={size} color={color} strokeWidth={1.75} />,
        }}
      />
    </Tabs>
  );
}

const styles = StyleSheet.create({
  compactTab: {
    paddingHorizontal: 0,
  },
});
