import { useEffect, useState } from 'react';
import { ensureCurrentMonthInvoices } from '../services/admin';
import { toIsoDate } from '../lib/format';

// Geração das Mensalidades_da_Plataforma do mês (Requisito 5.2). A API é idempotente;
// o Portal chama uma vez por mês de calendário enquanto a página estiver aberta.
let ensured: { monthKey: string; promise: Promise<void>; done: boolean } | null = null;

const currentMonthKey = () => toIsoDate().substring(0, 7);

/**
 * Garante a geração das mensalidades do mês atual. Chamadas repetidas reaproveitam a mesma
 * requisição. Uma falha não bloqueia a tela: a promessa resolve e a próxima chamada tenta de novo.
 */
export function ensureCurrentMonthOnce(): Promise<void> {
  const monthKey = currentMonthKey();
  if (ensured?.monthKey === monthKey) return ensured.promise;

  const entry = { monthKey, done: false, promise: Promise.resolve() };
  entry.promise = ensureCurrentMonthInvoices().then(
    () => {
      entry.done = true;
    },
    () => {
      if (ensured === entry) ensured = null;
    },
  );
  ensured = entry;
  return entry.promise;
}

function isEnsured(): boolean {
  return ensured?.monthKey === currentMonthKey() && ensured.done;
}

/**
 * Para as telas do ADM: dispara a geração das mensalidades do mês ao abrir a tela e devolve
 * `true` quando ela termina (com sucesso ou não), para a tela carregar os dados em seguida.
 */
export function useEnsureCurrentMonth(): boolean {
  const [ready, setReady] = useState(isEnsured);

  useEffect(() => {
    if (ready) return;
    let active = true;
    ensureCurrentMonthOnce().then(() => {
      if (active) setReady(true);
    });
    return () => {
      active = false;
    };
  }, [ready]);

  return ready;
}
