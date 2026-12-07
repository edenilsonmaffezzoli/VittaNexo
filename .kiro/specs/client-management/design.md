# Design Document — Gestão de Clientes (ADM, Cliente, Aluno)

## Overview

O VittaNexo passa a atender vários estúdios. O perfil `Admin` da API vira o **ADM**, dono da plataforma. Entra um perfil novo, `Client`, que herda todas as telas e operações que o `Admin` tem hoje, sempre limitadas aos dados do próprio estúdio. O `Student` continua igual, mas preso ao Cliente dele.

As mudanças cabem na arquitetura atual (API .NET 10 em camadas, Portal React, App Expo, PostgreSQL no Supabase). Não há serviço novo nem banco novo.

### Decisões principais

| ID | Decisão | Motivo |
|---|---|---|
| K-1 | **Separação por coluna `ClientId`** em `Students`, `AvailableSlots`, `TimeBlocks`, `Schedulings`, `SchedulingSeries` e `MonthlyPayments`, com **filtro global do EF Core** (`HasQueryFilter`) pelo Cliente do token. | Um banco e um schema, como hoje. O filtro global evita esquecer o `WHERE ClientId` em cada consulta, que é a falha mais provável. Alternativa rejeitada: schema por Cliente, que exige migração por schema e não combina com o pooler do Supabase. Alternativa rejeitada: filtrar só por `Student.ClientId` via join, que deixa horários e bloqueios sem dono. |
| K-2 | `ClientId` gravado automaticamente no `SaveChanges` em toda entidade `ITenantOwned` criada, a partir do Cliente do token. Gravar com `ClientId` de outro Cliente gera erro. | O código de criação atual não precisa mudar e não há como gravar no Cliente errado. |
| K-3 | `UserRole.Client = 3`. `Admin = 2` continua com o mesmo valor e passa a significar ADM. | O `usuarioadm` vira ADM sem migração de dados (D-8). |
| K-4 | Os `[Authorize(Roles = "Admin")]` dos controllers do estúdio passam para `"Client"`, e as regras de serviço que liberavam o `Admin` (passar da lotação, sem limite semanal, sem bloqueio por pendência) passam a liberar o `Client`. | Requisitos 1.6 e 1.7. O ADM recebe 403 nessas rotas. |
| K-5 | **Mensalidade da plataforma** numa tabela própria, `ClientInvoices`, com situação calculada na leitura (`Paga`, `Em_Aberto`, `Atrasada`), como já é feito com as mensalidades dos Alunos no ADR do MVP. | A situação nunca fica desatualizada e não depende de rotina agendada. |
| K-6 | A geração do mês é **idempotente** (`POST /api/admin/invoices/ensure-current-month`), chamada pelo Portal ao abrir qualquer tela do ADM, e também na criação do Cliente. | O plano gratuito do Render dorme, então uma rotina agendada não é confiável. O índice único `(ClientId, Year, Month)` garante uma mensalidade por mês mesmo com duas chamadas simultâneas. |
| K-7 | **Troca obrigatória e invalidação de tokens** com duas colunas em `Users`: `MustChangePassword` e `TokenVersion`. O token leva a claim `tv`. Um middleware compara `tv` com o banco e confere o Cliente ativo e a troca obrigatória a cada requisição. | Não depende do refresh token da especificação `integrated-authentication`, que não foi implementada. Custa uma leitura por requisição, aceitável no MVP. |
| K-8 | O `DefaultSlotCapacity` sai de `SettingParameters` e vira coluna de `Clients`. | A lotação padrão passa a ser de cada estúdio. |
| K-9 | Gráficos com **Recharts 3.11** no Portal. O uso do limite de alunos é uma lista de barras em HTML. | Recharts é compatível com React 19 (peer `^19.0.0`), é leve e tem gráfico de barras e de rosca acessíveis. As barras de uso não precisam de biblioteca. |
| K-10 | Datas da plataforma pelo `TimeProvider` do .NET, convertidas para America/Sao_Paulo pelo `WeekCalendar`. | Os testes controlam o relógio sem `DateTime.UtcNow` espalhado. |

## Architecture

