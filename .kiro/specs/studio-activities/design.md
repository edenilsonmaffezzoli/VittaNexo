# Design Document — Atividades, Profissionais e Matrículas

## Overview

A agenda de cada Cliente passa a ser dividida por **Atividade**. Cada Horário da grade semanal, cada agendamento e cada série de agendamento pertence a uma Atividade. Cada Atividade tem a sua lotação e a sua duração padrão e um Responsável padrão. Os Profissionais são um cadastro novo, sem login. O limite semanal do Aluno deixa de ser um número único e passa a valer por Matrícula, uma para cada Atividade contratada.

A mudança aproveita a estrutura que já existe:

- **Separação por Cliente:** `ITenantOwned` com filtro global do EF Core.
- **Regras centralizadas:** as regras de lotação ficam no `SlotCapacity` e as de agendamento no `SchedulingService`.
- **Telas existentes:** a grade de Horários e a folha de agendamento ganham a escolha de Atividade.

### Decisões principais

| ID | Decisão | Motivo |
|---|---|---|
| T-1 | Entidades novas `Activity`, `Professional` e `StudentActivity` (Matrícula), todas `ITenantOwned`. | Reaproveita o isolamento por Cliente já testado (Propriedade 1 da especificação client-management). |
| T-2 | `ActivityId` obrigatório em `AvailableSlots`, `Schedulings` e `SchedulingSeries`. `ActivityId` opcional em `TimeBlocks` (nulo = estúdio inteiro). | Cada aula sabe a sua Atividade sem depender de cruzar com a grade, que pode mudar. |
| T-3 | `Scheduling.ProfessionalId` guarda o Responsável vigente no momento da reserva. A troca de Responsável atualiza só as Aulas_Futuras daquele Horário. | O histórico continua mostrando quem atendeu de fato, e as aulas marcadas acompanham o novo Profissional. |
| T-4 | O conflito de Responsável é checado na **grade**, ao salvar Horários e ao trocar o Responsável padrão da Atividade, e não a cada reserva. | Como cada reserva herda o Responsável de um Horário válido, a grade sem conflitos já garante que o Profissional não fica em dois lugares ao mesmo tempo. É uma checagem só, no momento em que o Cliente edita. |
| T-5 | A sobreposição de Horários só é recusada dentro da mesma Atividade. Atividades diferentes podem ocupar o mesmo horário, por exemplo Pilates e Massagem em salas diferentes. | Pedido do usuário: cada Atividade tem a sua agenda. |
| T-6 | A lotação e a contagem de ocupação são calculadas por Atividade. `CountActiveInWindowAsync` ganha o parâmetro `activityId`. | Uma aula de Massagem não ocupa vaga do Pilates. |
| T-7 | A sobreposição de aulas do próprio Aluno continua valendo entre todas as Atividades. | O Aluno não pode estar em dois atendimentos ao mesmo tempo. |
| T-8 | `Students.WeeklyFrequency` e `Clients.DefaultSlotCapacity` são removidos depois que a migração copia os valores para as Matrículas e para a Atividade "Pilates". `StudentDto.WeeklyFrequency` e as aulas usadas e restantes passam a ser a soma das Matrículas em Atividades ativas. | Evita duas fontes para a mesma regra. A soma mantém funcionando as telas que hoje usam esses campos. |
| T-9 | Funções puras de regra em `ActivityRules`: `EffectiveCapacity`, `EffectiveProfessional`, `FindGridConflict`, `IsBlocked` e `AffectedFutureBookings`. | Permitem testar as propriedades sem banco e deixam os serviços simples. |
| T-10 | Novas Atividades e Profissionais não têm limite de quantidade por Cliente. | O pedido não fala em limite, e o plano limita só alunos. |

## Architecture

```mermaid
flowchart LR
  subgraph Portal
    PA[Atividades]
    PP[Profissionais]
    PS[Alunos + Matrículas]
    PG[Horários por Atividade]
    PB[Agendar: Atividade → dia → horário]
    PAG[Agenda com Atividade/Responsável e filtros]
  end
  subgraph App
    AG[Horários por Atividade]
    AB[Agendar: Atividade → dia → horário]
    AH[Início: uso por Matrícula]
  end
  subgraph API
    AC[ActivitiesController]
    PC[ProfessionalsController]
    SC[Students / AvailableSlots / TimeBlocks / Schedulings]
    AR[ActivityRules - funções puras]
    SV[ActivityService, ProfessionalService,<br/>StudentService, AvailableSlotService, SchedulingService]
    DB[(EF Core + filtro por ClientId)]
  end
  Portal --> AC & PC & SC
  App --> SC & AC
  AC & PC & SC --> SV --> AR
  SV --> DB
```

