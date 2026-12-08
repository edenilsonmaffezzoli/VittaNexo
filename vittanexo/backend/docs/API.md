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

### Listar todos os alunos (Cliente)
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

### Criar aluno (Cliente)
```
POST /api/students
Authorization: Bearer <token>

{
  "name": "João Silva",
  "email": "joao@email.com",
  "phone": "11999999999",
  "monthlyAmount": 300.00,
  "dueDay": 10,
  "username": "joaoteste",
  "password": "senhateste",
  "enrollments": [
    { "activityId": "uuid-do-pilates", "weeklyFrequency": 2 },
    { "activityId": "uuid-da-massagem", "weeklyFrequency": 1 }
  ]
}
```

`enrollments` é opcional. Vazio ou ausente, o Aluno fica sem Matrícula e não consegue agendar.

### Atualizar aluno (Cliente)
```
PUT /api/students/{id}
Authorization: Bearer <token>

{
  "name": "João Silva",
  "email": "joao@email.com",
  "phone": "11999999999",
  "monthlyAmount": 350.00,
  "dueDay": 15,
  "isActive": true,
  "enrollments": [
    { "activityId": "uuid-do-pilates", "weeklyFrequency": 3 }
  ]
}
```

O campo `weeklyFrequency` do Aluno não existe mais nos pedidos. A frequência fica em cada Matrícula.

**Matrículas (`enrollments`):**
- A lista enviada substitui as Matrículas atuais. Na edição, `enrollments` nulo mantém as Matrículas como estão.
- `weeklyFrequency` de 1 a 14. Fora disso: 400 "A frequência semanal deve ficar entre 1 e 14 aulas".
- A mesma Atividade duas vezes: 400 "A mesma atividade aparece mais de uma vez".
- Matrícula nova em Atividade inativa ou de outro Cliente: 400 "Escolha uma atividade ativa". Matrícula que já existia numa Atividade inativa pode continuar na lista.
- Remover uma Matrícula mantém as aulas futuras do Aluno nessa Atividade.

**Resposta (`StudentDto`):** além dos campos de antes, traz `enrollments`, com todas as Matrículas, inclusive em Atividades inativas:

```json
"enrollments": [
  {
    "activityId": "...",
    "activityName": "Pilates",
    "activityIsActive": true,
    "weeklyFrequency": 2,
    "usedThisWeek": 1,
    "remainingThisWeek": 1
  }
]
```

`weeklyFrequency`, `usedClassesThisWeek` e `remainingClassesThisWeek` do Aluno continuam na resposta, calculados pela soma das Matrículas em Atividades ativas. A semana vai de segunda a domingo no fuso America/Sao_Paulo.

### Desativar aluno (Cliente)
```
DELETE /api/students/{id}
Authorization: Bearer <token>
```

### Ativar aluno (Cliente)
```
POST /api/students/{id}/activate
Authorization: Bearer <token>
```

### Alunos com pendências (Cliente)
```
GET /api/students/pending
Authorization: Bearer <token>
```

---

## Agendamentos

Todo agendamento pertence a uma Atividade. Cada agendamento retornado (`SchedulingDto`) traz:

```json
{
  "id": "...",
  "studentId": "...",
  "studentName": "João Silva",
  "activityId": "...",
  "activityName": "Pilates",
  "professionalId": "...",
  "professionalName": "Ana Souza",
  "scheduledDate": "2026-12-14T00:00:00Z",
  "startTime": "10:00:00",
  "endTime": "11:00:00",
  "status": "Scheduled",
  "type": "Single"
}
```

`professionalId` e `professionalName` nulos significam "A definir". O Responsável é gravado na aula no momento da reserva ou da transferência.

### Listar todos os agendamentos (Cliente)
```
GET /api/schedulings?startDate=2024-01-01&endDate=2024-01-31&studentId=&activityId=&professionalId=
Authorization: Bearer <token>
```

`studentId`, `activityId` e `professionalId` são filtros opcionais. `professionalId` filtra pelo Responsável gravado na aula.

### Listar agendamentos do aluno logado
```
GET /api/schedulings/my?startDate=2024-01-01&endDate=2024-01-31
Authorization: Bearer <token>
```