```mermaid
flowchart LR
  subgraph Portal[Portal - React]
    PA[Telas do ADM<br/>Painel, Clientes, Detalhe]
    PC[Telas do Cliente<br/>atuais do Admin]
    PS[Telas do Aluno]
    PW[Criar senha nova]
  end
  subgraph App[App - Expo]
    AC[Abas do Cliente]
    AS[Abas do Aluno]
    AW[Criar senha nova]
  end
  subgraph API[API - ASP.NET Core]
    AUTH[JWT + AccountStatusMiddleware]
    TEN[TenantContext<br/>clientId do token]
    ADMCTL[AdminClients / AdminInvoices / AdminDashboard]
    STUDIO[Students, Schedulings, Slots,<br/>TimeBlocks, Payments, ClientAccount]
    SVC[ClientService, ClientInvoiceService,<br/>DashboardCalculator, BillingRules,<br/>PasswordService]
    DB[(VittaNexoDbContext<br/>filtros globais por ClientId)]
  end
  PG[(PostgreSQL / Supabase<br/>schema vittanexo)]

  Portal --> AUTH
  App --> AUTH
  AUTH --> TEN
  TEN --> ADMCTL
  TEN --> STUDIO
  ADMCTL --> SVC
  STUDIO --> SVC
  SVC --> DB --> PG
```

Fluxo de cada requisição autenticada:

```mermaid
sequenceDiagram
  participant C as Portal/App
  participant J as JwtBearer
  participant M as AccountStatusMiddleware
  participant T as TenantContext
  participant E as Endpoint
  C->>J: Authorization: Bearer token
  J->>M: usuário autenticado (sub, role, clientId, tv)
  M->>M: carrega Users + Clients (IsActive, TokenVersion, MustChangePassword)
  alt tv diferente do banco
    M-->>C: 401 SESSAO_INVALIDA
  else Cliente inativo
    M-->>C: 403 CLIENTE_INATIVO
  else troca obrigatória e rota não é change-password
    M-->>C: 403 TROCA_DE_SENHA_OBRIGATORIA
  else ok
    M->>T: ClientId do token
    T->>E: consultas filtradas por ClientId
    E-->>C: resposta
  end
```

## Components and Interfaces

### API — domínio e infraestrutura

- **`Client`** (entidade nova) e **`ClientInvoice`** (entidade nova): ver Data Models.
- **`ITenantOwned`**: interface com `Guid ClientId`, implementada por `Student`, `AvailableSlot`, `TimeBlock`, `Scheduling`, `SchedulingSeries` e `MonthlyPayment`.
- **`ITenantContext`** (scoped): expõe `Guid? ClientId`, lido da claim `clientId` do token. Fica nulo para o ADM, para requisições anônimas e para o seed.
- **`VittaNexoDbContext`**:
  - recebe `ITenantContext` e aplica `HasQueryFilter(e => e.ClientId == CurrentClientId)` a cada `ITenantOwned`. Com `CurrentClientId` nulo, as consultas filtradas não retornam nada.
  - em `SaveChanges`, preenche `ClientId` das entidades `ITenantOwned` novas com `Guid.Empty` e lança `InvalidOperationException` se a entidade vier com outro Cliente.
  - as consultas agregadas do ADM (contagem de Alunos por Cliente) usam `IgnoreQueryFilters()` em métodos de repositório específicos, sem expor registros de Alunos.
- **`AccountStatusMiddleware`**: roda depois de `UseAuthentication` e antes de `UseAuthorization`. Regras na sequence acima. A rota liberada durante a troca obrigatória é `POST /api/auth/change-password`.
- **`AuthService`**:
  - o login devolve um `LoginResult` com motivo de recusa (`CredenciaisInvalidas`, `ClienteInativo`, `AlunoDeClienteInativo`), para o controller responder 401 ou 403 com a mensagem do Requisito 3.
  - claims do token: `sub`, `name`, `role`, `studentId`, `clientId`, `tv` e `mcp` (`"1"` quando há troca obrigatória; serve só de dica para os clientes, porque a regra vale pelo banco).
  - a resposta de login ganha `mustChangePassword` e `clientId`.
- **`PasswordService`**: regras de senha num só lugar.
  - `ValidateTemporary(senha)`: de 6 a 100 caracteres.
  - `ValidateNew(atual, nova)`: de 8 a 100 caracteres e diferente da atual.
  - `SetTemporary(user, senha)`: grava o hash, liga `MustChangePassword` e incrementa `TokenVersion`.
  - `Change(user, atual, nova)`: confere a atual, grava o hash, desliga `MustChangePassword` e incrementa `TokenVersion`.