Fluxo de uma reserva do Aluno:

```mermaid
sequenceDiagram
  participant A as Aluno
  participant API
  A->>API: GET /api/activities/mine
  API-->>A: Atividades ativas com Matrícula + restantes na semana
  A->>API: GET /api/availableslots/day?date&activityId
  API-->>A: Horários da Atividade com vagas (contagem só da Atividade)
  A->>API: POST /api/schedulings {activityId, date, startTime, duration}
  API->>API: Atividade ativa? Horário da Atividade? Bloqueio global/da Atividade?
  API->>API: Matrícula? limite semanal da Matrícula? sobreposição do Aluno? lotação da Atividade?
  API-->>A: 201 com activityName e professionalName
```

## Components and Interfaces

### Domínio

- **`Activity`**: Id, ClientId, Name (100), Description (500, opcional), DefaultDurationMinutes, DefaultCapacity, DefaultProfessionalId (opcional), IsActive, CreatedAt, UpdatedAt. Constantes de limite: duração de 5 a 480 e lotação de 1 a 500.
- **`Professional`**: Id, ClientId, Name (200), Phone (20, opcional), Email (200, opcional), IsActive, CreatedAt, UpdatedAt.
- **`StudentActivity`**: Id, ClientId, StudentId, ActivityId, WeeklyFrequency (1 a 14), CreatedAt.
- **`AvailableSlot`**: + ActivityId, + ProfessionalId (opcional).
- **`TimeBlock`**: + ActivityId (opcional).
- **`Scheduling`**: + ActivityId, + ProfessionalId (opcional).
- **`SchedulingSeries`**: + ActivityId.
- **`Student`**: − WeeklyFrequency, + Enrollments.
- **`Client`**: − DefaultSlotCapacity.

### Regras puras (`VittaNexo.Application/Services/ActivityRules.cs`)

- **`EffectiveCapacity(slot, activity)`**: `slot.Capacity ?? activity.DefaultCapacity`.
- **`EffectiveProfessional(slot, activity)`**: `slot.ProfessionalId ?? activity.DefaultProfessionalId`.
- **`FindGridConflict(candidate, slots, activities)`**: devolve o primeiro conflito ou nulo. Há conflito quando, no mesmo dia da semana e com intervalo sobreposto:
  - outro Horário é da mesma Atividade; ou
  - outro Horário, de qualquer Atividade, tem o mesmo Responsável efetivo não nulo.

  O candidato é ignorado na lista quando é uma edição. A mesma função valida a troca do Responsável padrão: ela recalcula os Horários dessa Atividade sem Responsável próprio, já com o novo padrão.
- **`IsBlocked(slot, blocks)`**: verdadeiro quando existe Bloqueio ativo no mesmo dia da semana, sobreposto, com `ActivityId` nulo ou igual ao do Horário.
- **`AffectedFutureBookings(bookings, activityId, dayOfWeek, start, end, today)`**: devolve os agendamentos não cancelados da Atividade, no mesmo dia da semana e no mesmo intervalo, com data igual ou posterior a `today`.
- **`WeeklyUsage(bookings, studentId, activityId, weekStart)`**: quantidade de agendamentos não cancelados do Aluno na Atividade dentro da Semana.

### Serviços

- **`ActivityService`**: lista com contagens de Horários e de Alunos matriculados, cadastro, edição, ativação e desativação.
  - Valida nome, intervalos, nome único e Responsável ativo.
  - Na troca do Responsável padrão, valida a grade com `FindGridConflict`, atualiza as Aulas_Futuras dos Horários sem Responsável próprio e audita.
  - `GetMineAsync(studentId)` devolve as Matrículas do Aluno em Atividades ativas, com as aulas usadas e restantes na Semana.