### Listar agendamentos de um aluno (Cliente)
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
  "activityId": "uuid-da-atividade",
  "scheduledDate": "2024-01-15",
  "startTime": "10:00:00",
  "durationInMinutes": 60
}
```

`activityId` é obrigatório. Recusas com 400:

| Situação | Mensagem | Vale para |
|---|---|---|
| Atividade inativa | "Esta atividade está inativa" | Cliente e Aluno |
| Horário fora da grade da Atividade | "Este horário não está liberado na agenda" | Cliente e Aluno |
| Bloqueio do estúdio ou da Atividade | "Horário está bloqueado" | Cliente e Aluno |
| Aluno com acesso com pendência | "Aluno está com acesso bloqueado devido a pendências" | Aluno |
| Aluno sem Matrícula na Atividade | "Você não está matriculado nesta atividade" | Aluno |
| Limite da Matrícula na semana atingido | "Limite semanal de {Atividade} ({N} aulas) atingido" | Aluno |
| Aluno com aula sobreposta, em qualquer Atividade | "O aluno já tem aula neste horário" | Cliente e Aluno |
| Lotação do horário atingida (conta só a mesma Atividade) | "Horário lotado" | Aluno |

O Cliente agenda sem Matrícula, sem limite semanal e pode passar da lotação.

### Criar agendamentos recorrentes
```
POST /api/schedulings/recurring
Authorization: Bearer <token>

{
  "studentId": "uuid-do-aluno",
  "activityId": "uuid-da-atividade",
  "dayOfWeek": 1,
  "startTime": "10:00:00",
  "durationInMinutes": 60,
  "startDate": "2024-01-15",
  "numberOfWeeks": 4
}
```

`activityId` é obrigatório. Cada ocorrência passa pelas mesmas regras do agendamento avulso.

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

A aula fica na mesma Atividade. O novo dia e horário precisam ser um horário da grade dessa Atividade, e a aula passa a ter o Responsável do novo horário. Quando o Aluno transfere para outra semana, vale o limite da Matrícula na nova semana.

### Cancelar agendamento
```
POST /api/schedulings/cancel
Authorization: Bearer <token>

{
  "schedulingId": "uuid-do-agendamento",
  "reason": "Motivo do cancelamento"
}
```

### Verificar se aluno pode agendar (Cliente)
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

## Atividades

Serviços do estúdio (por exemplo Pilates, Massagem). Cadastro e edição só pelo perfil Cliente; o Aluno só usa `GET /api/activities/mine`; o ADM recebe 403. Não existe rota de exclusão. Atividade de outro Cliente responde 404.

### Listar atividades (Cliente)
```
GET /api/activities?active=true
Authorization: Bearer <token>
```

`active` é opcional. Cada item (`ActivityDto`):

```json
{
  "id": "...",
  "name": "Pilates",
  "description": null,
  "defaultDurationMinutes": 60,
  "defaultCapacity": 4,
  "defaultProfessionalId": null,
  "defaultProfessionalName": null,
  "isActive": true,
  "slotCount": 12,
  "enrolledStudents": 18,
  "createdAt": "...",
  "updatedAt": null
}
```

`slotCount` é a quantidade de horários da grade. `enrolledStudents` conta os Alunos ativos matriculados. `defaultProfessionalName` nulo significa "A definir".

### Obter atividade pelo ID (Cliente)
```
GET /api/activities/{id}
Authorization: Bearer <token>
```

### Criar atividade (Cliente)
```
POST /api/activities
Authorization: Bearer <token>