- **`BillingRules`** (estático, funções puras):
  - `DueDate(ano, mês, dia)`.
  - `InvoiceStatus(paidAt, dueDate, hoje)`: `Paga`, `Atrasada` ou `EmAberto`.
  - `ClientSituation(faturas, hoje)`: `Atrasado`, `EmAberto` ou `EmDia`, pelas regras do Glossário.
  - `DaysOverdue(dueDate, hoje)`.
- **`ClientService`**: cadastro, edição, ativação, desativação e redefinição de senha do Cliente. Valida os campos e unicidade do nome de usuário, cria o `User` com perfil `Client` e chama `ClientInvoiceService.EnsureMonth` para o Cliente novo.
- **`ClientInvoiceService`**:
  - `EnsureMonthAsync(ano, mês)`: cria a fatura que falta para cada Cliente ativo e trata violação do índice único como "já existe".
  - `RegisterPaymentAsync(id, request)` e `UndoPaymentAsync(id)`.
- **`DashboardCalculator`** (função pura): `Build(clientes, faturas, alunosAtivosPorCliente, hoje, meses)` gera `AdminDashboardDto`. O `AdminDashboardService` só carrega os dados e chama o calculador.
- **`StudentService`** (mudanças):
  - recusa criar e reativar no limite (Requisito 4).
  - valida a senha provisória e marca a troca obrigatória (Requisito 9).
  - novo `ResetPasswordAsync(studentId, senha)` (Requisito 10).
- **`SchedulingService`, `AvailableSlotService`, `SlotCapacity`**: trocam `"Admin"` por `"Client"` nas regras de exceção. A lotação padrão vem de `Client.DefaultSlotCapacity`. A contagem de lotação já fica restrita ao Cliente pelo filtro global (Requisito 1.5).
- **`AuditController`**: continua só para o perfil `Admin`. Não há tela de auditoria nesta especificação.

### API — endpoints

| Método e rota | Perfil | Uso | Requisitos |
|---|---|---|---|
| `POST /api/auth/login` | público | login; 403 para Cliente inativo | 3.2, 3.3, 12.1 |
| `POST /api/auth/change-password` | qualquer autenticado | `{ currentPassword, newPassword }` → `LoginResponse` novo | 12.2–12.6, 13.3 |
| `GET /api/client/me` | Client | `ClientAccountDto` | 4.5, 6.1 |
| `PUT /api/students/{id}/password` | Client | `{ temporaryPassword }` | 10.1–10.3 |
| `GET /api/admin/clients?search=&situation=&active=` | Admin | lista com situação e uso | 8.1–8.3 |
| `GET /api/admin/clients/{id}` | Admin | detalhe com faturas | 8.4 |
| `POST /api/admin/clients` | Admin | cadastro | 2.1–2.5, 2.7 |
| `PUT /api/admin/clients/{id}` | Admin | edição | 2.4, 2.6, 2.8, 4.3 |
| `POST /api/admin/clients/{id}/deactivate` e `/activate` | Admin | situação ativa | 3.1, 3.5 |
| `PUT /api/admin/clients/{id}/password` | Admin | `{ temporaryPassword }` | 11.1–11.3 |
| `POST /api/admin/invoices/ensure-current-month` | Admin | geração idempotente | 3.6, 5.1–5.3 |
| `POST /api/admin/invoices/{id}/payment` | Admin | `{ paidAt, paidAmount, paymentMethod, observation? }` | 5.5–5.7 |
| `DELETE /api/admin/invoices/{id}/payment` | Admin | desfaz pagamento | 5.8 |
| `GET /api/admin/dashboard?months=6\|12` | Admin | `AdminDashboardDto` | 7.1–7.9 |

As rotas atuais de `students`, `schedulings`, `availableslots`, `timeblocks` e `payments` mantêm o caminho. Só muda o perfil exigido (K-4).

A busca de `GET /api/admin/clients` também é feita no servidor, para a lista funcionar igual quando crescer. O Portal reaplica a busca na lista carregada para responder a cada tecla.

### Portal (React)