- **`ProfessionalService`**: lista com as Atividades em que é Responsável, cadastro, edição, ativação e desativação. A desativação é recusada com a lista de vínculos do critério 2.5.
- **`StudentService`**: `CreateStudentRequest` e `UpdateStudentRequest` ganham `Enrollments: [{ activityId, weeklyFrequency }]`.
  - Na edição, as Matrículas são substituídas pela lista enviada (3.1 a 3.5) e a mudança é auditada.
  - `StudentDto` ganha `Enrollments: [{ activityId, activityName, activityIsActive, weeklyFrequency, usedThisWeek, remainingThisWeek }]`. Os totais antigos passam a ser a soma das Matrículas em Atividades ativas.
- **`AvailableSlotService`**:
  - **Grade:** `GetGridAsync(activityId)` devolve `{ activity, slots }`. Cada Horário traz `effectiveCapacity`, `professionalId`, `effectiveProfessionalId`, `professionalName` e os avisos atuais.
  - **Criação e edição:** exigem Atividade ativa e Responsável ativo e passam pelo `FindGridConflict`. Quando o Responsável efetivo muda, atualizam as `AffectedFutureBookings`.
  - **Dia:** `GetDayAsync(date, activityId, studentId)` conta a ocupação só da Atividade e usa o `IsBlocked` com o escopo da Atividade.
  - **Prévia da troca:** `PreviewProfessionalChangeAsync` devolve quantas Aulas_Futuras serão alteradas, para o aviso do Portal (5.4).
  - O endpoint `default-capacity` do Cliente é removido. A lotação padrão é editada na Atividade.
- **`SchedulingService`**: `CreateSchedulingRequest` e `RecurringSchedulingRequest` ganham `activityId`. A ordem das validações é:
  1. Atividade ativa.
  2. Horário da Atividade.
  3. Bloqueio.
  4. Pendência financeira (como hoje).
  5. Matrícula e limite semanal da Matrícula, só para o Aluno.
  6. Sobreposição do Aluno em qualquer Atividade.
  7. Lotação da Atividade, só para o Aluno.

  O agendamento grava `ActivityId` e `ProfessionalId = EffectiveProfessional`. A transferência mantém a Atividade e grava o Responsável do novo Horário. `SchedulingDto` ganha `activityId`, `activityName`, `professionalId` e `professionalName`.
- **`TimeBlocksController`**: `CreateTimeBlockRequest` ganha `activityId` opcional, validado no Cliente.

### Endpoints

| Método e rota | Perfil | Uso | Requisitos |
|---|---|---|---|
| `GET /api/activities?active=` | Client | lista com contagens | 11.2 |
| `GET /api/activities/{id}` | Client | detalhe | 1.7 |
| `POST /api/activities` / `PUT /api/activities/{id}` | Client | cadastro e edição | 1.1–1.7, 4.9, 5.2 |
| `POST /api/activities/{id}/deactivate` e `/activate` | Client | situação | 1.8–1.10 |
| `GET /api/activities/{id}/professional-change-preview?professionalId=` | Client | Aulas_Futuras afetadas pela troca do padrão | 5.4 |
| `GET /api/activities/mine` | Student | Atividades com Matrícula e uso na semana | 7.1, 9.5, 9.6 |
| `GET /api/professionals?active=` | Client | lista com Atividades em que é Responsável | 11.3 |
| `POST /api/professionals` / `PUT /api/professionals/{id}` | Client | cadastro e edição | 2.1–2.4 |
| `POST /api/professionals/{id}/deactivate` e `/activate` | Client | situação | 2.5–2.7 |
| `GET /api/availableslots?activityId=` | Client | grade da Atividade | 4.11–4.14 |
| `POST /api/availableslots` / `PUT /api/availableslots/{id}` | Client | com `activityId` e `professionalId` | 4.1–4.10, 5.1 |
| `GET /api/availableslots/{id}/professional-change-preview?professionalId=` | Client | Aulas_Futuras afetadas | 5.4 |
| `GET /api/availableslots/day?date=&activityId=` | Client, Student | horários do dia de uma Atividade | 7.2, 7.3 |
| `GET /api/schedulings?startDate&endDate&activityId&professionalId` | Client | agenda geral com filtros | 9.4 |
| `POST /api/schedulings`, `/recurring`, `/transfer` | Client, Student | com `activityId` | 7.4–7.9, 8.1–8.4 |
| `POST /api/timeblocks` / `PUT /api/timeblocks/{id}` | Client | com `activityId` opcional | 6.1–6.3 |
| `PUT /api/availableslots/default-capacity` | — | removido | T-8 |

