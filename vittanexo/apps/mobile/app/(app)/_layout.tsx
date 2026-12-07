import React from 'react';
import { Tabs } from 'expo-router';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { CalendarClock, CalendarDays, Home, UserRound, Wallet } from 'lucide-react-native';
import { useAuth } from '../../src/contexts/AuthContext';
import { colors, fonts } from '../../src/theme';

export default function AppLayout() {
  const insets = useSafeAreaInsets();
  const { user } = useAuth();
  const isAdmin = user?.role === 'Admin';
  // Altura com a área segura inferior (indicador de início do iPhone, barra de gestos do Android).
  const bottom = Math.max(insets.bottom, 8);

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
          fontSize: 11,
          color: colors.text.primary,
        },
        tabBarItemStyle: { minHeight: 44 },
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
          headerTitle: 'Minha agenda',
          tabBarIcon: ({ color, size }) => <CalendarDays size={size} color={color} strokeWidth={1.75} />,
        }}
      />
      <Tabs.Screen
        name="slots"
        options={{
          title: 'Horários',
          headerTitle: 'Horários liberados',
          // Só o administrador vê esta aba.
          href: isAdmin ? undefined : null,
          tabBarIcon: ({ color, size }) => <CalendarClock size={size} color={color} strokeWidth={1.75} />,
        }}
      />
      <Tabs.Screen
        name="payments"
        options={{
          title: 'Mensalidades',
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