- **`AuthContext`**: o tipo `role` passa a ser `'Admin' | 'Client' | 'Student'`. Guarda `mustChangePassword` e `clientId`. `updateSession(loginResponse)` troca o token depois da troca de senha.
- **Rotas**:
  - **ADM**: `/admin` (Painel), `/admin/clients`, `/admin/clients/:id`, `/profile`.
  - **Cliente**: as telas atuais do Admin. `/dashboard`, `/schedule` e `/payments` continuam; `/admin/students` vira `/students` e `/admin/slots` vira `/slots`.
  - **Aluno**: sem mudança.
  - **`/change-password`**: exigida enquanto `mustChangePassword` for verdadeiro. Qualquer rota protegida redireciona para ela nesse estado.
  - `RoleRoute(roles)` substitui o `AdminRoute` e leva à tela inicial do perfil quando o perfil não combina (14.6).
- **`Layout`**: menus por perfil (14.1–14.3). Para o Cliente, mostra o `ClientBillingBanner`, alimentado por `GET /api/client/me`, quando a situação é `Atrasado` (6.2).
- **`ChangePasswordPage`** e **`ChangePasswordForm`**: senha atual, senha nova e confirmação, com validação local de tamanho, igualdade e diferença. A mesma `ChangePasswordForm` é usada no modal "Alterar senha" do Perfil (13.1). A página tem o botão Sair (12.13).
- **`AdminDashboard`** (página nova, a atual do Admin vira `ClientDashboard`):
  - **cartões:** Clientes ativos, Recebido no mês, Previsto no mês, Em atraso e Clientes em atraso.
  - **`RevenueChart`:** barras agrupadas de previsto e recebido, com seletor de 6 ou 12 meses por `SegmentedControl`, que recarrega só o painel.
  - **`SituationChart`:** rosca com Em dia, Em aberto e Atrasado, legenda com números e cores dos tokens de estado.
  - **`UsageList`:** barras HTML de alunos ativos sobre o limite, ordenadas pelo uso.
  - **`OverdueTable`:** Clientes em atraso com valor e dias, cada linha leva ao detalhe.
  - Os gráficos têm `aria-label` e uma tabela equivalente só para leitores de tela.
- **`AdminClients`**: busca, filtros de situação e de ativo, tabela (desktop) e lista (mobile), modal de novo Cliente. Ao salvar um limite menor que os alunos ativos, o modal mostra o aviso em linha e pede um segundo clique, como na grade de horários (4.4).
- **`AdminClientDetail`**: dados, uso, situação, histórico de faturas. Ações: editar, desativar ou reativar (`ConfirmDialog`), redefinir senha, registrar pagamento (modal com data, valor e forma, com valor da fatura preenchido) e desfazer pagamento (`ConfirmDialog`).
- **`AdminStudents` (Cliente)**:
  - mostra "N de M alunos" e desativa "Novo aluno" no limite (4.5, 4.6).
  - o campo de senha vira "Senha provisória" (9.4).
  - cada aluno ganha a ação "Redefinir senha", em modal com o nome do aluno (10.4, 10.5).
- **`ClientsFilter`** (`lib/clients.ts`): função pura de busca e filtro usada pela tela.

### App (Expo)

- **`AuthContext`**: mesmos campos do Portal. O login do ADM é recusado no próprio App: mostra a mensagem "O ADM usa o portal do VittaNexo" e não grava a sessão (14.5).
- **`app/_layout.tsx`**: três grupos com `Stack.Protected`.
  - `(auth)`: sem sessão.
  - `(password)/change-password`: sessão com troca obrigatória.
  - `(app)`: sessão normal.
  - A troca de estado leva automaticamente para a tela certa (12.8, 12.12).
- **Abas**: `isAdmin` vira `isClient`. A aba Horários aparece para o Cliente (14.4). As telas de agenda e perfil trocam `'Admin'` por `'Client'`.
- **`ClientBillingBanner`** no Início do Cliente (6.3).
- **Perfil**: "Alterar senha" abre a folha com `ChangePasswordForm` (13.2).
- A gestão de Alunos e a redefinição de senha de Aluno continuam só no Portal, como a gestão de Alunos de hoje.

## Data Models