### Portal

- **Menu do Cliente (11.1):** Painel, Agenda geral, Horários, Atividades, Profissionais, Alunos, Financeiro, Perfil.
- **`Activities` (`/activities`):** tabela no desktop e lista no celular (11.2). O modal de cadastro e edição tem nome, descrição, duração, lotação e Responsável padrão. Ao trocar o padrão, o modal chama a prévia e pede confirmação com a quantidade de aulas (5.4). A desativação usa o `ConfirmDialog` (11.4).
- **`Professionals` (`/professionals`):** lista com as Atividades em que é Responsável (11.3) e modal de cadastro e edição. Uma recusa de desativação mostra a mensagem da API com os vínculos.
- **`ClientStudents`:**
  - o formulário tem a seção "Atividades", com uma caixa por Atividade ativa e o campo de frequência (3.8);
  - as Matrículas em Atividades inativas aparecem em modo só leitura, com um botão para remover;
  - a coluna "Frequência" passa a mostrar as Atividades, por exemplo "Pilates 2x · Massagem 1x".
- **`AdminSlots` (Horários):**
  - seletor de Atividade, guardado na URL `?atividade=` (4.11);
  - o formulário sugere o fim com a Duração_Padrão (4.2) e ganha o campo Responsável, com o padrão da Atividade como opção "Padrão da atividade (Nome)";
  - cada linha mostra a lotação, o Responsável e as aulas (4.13);
  - com Aulas_Futuras afetadas, a troca de Responsável mostra o aviso em linha e pede o segundo clique (5.4);
  - sem Atividade ativa, a tela mostra um aviso com o atalho para cadastrar (11.5).
- **`ScheduleClassModal` (Aluno):**
  - o primeiro passo é a Atividade: chips com as Atividades de `/api/activities/mine` e as aulas restantes na semana;
  - depois vêm a data e os horários, com o nome do Responsável em cada horário (7.10);
  - sem Matrícula, a tela mostra a mensagem do 7.12.
- **Agenda:**
  - `ScheduleItem` mostra a Atividade e o Responsável (9.2);
  - a agenda geral do Cliente ganha filtros de Atividade e de Profissional (9.4);
  - o Início do Aluno troca o cartão "Aulas nesta semana" por um cartão por Matrícula (9.5).
- **Detalhe do Cliente (ADM):** a linha "Lotação padrão dos horários" sai do cartão Plano e uso (T-8).

### App

- **Horários (Cliente):** chips de Atividade no topo, Responsável no formulário e o mesmo aviso de troca (4.3, 4.12).
- **Folha de agendamento:** chips de Atividade, depois dia e horário (7.11). Sem Matrícula, mostra a mensagem do 7.13.
- **Agenda:** mostra a Atividade e o Responsável (9.3).
- **Início do Aluno:** um cartão por Matrícula (9.6).
- **Sem cadastros no App:** Atividades, Profissionais e Matrículas não têm tela no App (11.6).

## Data Models

```mermaid
erDiagram
  Clients ||--o{ Activities : possui
  Clients ||--o{ Professionals : possui
  Activities }o--o| Professionals : "responsável padrão"
  Activities ||--o{ AvailableSlots : grade
  AvailableSlots }o--o| Professionals : "responsável próprio"
  Activities ||--o{ StudentActivities : matrículas
  Students ||--o{ StudentActivities : matrículas
  Activities ||--o{ Schedulings : aulas
  Schedulings }o--o| Professionals : "responsável gravado"
  Activities ||--o{ SchedulingSeries : séries
  Activities |o--o{ TimeBlocks : "bloqueio (nulo = estúdio)"
```

