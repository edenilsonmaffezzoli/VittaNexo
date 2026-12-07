import type { Href } from 'expo-router';

/** Abre a Agenda já com o formulário de agendamento aberto. */
export const NEW_SCHEDULING_ROUTE = { pathname: '/(app)/schedule', params: { agendar: '1' } } as Href;