```mermaid
erDiagram
  Clients ||--o{ Users : "acesso (1 Client) e alunos"
  Clients ||--o{ ClientInvoices : "mensalidade da plataforma"
  Clients ||--o{ Students : possui
  Clients ||--o{ AvailableSlots : possui
  Clients ||--o{ TimeBlocks : possui
  Clients ||--o{ Schedulings : possui
  Clients ||--o{ SchedulingSeries : possui
  Clients ||--o{ MonthlyPayments : possui
  Students ||--|| Users : login
```

**`Clients`** (nova)

| Coluna | Tipo | Regra |
|---|---|---|
| `Id` | uuid | PK |
| `TradeName` | varchar(200) | obrigatório (nome fantasia) |
| `LegalName` | varchar(200) | opcional |
| `Document` | varchar(20) | opcional, só dígitos (CPF ou CNPJ) |
| `ContactName` | varchar(200) | obrigatório |
| `Email` | varchar(200) | obrigatório, formato de e-mail |
| `Phone` | varchar(20) | opcional |
| `City` / `State` | varchar(100) / char(2) | opcionais |
| `Notes` | varchar(1000) | opcional |
| `MaxStudents` | int | 1 a 10000 |
| `PlanAmount` | numeric(10,2) | ≥ 0 |
| `DueDay` | int | 1 a 28 |
| `DefaultSlotCapacity` | int | 1 a 500, padrão 1 |
| `IsActive` | bool | padrão true |
| `CreatedAt` / `UpdatedAt` | timestamptz | |

**`ClientInvoices`** (nova): `Id`, `ClientId` (FK), `Year`, `Month`, `Amount` numeric(10,2), `DueDate` date, `PaidAt` date nulo, `PaidAmount` numeric(10,2) nulo, `PaymentMethod` varchar(50) nulo, `Observation` varchar(500) nulo, `CreatedAt`, `UpdatedAt`. Índice único `(ClientId, Year, Month)`. Sem coluna de situação (K-5).

**`Users`** (alterada): `ClientId` uuid nulo (FK; preenchido para `Client` e `Student`, nulo para `Admin`), `MustChangePassword` bool padrão false, `TokenVersion` int padrão 0. O índice único de `Username` continua global.

**Tabelas do estúdio** (alteradas): `ClientId` uuid obrigatório com FK e índice em `Students`, `AvailableSlots`, `TimeBlocks`, `Schedulings`, `SchedulingSeries` e `MonthlyPayments`. O índice de `AvailableSlots` passa a `(ClientId, DayOfWeek, StartTime)`.

**DTOs principais**

- `ClientListItemDto`: id, tradeName, contactName, email, username, activeStudents, maxStudents, planAmount, dueDay, situation, isActive, overdueAmount.
- `ClientDetailDto`: campos de `Clients` + username + activeStudents + situation + `ClientInvoiceDto[]`.
- `ClientInvoiceDto`: id, year, month, amount, dueDate, status, paidAt, paidAmount, paymentMethod, observation, daysOverdue.
- `ClientAccountDto` (para o Cliente): tradeName, situation, activeStudents, maxStudents e as faturas `EmAberto` e `Atrasada`.
- `AdminDashboardDto`:
  - `activeClients`, `receivedThisMonth`, `expectedThisMonth`, `overdueAmount`, `overdueClients`.
  - `revenue: { year, month, expected, received }[]` com todos os meses do período, inclusive os zerados.
  - `situations: { emDia, emAberto, atrasado }`.
  - `usage: { clientId, tradeName, activeStudents, maxStudents, percent }[]`, ordenado por `percent` decrescente.
  - `overdue: { clientId, tradeName, amount, daysOverdue }[]`, ordenado por `daysOverdue` decrescente.

### Migração `AddClients`

1. Cria `Clients` e `ClientInvoices`.
2. Adiciona as colunas novas de `Users` e `ClientId` nulo nas seis tabelas do estúdio.
3. Se alguma das seis tabelas tiver linhas, insere o Cliente "Studio Demo" com Id fixo `5d5d0000-0000-4000-8000-000000000001`. Valores:
   - e-mail `demo@vittanexo.local`, responsável "Demonstração";
   - `MaxStudents = GREATEST(50, alunos ativos)`, `PlanAmount = 0`, `DueDay = 10`;
   - `DefaultSlotCapacity` com o valor de `SettingParameters['Agenda.DefaultSlotCapacity']`, ou 1 (15.1, 15.2).
