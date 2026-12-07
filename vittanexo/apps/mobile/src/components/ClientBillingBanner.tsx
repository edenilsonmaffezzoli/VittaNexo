import React from 'react';
import { StyleSheet, Text, View } from 'react-native';
import type { ClientAccount, ClientInvoice } from '../services/api';
import { colors, spacing, text } from '../theme';
import { formatCurrency, formatMonth } from '../lib/format';
import { InlineAlert } from './Alert';

/** Uma linha do aviso por mensalidade atrasada (Requisito 6.3). */
export function overdueInvoiceLine(invoice: ClientInvoice): string {
  const days = invoice.daysOverdue === 1 ? '1 dia' : `${invoice.daysOverdue} dias`;
  return `Mensalidade do VittaNexo de ${formatMonth(invoice.month)}/${invoice.year}: ${formatCurrency(invoice.amount)}, vencida há ${days}`;
}

interface ClientBillingBannerProps {
  /** Conta do Cliente (GET /api/client/me). Sem conta ou sem atraso, nada é mostrado. */
  account: ClientAccount | null;
}

/** Aviso ao Cliente quando a mensalidade do VittaNexo está atrasada. Não bloqueia nada (D-4). */
export function ClientBillingBanner({ account }: ClientBillingBannerProps) {
  if (!account || account.situation !== 'Atrasado') return null;

  const overdue = account.invoices.filter((i) => i.status === 'Atrasada');

  return (
    <InlineAlert tone="warning" title="Mensalidade do VittaNexo em atraso">
      <View style={styles.list}>
        {overdue.map((invoice) => (
          <Text key={invoice.id} style={[text.bodySm, styles.line]}>
            {overdueInvoiceLine(invoice)}
          </Text>
        ))}
      </View>
      <Text style={[text.bodySm, styles.line, styles.note]}>
        Regularize com o suporte do VittaNexo. O acesso dos seus alunos continua liberado.
      </Text>
    </InlineAlert>
  );
}

const styles = StyleSheet.create({
  list: {
    marginTop: 2,
    gap: 2,
  },
  line: {
    color: colors.text.primary,
  },
  note: {
    marginTop: spacing[2],
  },
});