{
  "name": "Massagem",
  "description": "Massagem relaxante",
  "defaultDurationMinutes": 50,
  "defaultCapacity": 1,
  "defaultProfessionalId": "uuid-do-profissional"
}
```

A Atividade nasce ativa. `description` e `defaultProfessionalId` são opcionais. Recusas com 400:

| Situação | Mensagem |
|---|---|
| Nome vazio ou com mais de 100 caracteres | "Informe o nome da atividade (até 100 caracteres)" |
| Descrição com mais de 500 caracteres | "A descrição deve ter no máximo 500 caracteres" |
| Duração fora de 5 a 480 minutos | "A duração padrão deve ficar entre 5 e 480 minutos" |
| Lotação fora de 1 a 500 | "A lotação padrão deve ficar entre 1 e 500 pessoas" |
| Nome repetido no estúdio (sem diferenciar maiúsculas, minúsculas e espaços nas pontas) | "Já existe uma atividade com este nome" |
| Responsável padrão inativo ou de outro Cliente | "Escolha um profissional ativo" |

### Atualizar atividade (Cliente)
```
PUT /api/activities/{id}
Authorization: Bearer <token>
```

Mesmo corpo e mesmas validações da criação. Ao trocar o Responsável padrão:
- se o novo Responsável já atende outro horário sobreposto no mesmo dia da semana, em qualquer Atividade, a troca é recusada com 400 e uma mensagem como "Ana já é responsável por Massagem 18:30–19:20 na segunda-feira";
- as aulas futuras não canceladas dos horários sem Responsável próprio passam para o novo Responsável. Aulas passadas e canceladas não mudam. A troca fica na auditoria com a quantidade de aulas alteradas.

### Prévia da troca do Responsável padrão (Cliente)
```
GET /api/activities/{id}/professional-change-preview?professionalId=uuid-do-profissional
Authorization: Bearer <token>
```

Responde `{ "affectedBookings": 3 }`: quantas aulas futuras passariam para o Profissional informado. Sem `professionalId`, calcula a troca para "A definir". Não grava nada.

### Desativar e reativar atividade (Cliente)
```
POST /api/activities/{id}/deactivate
POST /api/activities/{id}/activate
Authorization: Bearer <token>
```

Desativar mantém a Atividade, os horários, as Matrículas e as aulas marcadas. Enquanto estiver inativa, novos agendamentos e novos horários nela respondem 400 "Esta atividade está inativa".

### Minhas atividades (Aluno)
```
GET /api/activities/mine
Authorization: Bearer <token>
```

Atividades ativas em que o Aluno logado tem Matrícula:

```json
[
  {
    "activityId": "...",
    "activityName": "Pilates",
    "description": null,
    "defaultDurationMinutes": 60,
    "weeklyFrequency": 2,
    "usedThisWeek": 1,
    "remainingThisWeek": 1
  }
]
```

Lista vazia: o Aluno não tem Matrícula em Atividade ativa e não consegue agendar.

---

## Profissionais

Pessoas que executam os atendimentos. Não têm login. Todas as rotas são do perfil Cliente; o Aluno e o ADM recebem 403. Não existe rota de exclusão. Profissional de outro Cliente responde 404.

### Listar profissionais
```
GET /api/professionals?active=true
Authorization: Bearer <token>
```

Cada item (`ProfessionalDto`) traz `id`, `name`, `phone`, `email`, `isActive`, `createdAt`, `updatedAt`, `activities` (Atividades ativas em que é Responsável padrão, com `id` e `name`) e `slotCount` (horários de Atividades ativas em que é Responsável próprio).

### Obter profissional pelo ID
```
GET /api/professionals/{id}
Authorization: Bearer <token>
```

### Criar profissional
```
POST /api/professionals
Authorization: Bearer <token>

{
  "name": "Ana Souza",
  "phone": "11999999999",
  "email": "ana@email.com"
}
```

O Profissional nasce ativo. `phone` e `email` são opcionais. Recusas com 400:

| Situação | Mensagem |
|---|---|
| Nome vazio ou com mais de 200 caracteres | "Informe o nome do profissional (até 200 caracteres)" |
| E-mail fora do formato | "Informe um e-mail válido" |
| Telefone com mais de 20 caracteres | "O telefone deve ter no máximo 20 caracteres" |
| Nome repetido no estúdio (sem diferenciar maiúsculas, minúsculas e espaços nas pontas) | "Já existe um profissional com este nome" |

### Atualizar profissional
```
PUT /api/professionals/{id}
Authorization: Bearer <token>
```

Mesmo corpo e mesmas validações da criação.

### Desativar e reativar profissional
```
POST /api/professionals/{id}/deactivate
POST /api/professionals/{id}/activate
Authorization: Bearer <token>
```

A desativação é recusada com 400 enquanto o Profissional for Responsável padrão de uma Atividade ativa ou Responsável próprio de um horário de Atividade ativa. A mensagem começa com "Este profissional é responsável por: ", lista esses vínculos e termina com ". Troque o responsável antes de desativar.". Desativado, ele continua nas aulas em que foi Responsável. Reativado, volta a poder ser escolhido.

---

## Grade de horários

Cada horário da grade pertence a uma Atividade e pode ter lotação e Responsável próprios. Sem eles, valem a lotação padrão e o Responsável padrão da Atividade.

### Grade de uma atividade (Cliente)
```
GET /api/availableslots?activityId=uuid-da-atividade
Authorization: Bearer <token>
```

`activityId` é obrigatório (sem ele: 400 "Informe a atividade"). Atividade de outro Cliente: 404. A resposta traz a Atividade e os horários:

```json
{
  "activity": {
    "id": "...",
    "name": "Pilates",
    "defaultDurationMinutes": 60,
    "defaultCapacity": 4,
    "defaultProfessionalId": null,
    "defaultProfessionalName": null,
    "isActive": true
  },
  "slots": [
    {
      "id": "...",
      "activityId": "...",
      "dayOfWeek": 1,
      "startTime": "08:00:00",
      "endTime": "09:00:00",
      "capacity": null,
      "effectiveCapacity": 4,
      "professionalId": null,
      "effectiveProfessionalId": null,
      "professionalName": null,
      "futureBookings": 3,
      "maxOccupancy": 2,
      "overCapacityDays": 0
    }
  ]
}
```

`capacity` e `professionalId` são os valores próprios do horário (nulos quando usam o padrão). `effectiveCapacity` e `effectiveProfessionalId` são os que valem. `futureBookings`, `maxOccupancy` e `overCapacityDays` contam só as aulas futuras da mesma Atividade.

### Criar horário (Cliente)
```
POST /api/availableslots
Authorization: Bearer <token>