4. Preenche `ClientId` dessas tabelas com o Studio Demo e preenche `Users.ClientId` dos alunos pelo `Students`.
5. Torna `ClientId` obrigatório nas seis tabelas, cria FKs e índices e remove a chave `Agenda.DefaultSlotCapacity` de `SettingParameters`.
6. `MustChangePassword` entra como false para todos os Usuários existentes (15.5). O `usuarioadm` não é alterado (15.3).

Antes de aplicar no Supabase, a migração é testada numa cópia local do banco (`pg_dump` do Supabase restaurado no Postgres local), e o dump fica guardado como backup.

**Seed** (quando `Seed:DemoData` está ligado): garante o Studio Demo, o `clientedemo` (senha `senhacliente`, perfil `Client`, sem troca obrigatória para facilitar a demonstração), o vínculo do `usuarioteste` e a fatura do mês. As telas de login do Portal e do App passam a listar o `clientedemo`.

## Error Handling

| Situação | Status | Corpo |
|---|---|---|
| Usuário ou senha incorretos | 401 | `{ message: "Usuário ou senha inválidos" }` |
| Login de Cliente inativo | 403 | `{ code: "CLIENTE_INATIVO", message: "Acesso do cliente desativado. Fale com o suporte do VittaNexo" }` |
| Login de Aluno de Cliente inativo | 403 | `{ code: "CLIENTE_INATIVO", message: "Acesso desativado. Fale com o seu estúdio" }` |
| Token com `tv` antigo | 401 | `{ code: "SESSAO_INVALIDA" }`; Portal e App já voltam ao login em 401 |
| Requisição com Cliente inativo | 403 | `{ code: "CLIENTE_INATIVO" }`; Portal e App encerram a sessão e mostram a mensagem |
| Troca obrigatória pendente | 403 | `{ code: "TROCA_DE_SENHA_OBRIGATORIA" }`; Portal e App levam à tela de senha nova |
| Registro de outro Cliente | 404 | mensagem de "não encontrado" do recurso |
| Validação (campos, limites, senha, pagamento) | 400 | `{ message }` com o texto do requisito |
| ADM em rota do estúdio ou Cliente em rota do ADM | 403 | corpo vazio (padrão do ASP.NET) |

Os erros de regra continuam como `InvalidOperationException` traduzidas para 400 nos controllers, como hoje. O middleware escreve o JSON direto. Os interceptadores do Portal e do App passam a tratar os códigos `CLIENTE_INATIVO` e `TROCA_DE_SENHA_OBRIGATORIA` além do 401 que já tratam.

## Testing Strategy

- **Testes de propriedade** (backend): FsCheck.Xunit 3.6.0 no projeto `VittaNexo.Tests`, com `MaxTest = 200` em cada propriedade (mínimo de 100). Cada teste referencia a propriedade do design no nome e num comentário (`// Property N`). Os geradores criam Clientes, Alunos, faturas e datas aleatórias. O banco é o EF Core InMemory, que aplica os filtros globais.
- **Testes de exemplo** (xUnit + Moq, como os atuais):
  - cadastros e edições, unicidade de usuário, troca e redefinição de senha;
  - recusas de pagamento e auditoria sem senha no conteúdo (16.3);
  - limites de tamanho (5/6/100/101 e 7/8/100/101), validação de campos e intervalos com `[Theory]`.
- **Testes de integração da API**: `Microsoft.AspNetCore.Mvc.Testing` (`WebApplicationFactory`) com InMemory. Cobrem:
  - perfis por rota (1.6–1.8) e o middleware (3.4, 10.3, 11.3, 12.2);
  - login com Cliente inativo e o fluxo completo de troca obrigatória.
- **Migração**: aplicada numa cópia local do banco com os dados atuais. Depois, consultas conferem o Studio Demo, os `ClientId` preenchidos, a lotação copiada e o `usuarioadm` intacto (15.1–15.3, 15.5). Também é aplicada num banco vazio.
- **Telas** (Portal e App em Expo web): roteiros Playwright com Edge, como nas entregas anteriores. Cobrem:
  - menus por perfil, redirecionamentos, Painel com troca de período;
  - lista com busca e filtros, detalhe com pagamento e desfazer, avisos e confirmações;
  - limite de alunos, redefinição de senha, troca obrigatória com confirmação e Sair, aviso de atraso, ADM recusado no App.
  - Capturas de tela em 390, 768 e 1440 px, sem erros no console.
