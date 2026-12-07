import { useCallback, useEffect, useState } from 'react';
import { AlertTriangle, CircleCheck, Clock, Plus, Receipt } from 'lucide-react';
import { api, MonthlyPayment, Student, getErrorMessage } from '../services/api';
import { Button, Card, EmptyState, ErrorMessage, Input, Modal, PageHeader, PageSkeleton, Select, StatCard, useToast } from '../components';
import { PaymentRow } from '../components/PaymentRow';
import { MONTHS, formatCurrency, formatMonth } from '../lib/format';

export default function AdminPayments() {
  const toast = useToast();
  const [payments, setPayments] = useState<MonthlyPayment[]>([]);
  const [students, setStudents] = useState<Student[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');
  const [showModal, setShowModal] = useState(false);
  const [isSaving, setIsSaving] = useState(false);
  const [selectedStudent, setSelectedStudent] = useState('');
  const [selectedMonth, setSelectedMonth] = useState(new Date().getMonth() + 1);
  const [selectedYear, setSelectedYear] = useState(new Date().getFullYear());
  const [paymentAmount, setPaymentAmount] = useState(0);

  const fetchData = useCallback(async () => {
    try {
      const studentsResponse = await api.get('/api/students');
      setStudents(studentsResponse.data);

      const paymentsResponse = await api.get('/api/payments', {
        params: { year: selectedYear, month: selectedMonth },
      });
      setPayments(paymentsResponse.data);
      setError('');
    } catch (err) {
      setError(getErrorMessage(err, 'Erro ao carregar dados'));
    } finally {
      setIsLoading(false);
    }
  }, [selectedMonth, selectedYear]);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- carga de dados: o estado só muda depois do await, com a resposta
    fetchData();
  }, [fetchData]);

  const retry = () => {
    setError('');
    fetchData();
  };

  const handleRegisterPayment = async (e: React.FormEvent) => {
    e.preventDefault();
    setIsSaving(true);
    try {
      await api.post('/api/payments/register', {
        studentId: selectedStudent,
        year: selectedYear,
        month: selectedMonth,
        amount: paymentAmount,
        paymentMethod: 'Dinheiro',
      });
      setShowModal(false);
      toast.success('Pagamento registrado.');
      fetchData();
    } catch (err) {
      toast.error(getErrorMessage(err, 'Erro ao registrar pagamento'));
    } finally {
      setIsSaving(false);
    }
  };

  const expected = payments.reduce((sum, p) => sum + p.amount, 0);
  const received = payments.filter((p) => p.status === 'Paid').reduce((sum, p) => sum + (p.paidAmount || 0), 0);
  const pendingCount = payments.filter((p) => p.status === 'Pending').length;
  const overdueCount = payments.filter((p) => p.status === 'Overdue').length;

  return (
    <div className="space-y-6">
      <PageHeader
        eyebrow="Financeiro"
        title="Mensalidades"
        description="Pagamentos por competência e registro manual."
        actions={
          <Button onClick={() => setShowModal(true)}>
            <Plus className="h-4 w-4" strokeWidth={1.75} aria-hidden="true" />
            Registrar pagamento
          </Button>
        }
      />

      <Card padding="sm" className="flex flex-col gap-3 sm:flex-row sm:items-center">
        <span className="px-1 text-body-sm font-medium text-text-secondary">Competência</span>
        <div className="grid flex-1 grid-cols-[minmax(0,1fr)_120px] gap-3 sm:max-w-sm">
          <Select aria-label="Mês" value={selectedMonth} onChange={(e) => setSelectedMonth(Number(e.target.value))}>
            {MONTHS.map((name, i) => (
              <option key={name} value={i + 1}>
                {name}
              </option>
            ))}
          </Select>
          <Select aria-label="Ano" value={selectedYear} onChange={(e) => setSelectedYear(Number(e.target.value))}>
            {[2024, 2025, 2026].map((year) => (
              <option key={year} value={year}>
                {year}
              </option>
            ))}
          </Select>
        </div>
      </Card>

      {isLoading ? (
        <PageSkeleton stats={4} rows={4} label="Carregando pagamentos" />
      ) : error ? (
        <ErrorMessage message={error} onRetry={retry} />
      ) : (
        <>
          <section aria-label="Resumo da competência" className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <StatCard label="Total esperado" value={formatCurrency(expected)} icon={Receipt} tone="ink" />
            <StatCard label="Total recebido" value={formatCurrency(received)} icon={CircleCheck} tone="success" />
            <StatCard label="Pendentes" value={pendingCount} icon={Clock} tone="warning" />
            <StatCard label="Atrasados" value={overdueCount} icon={AlertTriangle} tone="error" />
          </section>

          {payments.length === 0 ? (
            <Card>
              <EmptyState icon={Receipt} title="Nenhum pagamento" message={`Nenhum registro para ${formatMonth(selectedMonth)}/${selectedYear}`} />
            </Card>
          ) : (
            <Card padding="none" className="divide-y divide-border-subtle/70 overflow-hidden">
              {payments.map((payment) => (
                <PaymentRow key={payment.id} payment={payment} title={payment.studentName} />
              ))}
            </Card>
          )}
        </>
      )}

      <Modal
        open={showModal}
        onClose={() => setShowModal(false)}
        title="Registrar pagamento"
        description="Registro manual de mensalidade recebida."
        size="sm"
        footer={
          <>
            <Button variant="secondary" onClick={() => setShowModal(false)} disabled={isSaving}>
              Cancelar
            </Button>
            <Button type="submit" form="registrar-pagamento" loading={isSaving}>
              Registrar
            </Button>
          </>
        }
      >
        <form id="registrar-pagamento" onSubmit={handleRegisterPayment} className="space-y-4">
          <Select
            label="Aluno"
            value={selectedStudent}
            onChange={(e) => {
              setSelectedStudent(e.target.value);
              const student = students.find((s) => s.id === e.target.value);
              setPaymentAmount(student?.monthlyAmount || 0);
            }}
            required
          >
            <option value="">Selecione um aluno</option>
            {students.map((student) => (
              <option key={student.id} value={student.id}>
                {student.name}
              </option>
            ))}
          </Select>
          <div className="grid grid-cols-2 gap-4">
            <Input label="Mês" type="number" value={String(selectedMonth)} onChange={(e) => setSelectedMonth(Number(e.target.value))} required />
            <Input label="Ano" type="number" value={String(selectedYear)} onChange={(e) => setSelectedYear(Number(e.target.value))} required />
          </div>
          <Input label="Valor" type="number" value={String(paymentAmount)} onChange={(e) => setPaymentAmount(Number(e.target.value))} required />
        </form>
      </Modal>
    </div>
  );
}