{
  "activityId": "uuid-da-atividade",
  "dayOfWeek": 1,
  "startTime": "08:00:00",
  "endTime": "09:00:00",
  "capacity": null,
  "professionalId": null
}
```

Recusas com 400:

| Situação | Mensagem |
|---|---|
| Atividade inativa | "Esta atividade está inativa" |
| Fim antes do início ou depois da meia-noite | "O horário de fim precisa ser depois do início, no mesmo dia" |
| Lotação própria fora de 1 a 500 | "A lotação do horário deve ficar entre 1 e 500 pessoas" |
| Responsável próprio inativo ou de outro Cliente | "Escolha um profissional ativo" |
| Sobreposição com outro horário da mesma Atividade no mesmo dia | "Já existe o horário 08:00–09:00 de Pilates neste dia, que se sobrepõe a este" |
| Responsável efetivo já atende outro horário sobreposto, em qualquer Atividade | "Ana já é responsável por Massagem 08:30–09:20 na segunda-feira" |

Horários de Atividades diferentes podem se sobrepor quando não têm o mesmo Responsável.

### Atualizar horário (Cliente)
```
PUT /api/availableslots/{id}
Authorization: Bearer <token>
```

Mesmo corpo e mesmas validações da criação. A Atividade do horário não muda (400 "Não é possível mudar a atividade de um horário. Crie um horário novo na outra atividade."). As aulas marcadas são mantidas. Ao trocar o Responsável próprio, as aulas futuras não canceladas da mesma Atividade, no mesmo dia da semana e no mesmo intervalo, passam para o novo Responsável. A troca fica na auditoria com a quantidade de aulas alteradas.

### Prévia da troca do Responsável do horário (Cliente)
```
GET /api/availableslots/{id}/professional-change-preview?professionalId=uuid-do-profissional
Authorization: Bearer <token>
```

Responde `{ "affectedBookings": 2 }`. Sem `professionalId`, calcula a volta para o Responsável padrão da Atividade. Não grava nada.

### Remover horário (Cliente)
```
DELETE /api/availableslots/{id}
Authorization: Bearer <token>
```

As aulas já marcadas no horário são mantidas.

### Horários de uma data (Cliente e Aluno)
```
GET /api/availableslots/day?date=2026-12-14&activityId=uuid-da-atividade
Authorization: Bearer <token>
```

`activityId` é obrigatório (sem ele: 400 "Informe a atividade"). O Aluno sem Matrícula na Atividade recebe 400 "Você não está matriculado nesta atividade". Cada horário traz `id`, `startTime`, `endTime`, `capacity`, `booked`, `remaining`, `isPast`, `isBlocked`, `bookedByMe`, `available`, `professionalId` e `professionalName`. As vagas contam só os agendamentos não cancelados da mesma Atividade. `isBlocked` considera os Bloqueios do estúdio inteiro e os da Atividade.

### Rota removida
`PUT /api/availableslots/default-capacity` não existe mais. A lotação padrão fica em cada Atividade (`defaultCapacity`).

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
  "activityId": null,
  "dayOfWeek": 1,
  "startTime": "12:00:00",
  "endTime": "13:00:00",
  "reason": "Almoço"
}
```

`activityId` é opcional. Nulo, o Bloqueio vale para todas as Atividades do estúdio. Com uma Atividade, vale só para ela. Atividade de outro Cliente: 400 "Escolha uma atividade do estúdio". A resposta (`TimeBlockDto`) traz `activityId` e `activityName` (nulos no Bloqueio do estúdio inteiro).

### Atualizar bloqueio
```
PUT /api/timeblocks/{id}
Authorization: Bearer <token>
```

Mesmo corpo e mesmas regras da criação.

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