- **Smoke**: subir a API com `Seed:DemoData` e entrar com `usuarioadm`, `clientedemo` e `usuarioteste` (15.4).

## Correctness Properties

### Property 1: Isolamento entre Clientes

Para qualquer conjunto de Clientes, cada um com Alunos, horários liberados, bloqueios, agendamentos e mensalidades de Alunos gerados aleatoriamente, e para qualquer Cliente X escolhido como Cliente do token, toda consulta dos repositórios do estúdio retorna exatamente os registros com `ClientId = X`. Isso inclui listas, busca por identificador e a contagem de ocupação de um horário. A busca por identificador de um registro de outro Cliente retorna vazio. Acrescentar registros de outros Clientes não muda nenhum resultado das consultas de X.

**Validates: Requirements 1.2, 1.3, 1.4, 1.5**

### Property 2: O Cliente nunca passa do limite de alunos

Para qualquer Limite_de_Alunos L, qualquer quantidade inicial de Alunos ativos e inativos, e qualquer sequência aleatória de operações do Cliente (cadastrar, desativar, reativar), depois de cada operação aceita, Alunos_Ativos fica menor ou igual a max(L, Alunos_Ativos inicial). Toda operação recusada por limite acontece exatamente quando Alunos_Ativos ≥ L antes da operação.

**Validates: Requirements 4.1, 4.2**

### Property 3: Geração de mensalidades idempotente e completa

Para qualquer conjunto de Clientes ativos e inativos, com Dia_de_Vencimento de 1 a 28, e qualquer quantidade k ≥ 1 de execuções de `EnsureMonth(ano, mês)`, existe exatamente uma Mensalidade_da_Plataforma desse ano e mês para cada Cliente ativo que não tinha uma antes. Nenhuma é criada para Clientes inativos, as que já existiam continuam iguais, e toda mensalidade criada tem data de vencimento em (ano, mês, Dia_de_Vencimento) com o Valor_do_Plano vigente.

**Validates: Requirements 3.6, 5.1, 5.2, 5.3**

### Property 4: Situação da mensalidade igual ao modelo de referência

Para quaisquer datas de vencimento, data atual e data de pagamento (presente ou ausente), `BillingRules.InvoiceStatus` retorna `Paga` se e somente se há pagamento. Sem pagamento, retorna `Atrasada` se e somente se o vencimento é anterior à Data_Atual, e `EmAberto` nos demais casos.

**Validates: Requirements 5.4**

### Property 5: Desfazer pagamento volta ao estado anterior

Para qualquer Mensalidade_da_Plataforma sem pagamento e qualquer pagamento válido (valor > 0, data ≤ Data_Atual), registrar o pagamento e depois desfazê-lo deixa a mensalidade com os mesmos valores de antes, inclusive a Situação_da_Mensalidade calculada.

**Validates: Requirements 5.8**

### Property 6: Situação financeira igual ao modelo de referência

Para qualquer lista de Mensalidades_da_Plataforma de um Cliente e qualquer Data_Atual, `BillingRules.ClientSituation` retorna `Atrasado` se e somente se alguma mensalidade está Atrasada. Sem atraso, retorna `EmAberto` se e somente se alguma está Em_Aberto com vencimento no mês da Data_Atual ou antes. Nos demais casos, retorna `EmDia`.

**Validates: Requirements 5.9**

### Property 7: Painel do ADM igual às somas de referência

Para qualquer conjunto de Clientes, faturas, contagens de Alunos ativos, Data_Atual e período de 6 ou 12 meses, o `DashboardCalculator` cumpre:

- `revenue` tem exatamente um item por mês do período. Em cada item, `expected` é a soma de `Amount` e `received` é a soma de `PaidAmount` das faturas daquele mês.
- `overdueAmount` é a soma de `Amount` das faturas Atrasadas.
- `overdue` lista exatamente os Clientes com Situação_Financeira `Atrasado`, com os dias de atraso da fatura atrasada mais antiga.
- `situations` soma a quantidade de Clientes ativos.
- `usage` contém todos os Clientes ativos em ordem não crescente de `percent`.

**Validates: Requirements 7.5, 7.6, 7.8, 7.9**