**Índices e restrições:**
- **Activities:** índice em `(ClientId, IsActive)`. Check `DefaultDurationMinutes` 5–480 e `DefaultCapacity` 1–500. FK `DefaultProfessionalId` → Professionals, Restrict.
- **Professionals:** índice em `(ClientId, IsActive)`.
- **StudentActivities:** índice único `(StudentId, ActivityId)`. Check `WeeklyFrequency` 1–14. FKs Restrict.
- **AvailableSlots:** índice `(ClientId, ActivityId, DayOfWeek, StartTime)` no lugar de `(ClientId, DayOfWeek, StartTime)`. Índice em `ProfessionalId`.
- **Schedulings:** índice `(ClientId, ActivityId, ScheduledDate)` e índice em `ProfessionalId`.
- **TimeBlocks** e **SchedulingSeries:** FK `ActivityId` (nulo permitido em TimeBlocks).
- **Nomes únicos por Cliente:** a unicidade de nome de Atividade e de Profissional é validada no serviço, pela forma normalizada (trim e minúsculas). O índice não diferencia maiúsculas, então a validação fica no serviço.

### Migração `AddActivities`

1. Cria `Activities`, `Professionals` e `StudentActivities`.
2. Adiciona as colunas novas nas tabelas existentes, todas aceitando nulo por enquanto.
3. Para cada Cliente existente, insere a Atividade "Pilates" com um Id gerado pelo banco (`gen_random_uuid()`). Ela fica ativa, com 60 minutos, `DefaultCapacity = Clients.DefaultSlotCapacity` limitado a 1–500 e sem Responsável.
4. Preenche `ActivityId` de `AvailableSlots`, `Schedulings` e `SchedulingSeries` com o "Pilates" do mesmo `ClientId`. Os `TimeBlocks` ficam com `ActivityId` nulo (12.3).
5. Insere uma `StudentActivities` por Aluno, no "Pilates" do Cliente, com `LEAST(14, GREATEST(1, WeeklyFrequency))` (12.4).
6. Torna `ActivityId` obrigatório em `AvailableSlots`, `Schedulings` e `SchedulingSeries`, cria FKs e índices e remove `Students.WeeklyFrequency` e `Clients.DefaultSlotCapacity` (T-8).
7. O `Down` recria as colunas removidas com os valores do "Pilates" e das Matrículas, em vez de valores padrão, e depois remove o resto.

O seed (`DemoDataSeeder`) garante o "Pilates" do Studio Demo e a Matrícula do `usuarioteste` com 2 aulas por semana (12.6).

Antes do push, a migração é testada numa cópia local do Supabase feita com um `pg_dump` novo, como na entrega anterior.

## Error Handling

- **Regras de negócio:** continuam como `InvalidOperationException` convertidas em 400 `{ message }` nos controllers, com as mensagens dos requisitos.
- **Registros de outro Cliente:** o filtro global faz a busca não encontrar nada, e a API responde 404 ou 400 "Escolha uma atividade ativa", conforme o requisito.
- **Conflito de grade:** a mensagem diz o tipo de conflito. Com outro Horário da mesma Atividade: "Já existe o horário 18:00–19:00 de Pilates neste dia, que se sobrepõe a este". Com o Responsável: "Ana já é responsável por Massagem 18:30–19:20 neste dia".
- **Profissional com vínculos:** a recusa de desativação lista no máximo 5 vínculos e, se houver mais, termina com "e mais N".
- **Portal e App:** mostram a mensagem da API no campo correspondente ou num `Alert`, como nas telas atuais.

## Testing Strategy

- **Propriedades (FsCheck.Xunit 3.6.0, `MaxTest = 200`):** um teste por propriedade do design, chamando as funções puras de `ActivityRules` e os serviços com EF InMemory, como nos testes atuais. Os nomes referenciam a propriedade.
- **Exemplos (xUnit + Moq/InMemory):**
  - validações e limites de Atividade, Profissional e Matrícula;
  - desativações e a recusa com vínculos;
  - ordem das validações da reserva e dispensas do Cliente;
  - recorrência e transferência;
  - campos novos no `SchedulingDto` e no `StudentDto`;
  - entradas de auditoria.
- **Integração (WebApplicationFactory existente):**
  - os perfis nas rotas novas, estendendo o `RoleAccessTests`. Os testes por reflexão já exigem que todo controller seja classificado;
  - a ausência de rota de exclusão;
  - o isolamento das entidades novas, estendendo o teste de isolamento com Atividades, Profissionais e Matrículas.
