# VittaNexo API - Documentação dos Endpoints

## Autenticação

### Login
```
POST /api/auth/login
Content-Type: application/json

{
  "username": "usuarioteste",
  "password": "senhateste"
}
```

**Resposta:**
```json
{
  "token": "eyJhbGciOiJIUzI1NiIs...",
  "user": {
    "id": "...",
    "username": "usuarioteste",
    "role": "Student",
    "isActive": true,
    "studentId": "..."
  }
}
```

---

## Alunos

### Listar todos os alunos (Admin)
```
GET /api/students?isActive=true
Authorization: Bearer <token>
```

### Obter aluno pelo ID
```
GET /api/students/{id}
Authorization: Bearer <token>
```

### Obter dados do aluno logado
```
GET /api/students/me
Authorization: Bearer <token>
```

### Criar aluno (Admin)
```
POST /api/students
Authorization: Bearer <token>

{
  "name": "João Silva",
  "email": "joao@email.com",
  "phone": "11999999999",
  "weeklyFrequency": 2,
  "monthlyAmount": 300.00,
  "dueDay": 10,
  "username": "joaoteste",
  "password": "senhateste"
}
```

### Atualizar aluno (Admin)
```
PUT /api/students/{id}
Authorization: Bearer <token>

{
  "name": "João Silva",
  "email": "joao@email.com",
  "phone": "11999999999",
  "weeklyFrequency": 3,
  "monthlyAmount": 350.00,
  "dueDay": 15,
  "isActive": true
}
```

### Desativar aluno (Admin)
```
DELETE /api/students/{id}
Authorization: Bearer <token>
```

### Ativar aluno (Admin)
```
POST /api/students/{id}/activate
Authorization: Bearer <token>
```

### Alunos com pendências (Admin)
```
GET /api/students/pending
Authorization: Bearer <token>
```

---

## Agendamentos

### Listar todos os agendamentos (Admin)
```
GET /api/schedulings?startDate=2024-01-01&endDate=2024-01-31
Authorization: Bearer <token>
```

### Listar agendamentos do aluno logado
```
GET /api/schedulings/my?startDate=2024-01-01&endDate=2024-01-31
Authorization: Bearer <token>
```

### Listar agendamentos de um aluno (Admin)
```
GET /api/schedulings/student/{studentId}?startDate=2024-01-01&endDate=2024-01-31
Authorization: Bearer <token>
```

### Obter agendamento pelo ID
```
GET /api/schedulings/{id}
Authorization: Bearer <token>
```

### Criar agendamento
```
POST /api/schedulings
Authorization: Bearer <token>

{
  "studentId": "uuid-do-aluno",
  "scheduledDate": "2024-01-15",
  "startTime": "10:00:00",
  "durationInMinutes": 60
}
```

### Criar agendamentos recorrentes
```
POST /api/schedulings/recurring
Authorization: Bearer <token>

{
  "studentId": "uuid-do-aluno",
  "dayOfWeek": 1,
  "startTime": "10:00:00",
  "durationInMinutes": 60,
  "startDate": "2024-01-15",
  "numberOfWeeks": 4
}
```

### Transferir agendamento
```
POST /api/schedulings/transfer
Authorization: Bearer <token>

{
  "schedulingId": "uuid-do-agendamento",
  "newDate": "2024-01-16",
  "newStartTime": "14:00:00"
}
```

### Cancelar agendamento
```
POST /api/schedulings/cancel
Authorization: Bearer <token>

{
  "schedulingId": "uuid-do-agendamento",
  "reason": "Motivo do cancelamento"
}
```

### Verificar se aluno pode agendar (Admin)
```
GET /api/schedulings/can-schedule/{studentId}
Authorization: Bearer <token>
```

---

## Pagamentos

### Listar todos os pagamentos (Admin)
```
GET /api/payments?year=2024&month=1&status=Pending
Authorization: Bearer <token>
```

### Obter pagamento pelo ID (Admin)
```
GET /api/payments/{id}
Authorization: Bearer <token>
```

### Listar pagamentos do aluno logado
```
GET /api/payments/my
Authorization: Bearer <token>
```

### Listar pagamentos de um aluno (Admin)
```
GET /api/payments/student/{studentId}
Authorization: Bearer <token>
```

### Obter pagamento específico (Admin)
```
GET /api/payments/student/{studentId}/{year}/{month}
Authorization: Bearer <token>
```

### Registrar pagamento (Admin)
```
POST /api/payments/register
Authorization: Bearer <token>

{
  "studentId": "uuid-do-aluno",
  "year": 2024,
  "month": 1,
  "amount": 300.00,
  "paymentMethod": "Dinheiro",
  "observation": "Observação opcional"
}
```

### Resumo financeiro (Admin)
```
GET /api/payments/summary
Authorization: Bearer <token>
```

### Gerar mensalidades (Admin)
```
POST /api/payments/generate/2024/1
Authorization: Bearer <token>
```

---

## Bloqueios de Horário

### Listar todos os bloqueios
```
GET /api/timeblocks?isActive=true
Authorization: Bearer <token>
```

### Obter bloqueio pelo ID
```
GET /api/timeblocks/{id}
Authorization: Bearer <token>
```

### Criar bloqueio
```
POST /api/timeblocks
Authorization: Bearer <token>

{
  "dayOfWeek": 1,
  "startTime": "12:00:00",
  "endTime": "13:00:00",
  "reason": "Almoço"
}
```

### Atualizar bloqueio
```
PUT /api/timeblocks/{id}
Authorization: Bearer <token>
```

### Desativar bloqueio
```
DELETE /api/timeblocks/{id}
Authorization: Bearer <token>
```

### Ativar bloqueio
```
POST /api/timeblocks/{id}/activate
Authorization: Bearer <token>
```

---

## Auditoria

### Listar logs de auditoria (Admin)
```
GET /api/audit?page=1&pageSize=50
Authorization: Bearer <token>
```

### Logs de uma entidade (Admin)
```
GET /api/audit/entity/Student/{entityId}
Authorization: Bearer <token>
```

### Logs de um usuário (Admin)
```
GET /api/audit/user/{userId}?page=1&pageSize=50
Authorization: Bearer <token>
```

### Logs por período (Admin)
```
GET /api/audit/date-range?startDate=2024-01-01&endDate=2024-01-31&page=1&pageSize=50
Authorization: Bearer <token>
```

---

## Códigos de Status

- `200` - Sucesso
- `201` - Criado
- `400` - Erro de validação
- `401` - Não autorizado
- `403` - Proibido (sem permissão)
- `404` - Não encontrado

## Códigos de Status de Pagamento

- `1` - Pending (Pendente)
- `2` - Paid (Pago)
- `3` - Overdue (Atrasado)
- `4` - Waived (Isento)

## Códigos de Status de Agendamento

- `1` - Scheduled (Agendado)
- `2` - Completed (Concluído)
- `3` - Cancelled (Cancelado)
- `4` - Transferred (Transferido)

## Dias da Semana

- `0` - Sunday
- `1` - Monday
- `2` - Tuesday
- `3` - Wednesday
- `4` - Thursday
- `5` - Friday
- `6` - Saturday

---

## Credenciais de Demonstração

**ADM (perfil `Admin`, dono da plataforma):**
- Usuário: `usuarioadm`
- Senha: `senhaadm`

**Cliente (perfil `Client`, Studio Demo):**
- Usuário: `clientedemo`
- Senha: `senhacliente`

**Aluno (perfil `Student`, Studio Demo):**
- Usuário: `usuarioteste`
- Senha: `senhateste`