- **Testes existentes:** os de agendamento, grade e aluno são ajustados para o `activityId`.
- **Migração:** aplicada numa cópia local do Supabase e num banco vazio, com contagens antes e depois e conferência do "Pilates", das Matrículas e das colunas removidas (12.1–12.5). Depois sobe a API com o seed (12.6).
- **Navegador (Playwright com Edge), Portal e App em Expo web:**
  - **Cadastros:** Atividades, Profissionais (com desativação recusada) e Matrículas no Aluno.
  - **Grade:** grade por Atividade com sugestão de duração, conflito de Responsável e aviso de troca.
  - **Bloqueio:** um bloqueio de uma Atividade só.
  - **Aluno:** escolha da Atividade, mensagem sem Matrícula e limite por Atividade.
  - **Agenda:** Atividade e Responsável em cada aula e filtros da agenda geral.
  - Capturas em 390, 768 e 1440 px.

## Correctness Properties

### Property 1: Grade sem sobreposição na mesma Atividade nem Profissional em dois lugares

Para qualquer conjunto de Atividades com Responsável padrão opcional e para qualquer sequência aleatória de operações do Cliente sobre a grade (criar Horário, editar Horário, trocar o Responsável próprio, trocar o Responsável padrão da Atividade), depois de cada operação aceita não existem dois Horários no mesmo dia da semana com intervalos sobrepostos que sejam da mesma Atividade ou que tenham o mesmo Responsável efetivo não nulo. Cada operação recusada é exatamente uma que criaria uma dessas sobreposições, calculadas por um modelo de referência independente, e Horários de Atividades diferentes sem Responsável em comum são sempre aceitos.

**Validates: Requirements 4.5, 4.6, 4.7, 4.8, 4.9**

### Property 2: Lotação e vagas contadas só dentro da Atividade

Para quaisquer Atividades, Horários com lotação própria opcional, agendamentos não cancelados e cancelados de várias Atividades e uma data, os horários do dia de uma Atividade A contêm somente Horários de A. Cada um tem capacidade igual à lotação própria ou, sem ela, à Lotação_Padrão de A, e ocupação igual à quantidade de agendamentos não cancelados de A sobrepostos ao Horário naquela data. Acrescentar agendamentos de outras Atividades no mesmo intervalo não muda nenhuma vaga de A.

**Validates: Requirements 4.4, 7.2, 7.3**

### Property 3: Limite semanal por Matrícula

Para qualquer Aluno com Matrículas aleatórias (Atividades e Frequências_Semanais de 1 a 14) e para qualquer sequência aleatória de pedidos de agendamento do próprio Aluno em Atividades e Semanas variadas, em Horários livres e sem sobreposição, todo pedido numa Atividade sem Matrícula é recusado. Para cada Atividade com Matrícula e cada Semana, a quantidade de agendamentos aceitos nunca passa da Frequência_Semanal, e um pedido é recusado por limite exatamente quando a contagem daquela Atividade naquela Semana já é igual ou maior que a Frequência_Semanal. Os agendamentos de uma Atividade nunca consomem o limite de outra.

**Validates: Requirements 7.4, 7.5**

### Property 4: Escopo dos Bloqueios

Para quaisquer Bloqueios ativos e inativos, com ou sem Atividade, e para qualquer Horário, `IsBlocked` retorna verdadeiro se e somente se existe um Bloqueio ativo no mesmo dia da semana, com intervalo sobreposto ao do Horário e com Atividade nula ou igual à Atividade do Horário.

**Validates: Requirements 6.1, 6.2, 6.4**

### Property 5: Troca de Responsável altera exatamente as Aulas_Futuras do Horário

Para quaisquer agendamentos de várias Atividades, dias, intervalos, datas passadas e futuras e situações (inclusive cancelados), e para qualquer troca do Responsável próprio de um Horário ou do Responsável padrão de uma Atividade, depois da troca:

- **Aulas atualizadas:** os agendamentos não cancelados da Atividade com data igual ou posterior à Data_Atual, no dia da semana e no intervalo de um Horário afetado, passam a ter o novo Responsável. No caso do Responsável padrão, Horário afetado é o Horário da Atividade sem Responsável próprio.
- **Aulas mantidas:** todos os outros agendamentos mantêm o Responsável anterior.
- **Contagem:** a quantidade informada pela prévia é igual à quantidade de agendamentos alterados.

**Validates: Requirements 5.1, 5.2, 5.3**
