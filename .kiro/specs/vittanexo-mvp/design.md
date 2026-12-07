# Design Document

> Documento de Design Técnico do VittaNexo MVP, escrito em português do Brasil. Os títulos estruturais exigidos pela ferramenta de especificação permanecem em inglês.

## Overview

Este documento define a **arquitetura técnica** do VittaNexo MVP a partir do escopo funcional aprovado em `requirements.md`, `docs/requirements/MVP-SCOPE.md`, `docs/requirements/BUSINESS-RULES.md` e `docs/requirements/USER-JOURNEYS.md`. Esta é a fase de **Design** do fluxo Requirements-First: o escopo funcional já foi aprovado pelo usuário; esta fase decide como construir o sistema, sem implementar código.

O VittaNexo é desenvolvido do zero (RN-40), com identidade visual própria documentada em `Identidade Visual/VittaNexo-brand-kit` (citada como insumo do design system, sem decidir aparência aqui). O sistema é um monólito modular, em monorepo, com front-ends web e mobile consumindo uma única API REST.

### Restrições desta fase

- Nenhum código-fonte, projeto, pacote ou arquivo de configuração é criado ou alterado. O único artefato desta fase é este arquivo `design.md`.
- Nenhum arquivo existente (`requirements.md`, documentos em `docs/requirements/`, brand kit) é alterado.
- Não há microsserviços: a API é um único processo implantável, internamente modular (Identity, Students, Scheduling, Payments, Audit, Settings).
- Nenhuma funcionalidade além do MVP aprovado é adicionada.
- Nenhuma regra de negócio é duplicada entre front-end e backend: o backend é a única autoridade; os front-ends (web e mobile) fazem apenas validação de UX (feedback imediato), nunca a decisão final.

### Pendências de negócio (PEND-nn)

O usuário ainda não respondeu às pendências de negócio listadas em `BUSINESS-RULES.md`. Este design **não decide** essas regras. Para cada pendência que afeta a arquitetura, o design define um **ponto de variação** (parâmetro em Settings, política substituível ou campo opcional) e adota a **premissa provisória** já sugerida nos documentos de requisitos, apenas para tornar o modelo concreto. A seção "Decisões Dependentes de Pendências", ao final deste documento, lista cada uma, a premissa adotada e o que muda se a resposta do usuário for diferente. Todas as regras aprovadas (`RN-nn`) e derivadas (`RD-nn`) de `BUSINESS-RULES.md` são preservadas; a seção "Rastreabilidade das Regras Aprovadas e Derivadas", ao final, indica onde cada uma aparece neste design.

### Stack tecnológica (definida pelo usuário)

| Camada | Tecnologias |
|---|---|
| Web | React, TypeScript, Vite, Tailwind CSS |
| Mobile | React Native, Expo, TypeScript, Expo Router |
| Backend | ASP.NET Core .NET 10, C#, Entity Framework Core, PostgreSQL, REST, OpenAPI |
| Arquitetura | Monorepo, Clean Architecture, Modular Monolith |

### Prontidão para as próximas fases do roadmap

Este design fornece a base que as fases seguintes do roadmap vão consumir: estrutura de diretórios e projetos para a **Fundação** (PROMPT 03), entidades/endpoints/regras de domínio para o **Backend** (PROMPT 04), contratos compartilhados para **Mobile** (PROMPT 05) e **Web** (PROMPT 06), e o catálogo de erros e a estratégia de testes para **Integração** (PROMPT 07) e **Testes finais** (PROMPT 08). Nenhuma dessas fases é antecipada ou implementada aqui.

## Architecture

### Visão geral

O backend é um **monólito modular** em Clean Architecture: um único processo ASP.NET Core, organizado internamente em seis módulos de domínio (Identity, Students, Scheduling, Payments, Audit, Settings), cada um atravessando as camadas Domain, Application e Infrastructure. Os módulos se comunicam **em processo**, por interfaces C#, nunca por rede — não há chamadas HTTP entre módulos e não há bancos de dados separados por módulo.

Os clientes (web e mobile) consomem a mesma API REST, sem rotas ou regras exclusivas de um canal. Nenhuma regra de negócio roda no cliente além de validação de UX (ex.: campo obrigatório vazio, máscara de data); toda decisão (conflito, frequência, pendência, limites) é respondida pelo backend.

### Diagrama de contexto

```mermaid
graph TB
    subgraph Clientes
        WEB["apps/web<br/>React + Vite + Tailwind"]
        MOB["apps/mobile<br/>React Native + Expo"]
    end
    WEB -->|REST/JSON HTTPS + JWT| API
    MOB -->|REST/JSON HTTPS + JWT| API
    subgraph Backend ["backend (.NET 10, monólito modular)"]
        API[VittaNexo.Api]
        APP[VittaNexo.Application]
        DOM[VittaNexo.Domain]
        INFRA[VittaNexo.Infrastructure]
    end
    API --> APP
    APP --> DOM
    INFRA --> APP
    INFRA --> DOM
    INFRA --> DB[("PostgreSQL")]
```

### Camadas (Clean Architecture) e regra de dependência

```mermaid
graph TB
    Api["VittaNexo.Api<br/>Controllers/Minimal APIs, middlewares, OpenAPI, DI"] --> Application
    Application["VittaNexo.Application<br/>Casos de uso, DTOs, interfaces de repositório/serviço"] --> Domain
    Infrastructure["VittaNexo.Infrastructure<br/>EF Core, repositórios, hashing, relógio, seed"] --> Application
    Infrastructure --> Domain
    Domain["VittaNexo.Domain<br/>Entidades, Value Objects, invariantes, interfaces de domínio"]
```

- **Domain** não depende de nenhuma outra camada; contém as entidades e as regras de negócio puras (ex.: cálculo de semana, validação de limites).
- **Application** depende apenas de Domain; define os casos de uso (ex.: `CreateAppointment`, `RegisterPayment`) e as interfaces que a Infraestrutura implementa (`IAppointmentRepository`, `IClock`, `IPasswordHasher`).
- **Infrastructure** implementa as interfaces de Application usando EF Core/PostgreSQL e depende de Domain apenas para mapear entidades.
- **Api** é a casca HTTP: converte requisições em chamadas de caso de uso e respostas em DTOs; não contém regra de negócio.

### Estrutura de diretórios do monorepo

Estrutura prevista para a fase de Fundação (PROMPT 03); nenhum destes diretórios é criado nesta fase:

```
vittanexo/
├── apps/
│   ├── web/                       # React + Vite + TS + Tailwind (PROMPT 06)
│   └── mobile/                    # React Native + Expo + TS + Expo Router (PROMPT 05)
├── backend/
│   ├── VittaNexo.Api/             # Host ASP.NET Core, controllers, OpenAPI, composição de DI
│   ├── VittaNexo.Application/
│   │   ├── Identity/
│   │   ├── Students/
│   │   ├── Scheduling/
│   │   ├── Payments/
│   │   ├── Audit/
│   │   └── Settings/
│   ├── VittaNexo.Domain/
│   │   ├── Identity/
│   │   ├── Students/
│   │   ├── Scheduling/
│   │   ├── Payments/
│   │   ├── Audit/
│   │   └── Settings/
│   ├── VittaNexo.Infrastructure/
│   │   ├── Persistence/
│   │   │   ├── Migrations/
│   │   │   └── Repositories/
│   │   ├── Identity/              # hashing, emissão de token
│   │   ├── Scheduling/            # relógio/fuso horário, geração de recorrência
│   │   ├── Payments/               # geração de mensalidades (rotina periódica)
│   │   └── Seed/                   # dados de desenvolvimento/demonstração
│   └── VittaNexo.Tests/
│       ├── Unit/
│       ├── Property/               # testes de propriedade (FsCheck)
│       └── Integration/
├── packages/
│   ├── contracts/                  # tipos TS compartilhados (DTOs, enums, motivos de recusa)
│   ├── api-client/                 # cliente HTTP tipado usado por web e mobile
│   └── shared-utils/                # utilitários puros (formatação de data/moeda), sem regra de negócio
├── docs/                            # já existente
└── .kiro/                           # já existente (specs, steering)
```

Cada módulo (Identity, Students, Scheduling, Payments, Audit, Settings) existe como uma subpasta dentro de `Domain`, `Application` e `Infrastructure` — a separação por módulo é interna ao monólito (namespaces/pastas), não uma fronteira de rede ou de implantação.

### Posicionamento em relação à raiz do repositório

A raiz atual do repositório (`c:\Edenilson\VittaNexo`) já contém `docs/` e `.kiro/`. Neste design, a pasta `vittanexo/` do diagrama acima **não é uma nova subpasta aninhada**: ela representa a própria raiz do repositório. Na fase de Fundação, os diretórios `apps/`, `backend/` e `packages/` serão criados como novos itens de primeiro nível dentro de `c:\Edenilson\VittaNexo`, ao lado de `docs/` e `.kiro/`, que permanecem como estão.

A pasta `Identidade Visual/VittaNexo-brand-kit` permanece no mesmo lugar, como material de referência (tokens de cor, tipografia, espaçamento em `04-design-system/tokens.json`, logos e brand book). Ela não faz parte do código do monorepo e não é movida nem alterada nesta fase nem na Fundação. Quando as fases de Web (PROMPT 06) e Mobile (PROMPT 05) definirem o design visual, os tokens dessa pasta são o insumo esperado para o tema do Tailwind (web) e para os estilos do Expo (mobile) — essa definição pertence àquelas fases, não a este documento.

### Módulos e dependências entre eles

```mermaid
graph LR
    Identity --> Students
    Identity --> Scheduling
    Identity --> Payments
    Settings --> Scheduling
    Students --> Scheduling
    Students --> Payments
    Scheduling --> AuditIF["IAuditLogger (Audit)"]
    Payments --> AuditIF
    Students --> AuditIF
    Identity --> AuditIF
```

Audit não depende de nenhum outro módulo: ele expõe uma única interface de escrita (`IAuditLogger`), implementada na Infraestrutura e consumida pelos demais módulos através da camada de Application, sem criar um ciclo de dependências. Settings expõe parâmetros (ex.: limite de recorrência) consumidos por Scheduling; nenhum módulo além de Settings escreve nesses parâmetros no MVP.

### Decisões arquiteturais (ADR)

**ADR-01 — Monólito modular, sem microsserviços.**
Contexto: o usuário proibiu explicitamente microsserviços. Decisão: um único processo ASP.NET Core, módulos separados por pasta/namespace, comunicação em processo. Consequência: implantação simples (um único artefato), menor custo operacional para o MVP; a separação por módulo mantém a possibilidade de extração futura de um módulo para serviço próprio, se um dia for necessário, sem comprometer o MVP.

**ADR-02 — Autenticação por JWT emitido pelo próprio backend, sem provedor externo.**
Contexto: PEND-12 (política de sessão) está aberta; o MVP precisa de autenticação simples para dois perfis internos, sem cadastro público (RN-03). Decisão: endpoint único de login que valida usuário/senha e emite um token JWT com claim de perfil (`Aluno`/`Administrador`) e, quando perfil Aluno, o identificador do Aluno. Tempo de vida do token configurável em Settings. Consequência: nenhuma dependência de identity provider externo; RD-07 fica natural (o mesmo endpoint de login serve os dois perfis, inclusive o Administrador).

**ADR-03 — Hash de senha com algoritmo de uso geral do próprio framework (ex.: PBKDF2 via `PasswordHasher`), sem scaffolding completo de ASP.NET Core Identity.**
Contexto: RD-08 exige senha não recuperável, sem exigir um sistema de identidade completo (não há cadastro público, recuperação de senha ou provedores externos no MVP). Decisão: usar apenas o componente de hashing, não o Identity completo (tabelas, cookies, provedores). Consequência: menos tabelas e menos complexidade do que adotar o ASP.NET Core Identity inteiro; a conta (`User`) é uma entidade própria do módulo Identity.

**ADR-04 — Situação_da_Mensalidade é um valor calculado, não um campo mutável persistido.**
Contexto: requisito 17 exige classificação automática de atraso "sem ação do Administrador" (17.3). Decisão: `MonthlyFee` armazena apenas `PaidAt` (nulo até o pagamento); a Situação (Em_Aberto, Atrasada, Paga) é calculada em tempo de leitura a partir de `PaidAt`, `DueDate` e a Data_Atual em America/Sao_Paulo. Consequência: não há dependência de um job que "varre e atualiza" registros para marcar atraso; a classificação nunca fica desatualizada, pois é sempre recalculada na consulta. Evita também condição de corrida entre um job de atualização e uma leitura simultânea.

**ADR-05 — Nenhuma exclusão física; situação por campo de estado, nunca `DELETE`.**
Contexto: RN-38, requisito 25. Decisão: `Appointment.Status` (Agendado/Cancelado) e `MonthlyFee`/`Payment` nunca são removidos; todas as mudanças são `UPDATE` de estado ou `INSERT` de novos registros (ex.: Audit é só-inserção). Consequência: nenhuma operação de caso de uso expõe exclusão; migrações do EF Core não precisam prever cascata de exclusão.

**ADR-06 — Fuso horário: persistência em UTC, cálculo e exibição em America/Sao_Paulo.**
Contexto: requisito 26 exige interpretação e exibição em America/Sao_Paulo e semanas de segunda a domingo. Decisão: toda coluna de data/hora no PostgreSQL é `timestamptz` (armazenada internamente em UTC); a conversão para America/Sao_Paulo ocorre numa única função de domínio (`IClock`/`TimeZoneConverter`), usada por todas as regras de semana, vencimento e atraso. Consequência: evita ambiguidade de fuso ao comparar datas; um único ponto de verdade para a conversão, reutilizado pelas Propriedades 38 e 39.

**ADR-07 — Prevenção de agendamento duplicado via restrição de unicidade no banco, além da validação na aplicação.**
Contexto: "impedir reservas duplicadas" e RD-09 (no máximo uma de duas solicitações concorrentes é aceita). Decisão: a validação de Conflito_de_Agendamento ocorre na Application dentro de uma transação, e uma restrição de unicidade no PostgreSQL (índice único condicional sobre o horário ocupado, `WHERE status = 'Agendado'`) garante a regra mesmo sob concorrência. Uma violação de unicidade na escrita é traduzida para o motivo de negócio "conflito de agendamento". Consequência: a regra de não duplicidade não depende apenas de uma verificação otimista na aplicação; o banco é a última linha de defesa.

**ADR-08 — Autorização centralizada na camada de Application, não apenas em atributos do controller.**
Contexto: RD-08/2.5 exigem que a verificação de perfil valha "independentemente da interface de origem". Decisão: cada caso de uso recebe um contexto do usuário atual (perfil, identificador do Aluno quando aplicável) e verifica a autorização e o isolamento de dados internamente, antes de qualquer leitura/escrita; atributos de autorização no controller (`[Authorize(Roles = ...)]`) são uma camada adicional de defesa, não a única. Consequência: a regra de autorização é testável diretamente sobre os casos de uso, sem precisar subir um servidor HTTP; nenhuma regra de autorização é duplicada entre web e mobile, pois nenhum dos dois a implementa.

**ADR-09 — Parâmetros de domínio em Settings (chave/valor), não em constantes de código.**
Contexto: várias pendências (PEND-13, PEND-17, PEND-26, entre outras) preveem valores hoje provisórios que podem mudar por decisão do usuário, e RN-18 já prevê que o limite de recorrência seja editável no futuro. Decisão: todo valor de negócio hoje fixado provisoriamente (limite de recorrência, limites de frequência semanal, limites de dia de vencimento, tempo de vida do token) é lido de uma tabela `SettingParameter` (módulo Settings), nunca de uma constante compilada. Consequência: alterar esses valores no futuro não exige nova implantação de código; a interface de Configurações (RF-29) pode evoluir para editar esses parâmetros sem mudança de modelo.

**ADR-10 — Contratos compartilhados entre web e mobile via `packages/contracts`.**
Contexto: "não duplicar regras de negócio entre frontend e backend". Decisão: tipos de requisição/resposta, enumerações (perfis, situações, motivos de recusa) ficam definidos uma única vez em `packages/contracts`, consumidos por `apps/web` e `apps/mobile` através de `packages/api-client`. Esses pacotes contêm apenas tipos e chamadas HTTP, nunca lógica de validação de negócio. Consequência: qualquer mudança de contrato da API se propaga para os dois canais a partir de um único lugar.

## Components and Interfaces

Cada módulo expõe casos de uso na camada Application (ex.: `CreateSingleAppointmentUseCase`) e endpoints REST finos na Api que apenas traduzem HTTP ↔ caso de uso. Os endpoints abaixo são o contrato previsto para o MVP; a definição completa em OpenAPI pertence à fase de Backend (PROMPT 04), que deve implementá-los sem alterar o comportamento aqui descrito.

### Identity

**Responsabilidade:** autenticação e emissão de token; criação da conta de acesso de um Aluno (acionada pelo módulo Students); identificação do usuário autenticado para os demais módulos.

| Método | Rota | Perfil | Descrição |
|---|---|---|---|
| POST | `/api/auth/login` | Anônimo | Autentica usuário/senha (RD-07: mesmo endpoint para Aluno e Administrador); devolve token e perfil |
| GET | `/api/me` | Aluno, Administrador | Dados do usuário autenticado: perfil e, se Aluno, identificador do Aluno |

Exemplo de contrato (`POST /api/auth/login`):

```json
// Requisição
{ "username": "usuarioteste", "password": "senhateste" }

// Resposta 200
{ "token": "<jwt>", "expiresAt": "2025-03-10T12:00:00Z", "role": "Aluno", "studentId": "f3b1..." }

// Resposta 401 (credenciais inválidas) — Problem Details, ver Error Handling
{ "type": "https://vittanexo/erros/credenciais-invalidas", "title": "Credenciais inválidas", "status": 401 }
```

### Students

**Responsabilidade:** cadastro e edição de Alunos; parâmetros individuais (Frequência_Semanal, Dia_de_Vencimento, valor da mensalidade); aciona a criação da conta de acesso no módulo Identity.

| Método | Rota | Perfil | Descrição |
|---|---|---|---|
| POST | `/api/students` | Administrador | Cria o Aluno e a conta de acesso associada [PEND-11, PEND-12] |
| GET | `/api/students` | Administrador | Lista os Alunos cadastrados |
| GET | `/api/students/{id}` | Administrador | Detalhe de um Aluno |
| PUT | `/api/students/{id}` | Administrador | Atualiza dados cadastrais [PEND-11] |
| PUT | `/api/students/{id}/parameters` | Administrador | Atualiza Frequência_Semanal, Dia_de_Vencimento, valor da mensalidade [PEND-13, PEND-17, PEND-18] |
| PUT | `/api/students/{id}/credentials` | Administrador | Redefine usuário/senha do Aluno [PEND-12] |
| GET | `/api/me/profile` | Aluno | Próprios dados cadastrais |
| GET | `/api/me/weekly-frequency` | Aluno | Própria Frequência_Semanal contratada |

Não existe `POST` público de cadastro de Aluno (RN-03): o único caminho de criação é o Administrador autenticado chamando `POST /api/students`.

### Scheduling

**Responsabilidade:** Agendamento_Único, Agendamento_Recorrente, Ocorrência, cancelamento, transferência, validações de Conflito_de_Agendamento, Horário_Bloqueado e Frequência_Semanal.

| Método | Rota | Perfil | Descrição |
|---|---|---|---|
| GET | `/api/me/appointments` | Aluno | Minha agenda [PEND-10] |
| GET | `/api/appointments` | Administrador | Agenda geral de todos os Alunos [PEND-10] |
| POST | `/api/appointments` | Aluno | Cria Agendamento_Único para si [PEND-01, PEND-04] |
| POST | `/api/students/{studentId}/appointments` | Administrador | Cria Agendamento_Único para o Aluno informado [PEND-04, PEND-06] |
| POST | `/api/appointments/{id}/cancel` | Aluno (dono), Administrador | Cancela Agendamento [PEND-04, PEND-05] |
| POST | `/api/appointments/{id}/transfer` | Aluno (dono), Administrador | Transfere Agendamento [PEND-04, PEND-05, PEND-07] |
| POST | `/api/recurrences` | Aluno | Cria Agendamento_Recorrente para si [PEND-08, PEND-09] |
| POST | `/api/students/{studentId}/recurrences` | Administrador | Cria Agendamento_Recorrente para o Aluno informado |
| POST | `/api/occurrences/{id}/cancel` | Aluno (dono), Administrador | Cancela uma Ocorrência sem afetar a série |

Exemplo de contrato (`POST /api/appointments`):

```json
// Requisição
{ "scheduledAt": "2025-03-12T14:00:00-03:00" }

// Resposta 201
{ "id": "a1c2...", "studentId": "f3b1...", "scheduledAt": "2025-03-12T14:00:00-03:00", "status": "Agendado" }

// Resposta 409 (conflito) — Problem Details
{ "type": "https://vittanexo/erros/agendamento", "title": "Não foi possível agendar", "status": 409,
  "reason": "CONFLITO_DE_AGENDAMENTO" }
```

Exemplo de contrato (`POST /api/recurrences`), resposta parcial (RF-19/Requisito 11):

```json
{
  "recurrenceId": "r9f0...",
  "created": ["2025-03-12", "2025-03-19"],
  "notCreated": [
    { "date": "2025-03-26", "reason": "HORARIO_BLOQUEADO" }
  ]
}
```

### Payments

**Responsabilidade:** Mensalidade, Pagamento, cálculo de Situação_da_Mensalidade e de Acesso_com_Pendência.

| Método | Rota | Perfil | Descrição |
|---|---|---|---|
| GET | `/api/me/monthly-fees/current` | Aluno | Minha mensalidade do mês corrente [RD-11, PEND-16] |
| GET | `/api/me/financial-history` | Aluno | Meu histórico financeiro |
| GET | `/api/monthly-fees` | Administrador | Financeiro: mensalidades de todos com situação |
| GET | `/api/payments` | Administrador | Histórico de pagamentos de todos [PEND-19] |
| GET | `/api/students/{id}/financial-history` | Administrador | Histórico financeiro de um Aluno |
| POST | `/api/monthly-fees/{id}/payments` | Administrador | Registra Pagamento manual [PEND-19] |
| GET | `/api/students/pending` | Administrador | Alunos em Acesso_com_Pendência [RD-05, PEND-23] |

Exemplo de contrato (`GET /api/me/monthly-fees/current`):

```json
{ "referenceMonth": "2025-03-01", "amount": 250.00, "dueDate": "2025-03-10", "status": "Atrasada" }
```

### Audit

**Responsabilidade:** criar `Registro_de_Auditoria` para as operações relevantes dos demais módulos. Exposta internamente como `IAuditLogger.Record(...)`, chamada pelos casos de uso de Students, Scheduling e Payments ao final de cada operação relevante, dentro da mesma transação.

Não há endpoint de consulta de auditoria no MVP, conforme sugestão provisória de PEND-27 (sem tela de auditoria na lista de telas aprovada). Ponto de variação: um endpoint `GET /api/audit-logs` (somente Administrador) pode ser adicionado sem mudar o esquema, caso o usuário decida diferente (ver "Decisões Dependentes de Pendências").

### Settings

**Responsabilidade:** manter parâmetros de domínio configuráveis (ADR-09), com o Limite_Máximo_de_Recorrência (RF-28) como único parâmetro com valor inicial definido pelo escopo aprovado (12 meses).

| Método | Rota | Perfil | Descrição |
|---|---|---|---|
| GET | `/api/settings/recurrence-limit` | Administrador | Limite_Máximo_de_Recorrência vigente |

O módulo de Scheduling consulta este valor (ou a interface interna equivalente `ISettingsProvider`) a cada validação de Período_de_Recorrência (requisito 23.2), nunca uma constante fixa no código.

### Autenticação simplificada do MVP

Ponto de variação para PEND-12. Desenho adotado: login por usuário/senha emite um JWT assinado pelo backend, contendo o perfil e, se Aluno, o identificador do Aluno; o cliente envia o token no cabeçalho `Authorization: Bearer`; o tempo de vida do token é um parâmetro em Settings. Não há OAuth externo, SSO ou cadastro público. A senha é armazenada com hash irreversível (ADR-03). Reset de senha de Aluno é feito pelo Administrador (`PUT /api/students/{id}/credentials`); autoatendimento de troca/recuperação de senha pelo próprio Aluno não está no MVP (premissa provisória de PEND-12).

### Autorização por perfil

Cada caso de uso recebe um `CurrentUserContext` (perfil + identificador do Aluno, quando aplicável), resolvido pela Api a partir do token e repassado à Application (ADR-08). Duas regras gerais, válidas para todos os módulos:

1. **Isolamento do Aluno**: todo caso de uso que lê ou escreve Agendamento, Mensalidade ou Pagamento filtra implicitamente pelo `studentId` do usuário atual quando o perfil é Aluno; nunca aceita um `studentId` diferente informado pela requisição nesse caso.
2. **Operações exclusivas do Administrador**: casos de uso de cadastro de Aluno, parâmetros individuais, registro de Pagamento e agendamento em nome de terceiros verificam `Perfil == Administrador` antes de qualquer efeito; a verificação ocorre uma única vez, no caso de uso, não repetida nos controllers de cada canal.

### Regras de domínio centrais

Descritas aqui como funções puras da camada Domain, para que a fase de Backend as implemente sem reinterpretar a regra:

```text
CalcularSemana(data, fuso="America/Sao_Paulo") -> (inicioSegunda 00:00, fimDomingo 23:59:59)

ContarAgendamentosNaSemana(alunoId, semana) ->
    quantidade de Appointment com StudentId = alunoId, Status = Agendado,
    cujo ScheduledAt (convertido para America/Sao_Paulo) cai dentro de `semana`   // RD-01

ValidarAgendamento(solicitante, aluno, dataHora) ->
    SE existe Appointment Agendado no mesmo instante (ou mesmo recurso, conforme PEND-02) -> recusa "conflito de agendamento"
    SE dataHora coincide com BlockedSlot vigente -> recusa "horário bloqueado"
    SE solicitante é Aluno E ContarAgendamentosNaSemana(aluno, semana(dataHora)) >= aluno.WeeklyFrequency -> recusa "limite de frequência semanal excedido"
    SENÃO -> aprova

GerarOcorrenciasRecorrente(aluno, inicio, horario, periodoMeses, limiteVigente) ->
    SE periodoMeses < 1 OU periodoMeses > limiteVigente -> recusa, informa limiteVigente
    PARA CADA data candidata (semanal, a partir de `inicio`, dentro de `periodoMeses`):
        resultado = ValidarAgendamento(solicitante, aluno, data+horario)
        SE aprovado -> cria Ocorrência; SENÃO -> registra data+motivo em "não criadas"
    RETORNA { criadas, naoCriadas (com motivo) }

CalcularVencimento(mesReferencia, diaVencimento) -> data dentro de mesReferencia, ajustada para o último dia do mês quando diaVencimento não existir nesse mês   // PEND-17

CalcularSituacaoMensalidade(mensalidade, dataAtual) ->
    SE mensalidade.PaidAt != nulo -> "Paga"
    SENÃO SE dataAtual <= mensalidade.DueDate -> "Em_Aberto"
    SENÃO -> "Atrasada"

CalcularAcessoDoAluno(aluno, dataAtual) ->
    SE existe alguma MonthlyFee do aluno com CalcularSituacaoMensalidade(..., dataAtual) == "Atrasada" -> "Acesso_com_Pendência"
    SENÃO -> "Acesso_Normal"
```

### Contratos compartilhados com web e mobile

`packages/contracts` define, em TypeScript, os DTOs de requisição/resposta acima, as enumerações (`Role`, `AppointmentStatus`, `MonthlyFeeStatus`, motivos de recusa como `CONFLITO_DE_AGENDAMENTO`) e nada além disso — nenhuma função de validação de negócio. `packages/api-client` expõe um cliente HTTP tipado (ex.: um método por endpoint) usado por `apps/web` e `apps/mobile`; a lógica de cada tela decide apenas o que exibir a partir da resposta do backend, nunca recalcula se uma regra deveria ter sido aceita ou recusada.

## Data Models

### Diagrama entidade-relacionamento

```mermaid
erDiagram
    USER ||--o| STUDENT : "representa (quando Role=Aluno)"
    STUDENT ||--o{ APPOINTMENT : possui
    STUDENT ||--o{ RECURRENCE : possui
    RECURRENCE ||--o{ APPOINTMENT : "gera (ocorrências)"
    STUDENT ||--o{ MONTHLY_FEE : possui
    MONTHLY_FEE ||--o| PAYMENT : "quitada por"
    USER ||--o{ AUDIT_LOG : autor
    USER ||--o{ APPOINTMENT : cria
    USER ||--o{ PAYMENT : registra
```

### Entidades por módulo

**Identity**

```text
User
  Id            Guid (PK)
  Username      string, único, não vazio
  PasswordHash  string, não recuperável (ADR-03)
  Role          enum { Aluno, Administrador }
  StudentId     Guid? (FK Student, obrigatório quando Role=Aluno, nulo quando Administrador)
  IsSeedAccount bool (marca contas de dev/demonstração — RF-02, requisitos 1.5/1.6)
  CreatedAt     timestamptz (UTC)
```

**Students**

```text
Student
  Id                 Guid (PK)
  FullName           string, obrigatório                         [PEND-11]
  Phone, Email       string?, opcionais                           [PEND-11]
  WeeklyFrequency    int, limites em Settings                     [PEND-13]
  DueDay             int, padrão 10, limites em Settings          [PEND-17]
  MonthlyFeeAmount   decimal(10,2)                                [PEND-18]
  CreatedAt, UpdatedAt  timestamptz (UTC)
```

**Scheduling**

```text
Appointment
  Id            Guid (PK)
  StudentId     Guid (FK Student)
  ScheduledAt   timestamptz (UTC; instante da aula)
  Status        enum { Agendado, Cancelado }
  RecurrenceId  Guid? (FK Recurrence; nulo quando Agendamento_Único)
  CreatedBy     Guid (FK User)
  CreatedAt     timestamptz
  CancelledAt   timestamptz?
  RowVersion    byte[] (token de concorrência otimista)
  -- O valor anterior a uma transferência não é um campo desta tabela: é preservado
  -- no Registro_de_Auditoria da operação de transferência (OldValue/NewValue), conforme RD-02.

Recurrence
  Id                           Guid (PK)
  StudentId                    Guid (FK Student)
  StartDate                    date
  TimeOfDay                    time
  DayOfWeek                    enum (derivado de StartDate)                [PEND-08]
  PeriodMonths                 int (1..limite vigente na criação)
  MaxRecurrenceMonthsSnapshot  int (limite vigente no momento da criação, para histórico)
  CreatedBy, CreatedAt         Guid / timestamptz

BlockedSlot                                                               [PEND-03]
  Id          Guid (PK)
  Kind        enum { DataHoraEspecifica, RecorrenteSemanal }
  SpecificDate date?
  DayOfWeek   enum?
  StartTime, EndTime  time
  Reason      string?
  CreatedBy, CreatedAt  Guid / timestamptz
```

**Payments**

```text
MonthlyFee
  Id              Guid (PK)
  StudentId       Guid (FK Student)
  ReferenceMonth  date (primeiro dia do mês; único por StudentId+ReferenceMonth)   [PEND-16]
  Amount          decimal(10,2) (snapshot do valor do Aluno na geração)            [PEND-18]
  DueDate         date (calculada — CalcularVencimento)                            [PEND-17]
  PaidAt          timestamptz? (nulo até o pagamento)
  CreatedAt       timestamptz
  -- Situação (Em_Aberto/Atrasada/Paga) NÃO é coluna: é calculada (ADR-04)

Payment
  Id             Guid (PK)
  MonthlyFeeId   Guid (FK MonthlyFee, único — um Pagamento por Mensalidade no MVP)  [PEND-19, PEND-20]
  Amount         decimal(10,2)
  PaidAt         timestamptz (informado pelo Administrador)                        [PEND-19]
  RegisteredBy   Guid (FK User)
  CreatedAt      timestamptz
```

**Audit**

```text
AuditLog
  Id                  Guid (PK)
  ActorUserId         Guid (FK User)
  ActorRole           enum (snapshot do perfil no momento do registro)
  Timestamp           timestamptz (UTC)
  OperationType       enum extensível (AppointmentCreated, AppointmentCancelled, AppointmentTransferred,
                       RecurrenceCreated, OccurrenceCancelled, StudentCreated, StudentUpdated,
                       StudentParametersChanged, PaymentRegistered, ...)                      [RD-10, PEND-27]
  AffectedEntityType  string
  AffectedEntityId    Guid
  OldValue, NewValue  jsonb?
  -- Tabela somente-inserção: nenhum caso de uso expõe UPDATE/DELETE sobre AuditLog (RD-10, ADR-05)
```

**Settings**

```text
SettingParameter
  Key          string (PK) — ex.: "Scheduling.MaxRecurrenceMonths"
  Value        string/jsonb
  Description  string
  UpdatedAt, UpdatedBy  timestamptz? / Guid? (para quando se tornar editável — RN-18, PEND-26)
```

### Regras de integridade

- `User.Username` único; `MonthlyFee (StudentId, ReferenceMonth)` único (requisito 15.1); `Payment.MonthlyFeeId` único no MVP (uma Mensalidade tem no máximo um Pagamento, PEND-19/20 sem parcial/estorno).
- Todas as chaves estrangeiras usam `ON DELETE RESTRICT`: nenhuma exclusão em cascata é permitida, consistente com RN-38/ADR-05 (não há exclusão física de nenhum lado da relação).
- Restrições de intervalo (`CHECK`) para `WeeklyFrequency > 0`, `DueDay BETWEEN 1 AND 28` e `PeriodMonths >= 1` usam os limites provisórios hoje; os limites exatos ficam em Settings e são revalidados na Application a cada escrita, pois o limite de `PeriodMonths` depende de um valor dinâmico que uma `CHECK` constraint não acompanha.
- Índice único condicional para impedir agendamento duplicado (ADR-07): único sobre `ScheduledAt` **onde** `Status = 'Agendado'`, no nível de capacidade assumido pela premissa provisória de PEND-02 (um Aluno por horário, sem recurso compartilhado); ver variação em "Decisões Dependentes de Pendências".
- Nenhuma tabela deste domínio permite `DELETE` pelas camadas superiores; apenas `INSERT` e, quando aplicável, `UPDATE` de campos de estado (`Status`, `PaidAt`).

### Tratamento de concorrência

- **Agendamento**: criação dentro de uma transação; a restrição de unicidade condicional captura a corrida entre duas solicitações pelo mesmo horário (RD-09); a exceção de violação de unicidade é traduzida para o motivo de negócio "conflito de agendamento" em vez de erro técnico.
- **Cancelamento/transferência**: `RowVersion` (token de concorrência otimista do EF Core) em `Appointment` detecta edição concorrente do mesmo registro; conflito de versão é reportado como "o agendamento foi alterado por outra operação, tente novamente".
- **Mensalidade/Pagamento**: a restrição de unicidade em `Payment.MonthlyFeeId` impede registrar dois pagamentos para a mesma Mensalidade mesmo sob concorrência (reforça RD-12 a nível de banco).
- Nenhuma operação deste domínio depende de bloqueio pessimista de longa duração; todas as transações são curtas (uma requisição HTTP).

## Correctness Properties

*Uma propriedade é uma característica ou comportamento que deve se manter verdadeiro em todas as execuções válidas de um sistema — essencialmente, uma afirmação formal sobre o que o sistema deve fazer. As propriedades funcionam como ponte entre as especificações legíveis por humanos e garantias de correção verificáveis por máquina.*

As propriedades abaixo foram derivadas da análise de testabilidade de cada critério de aceitação do `requirements.md` (prework), com consolidação de critérios redundantes ou que descrevem o mesmo comportamento sob perfis diferentes. Elas cobrem a lógica pura dos módulos Scheduling, Payments, Students, Identity e Audit, implementável e testável no backend (camadas Domain/Application) na fase de Backend (PROMPT 04), com a biblioteca de testes de propriedade indicada na seção "Testing Strategy". Critérios puramente de interface (existência de telas, conteúdo de Dashboard/Configurações ainda não definido) não geram propriedade; estão listados como exemplo ou como dependentes de pendência na seção final deste documento.

### Property 1: Isolamento de dados do Aluno

Para qualquer Aluno autenticado e qualquer conjunto de Agendamentos, Mensalidades e Pagamentos pertencentes a outros Alunos, as operações de consulta e de modificação executadas por esse Aluno retornam e afetam exclusivamente os registros do próprio Aluno, nunca os de outro Aluno.

**Validates: Requirements 2.1, 2.2, 3.1, 3.2, 19.2**

### Property 2: Operações exclusivas do Administrador

Para qualquer operação classificada como exclusiva do Administrador (criação de conta de Aluno, consulta ou modificação de Agendamentos de qualquer Aluno, registro de Pagamento), uma solicitação com perfil Aluno é sempre recusada e uma solicitação equivalente com perfil Administrador é sempre autorizada.

**Validates: Requirements 1.4, 2.3, 2.4, 16.2**

### Property 3: Autenticação com credenciais válidas libera o perfil correto

Para qualquer combinação de usuário e senha correspondente a uma conta existente, autenticar com esses valores sempre libera exatamente o conjunto de funções do Perfil associado a essa conta.

**Validates: Requirements 1.1**

### Property 4: Recusa de credenciais inválidas sem indicar o campo

Para qualquer combinação de usuário e senha em que ao menos um dos dois não corresponda a uma conta válida, o Sistema sempre recusa o acesso com uma mensagem que não identifica qual dos dois campos está incorreto.

**Validates: Requirements 1.2**

### Property 5: Senha armazenada é irreversível

Para qualquer senha válida gerada aleatoriamente, o valor armazenado para essa senha nunca é igual ao valor original e não permite recuperar o valor original a partir dele.

**Validates: Requirements 1.3**

### Property 6: Agenda geral identifica o Aluno de cada agendamento

Para qualquer conjunto de Alunos e Agendamentos gerado aleatoriamente, a Agenda geral exibida ao Administrador contém todos os Agendamentos de todos os Alunos e cada item exibido identifica o Aluno ao qual pertence.

**Validates: Requirements 4.1, 4.2**

### Property 7: Criação de Agendamento_Único obedece a todas as regras aplicáveis

Para qualquer solicitação de Agendamento_Único, feita por um Aluno para si mesmo ou por um Administrador para qualquer Aluno, o Sistema cria o Agendamento com situação Agendado se, e somente se, a data e o horário solicitados não gerarem Conflito_de_Agendamento, não coincidirem com um Horário_Bloqueado e, quando solicitado por um Aluno, não excederem a Frequência_Semanal do Aluno na semana correspondente; caso contrário, recusa e informa o motivo correspondente.

**Validates: Requirements 5.1, 5.2, 5.3, 6.1, 6.2, 6.3, 6.5, 7.1, 7.2**

### Property 8: Administrador dispensa a verificação de frequência semanal

Para qualquer quantidade de Agendamentos já existentes de um Aluno numa semana, uma solicitação de Agendamento feita por um Administrador para esse Aluno nunca é recusada por motivo de limite de frequência semanal.

**Validates: Requirements 7.3**

### Property 9: Concorrência — no máximo uma de duas solicitações conflitantes é aceita

Para quaisquer duas solicitações de Agendamento que disputem a mesma data e horário e cuja aceitação simultânea geraria Conflito_de_Agendamento, o resultado final do Sistema aceita no máximo uma das duas solicitações.

**Validates: Requirements 6.4**

### Property 10: Cancelamento altera a situação e preserva o registro

Para qualquer Agendamento ou Ocorrência com situação Agendado, pertencente a um Aluno, solicitado para cancelamento pelo próprio Aluno ou por um Administrador, o Sistema altera a situação para Cancelado, mantém o registro no histórico e, quando se trata de uma Ocorrência, não altera as demais Ocorrências do mesmo Agendamento_Recorrente.

**Validates: Requirements 8.1, 8.2, 12.1, 12.2**

### Property 11: Verificação de frequência antes de confirmar cancelamento

Para qualquer cancelamento solicitado por um Aluno, o Sistema sempre verifica as regras de Frequência_Semanal aplicáveis ao cancelamento antes de confirmar a mudança de situação do Agendamento.

**Validates: Requirements 8.3**

### Property 12: Cancelamento é recusado fora da situação Agendado

Para qualquer Agendamento ou Ocorrência cuja situação não seja Agendado, uma solicitação de cancelamento é sempre recusada e o Sistema informa a situação atual do registro.

**Validates: Requirements 8.4**

### Property 13: Transferência válida atualiza o Agendamento e preserva o valor original

Para qualquer Agendamento com situação Agendado e qualquer nova data e horário que atendam a todas as validações aplicáveis ao solicitante, a transferência altera o Agendamento para a nova data e horário e o registro mantido no histórico contém o valor original anterior à transferência.

**Validates: Requirements 9.1, 9.2, 9.4**

### Property 14: Transferência inválida preserva o Agendamento original

Para qualquer Agendamento com situação Agendado e qualquer nova data e horário que violem ao menos uma validação aplicável, a tentativa de transferência mantém o Agendamento original inalterado.

**Validates: Requirements 9.3**

### Property 15: Geração de recorrência respeita o período e o limite vigente

Para qualquer data de início, horário e Período_de_Recorrência dentro do intervalo entre 1 mês e o Limite_Máximo_de_Recorrência vigente no momento da solicitação, o Sistema gera exatamente uma Ocorrência candidata para cada repetição semanal dentro do período solicitado, tanto para solicitações de Aluno quanto de Administrador; para qualquer Período_de_Recorrência fora desse intervalo, o Sistema recusa a solicitação e informa o Limite_Máximo_de_Recorrência vigente.

**Validates: Requirements 10.2, 10.3, 10.4, 10.5, 23.2**

### Property 16: Ocorrências inválidas são omitidas sem impedir as demais

Para qualquer conjunto de Ocorrências candidatas geradas numa solicitação de Agendamento_Recorrente, cada Ocorrência é avaliada individualmente quanto a Conflito_de_Agendamento, Horário_Bloqueado e Frequência_Semanal, e a existência de uma Ocorrência inválida nunca impede a criação das demais Ocorrências válidas da mesma série.

**Validates: Requirements 10.6, 10.7**

### Property 17: Particionamento completo entre ocorrências criadas e não criadas

Para qualquer solicitação de Agendamento_Recorrente, o conjunto das datas informadas como criadas e o conjunto das datas informadas como não criadas são disjuntos, sua união corresponde exatamente a todas as datas candidatas do período solicitado, e cada data não criada vem acompanhada de um motivo entre conflito de agendamento, horário bloqueado ou limite de frequência semanal excedido, correspondente à causa real da rejeição.

**Validates: Requirements 11.1, 11.2, 11.3, 11.4**

### Property 18: Validação de cadastro aceita dados válidos e recusa dados inválidos

Para qualquer submissão de cadastro de Aluno pelo Administrador contendo todos os dados obrigatórios válidos, o Sistema cria o cadastro; para qualquer submissão com ao menos um dado obrigatório ausente ou inválido, o Sistema recusa a submissão e indica os campos com problema, sem criar o cadastro.

**Validates: Requirements 13.1, 13.4**

### Property 19: Round trip de criação de conta de acesso ao cadastrar Aluno

Para qualquer cadastro de Aluno criado com sucesso, existe uma conta de acesso correspondente, com usuário e senha, criada pelo Módulo_de_Identidade.

**Validates: Requirements 13.2**

### Property 20: Edição de cadastro atualiza os dados persistidos

Para qualquer cadastro de Aluno existente e qualquer conjunto de alterações válidas submetidas pelo Administrador, o cadastro consultado após a submissão reflete exatamente os novos valores.

**Validates: Requirements 13.3**

### Property 21: Lista de Alunos corresponde ao conjunto cadastrado

Para qualquer conjunto de Alunos cadastrados gerado aleatoriamente, a lista exibida em Gestão de alunos corresponde exatamente ao conjunto de Alunos persistidos no momento da consulta.

**Validates: Requirements 13.5**

### Property 22: Parâmetros individuais do Aluno respeitam limites e fazem round trip

Para qualquer Aluno e qualquer valor válido de Frequência_Semanal, Dia_de_Vencimento ou valor de mensalidade definido pelo Administrador, consultar esse parâmetro em seguida retorna o mesmo valor definido; para qualquer valor fora dos limites válidos vigentes, o Sistema recusa o valor e informa o limite violado, sem alterar o parâmetro anterior.

**Validates: Requirements 14.1, 14.2, 14.3, 14.5**

### Property 23: Dia de vencimento padrão quando omitido

Para qualquer cadastro de Aluno submetido sem informar o Dia_de_Vencimento, o Dia_de_Vencimento do Aluno criado é sempre 10.

**Validates: Requirements 14.4**

### Property 24: Unicidade e consistência da Mensalidade por mês e por Aluno

Para qualquer Aluno e qualquer conjunto de meses gerado aleatoriamente, nunca existe mais de um registro de Mensalidade para o mesmo Aluno e o mesmo mês de referência, e toda Mensalidade criada contém mês de referência, valor, data de vencimento e situação consistentes com os parâmetros do Aluno vigentes no momento da geração.

**Validates: Requirements 15.1, 15.2, 15.3**

### Property 25: Registro de pagamento quita a mensalidade e é idempotente

Para qualquer Mensalidade com situação Em_Aberto ou Atrasada, registrar um Pagamento altera sua situação para Paga e mantém o registro do Pagamento no histórico; para qualquer Mensalidade já com situação Paga, uma nova tentativa de registrar Pagamento é sempre recusada e não altera o histórico existente.

**Validates: Requirements 16.1, 16.3**

### Property 26: Classificação da Situação_da_Mensalidade é função pura da data

Para qualquer Mensalidade não paga e qualquer Data_Atual, a Situação_da_Mensalidade calculada é Em_Aberto se, e somente se, a Data_Atual for anterior ou igual à data de vencimento, e é Atrasada se, e somente se, a Data_Atual for posterior à data de vencimento a partir de 00:00 do dia seguinte, em America/Sao_Paulo, sem necessidade de qualquer ação do Administrador.

**Validates: Requirements 17.1, 17.2, 17.3, 26.4**

### Property 27: Equivalência entre Mensalidade Atrasada e Acesso_com_Pendência

Para qualquer Aluno e qualquer conjunto de Mensalidades geradas aleatoriamente, o Aluno está em Acesso_com_Pendência se, e somente se, existe ao menos uma Mensalidade com situação Atrasada entre as suas Mensalidades.

**Validates: Requirements 17.4, 17.5**

### Property 28: Indicação de pendência reflete o estado calculado

Para qualquer Aluno, a indicação "Acesso com pendência" é exibida se, e somente se, o estado calculado para esse Aluno nesse momento for Acesso_com_Pendência.

**Validates: Requirements 17.6**

### Property 29: Leitura permanece disponível durante a pendência

Para qualquer Aluno em Acesso_com_Pendência, consultar a própria agenda, as próprias Mensalidades e o próprio histórico de Pagamentos sempre é permitido, independentemente da quantidade de Mensalidades Atrasadas.

**Validates: Requirements 3.3, 18.1**

### Property 30: Escrita na agenda é recusada durante a pendência, exceto para o Administrador

Para qualquer Aluno em Acesso_com_Pendência, uma solicitação desse Aluno para criar, cancelar ou transferir um Agendamento ou uma Ocorrência é sempre recusada com o motivo "Acesso com pendência"; para a mesma solicitação feita por um Administrador em nome desse Aluno, a operação é sempre permitida.

**Validates: Requirements 18.2, 18.3, 18.4, 18.5**

### Property 31: Quitação da última Mensalidade Atrasada restabelece o acesso automaticamente

Para qualquer Aluno com uma ou mais Mensalidades Atrasadas, para qualquer ordem em que essas Mensalidades sejam quitadas, no momento em que a última Mensalidade Atrasada é paga, o Aluno passa a Acesso_Normal e as ações de agendar, cancelar e transferir ficam liberadas sem qualquer ação adicional do Aluno ou do Administrador.

**Validates: Requirements 18.6**

### Property 32: Consulta financeira e de frequência do Aluno reflete os próprios dados

Para qualquer Aluno autenticado, a mensalidade exibida em Minha mensalidade corresponde à Mensalidade cujo mês de referência é o mês corrente do próprio Aluno, o histórico financeiro exibido corresponde exatamente às Mensalidades e Pagamentos do próprio Aluno, a frequência semanal exibida corresponde ao valor configurado pelo Administrador para esse Aluno, e os dados exibidos em Perfil correspondem ao cadastro do próprio Aluno.

**Validates: Requirements 19.1, 19.3, 21.2**

### Property 33: Consulta financeira administrativa é completa e filtrável por Aluno

Para qualquer conjunto de Alunos e Mensalidades gerado aleatoriamente, a visão Financeiro exibida ao Administrador contém as Mensalidades de todos os Alunos com a respectiva situação, o Histórico de pagamentos contém todos os Pagamentos registrados identificando o Aluno e a Mensalidade quitada, e, ao selecionar um Aluno específico, o histórico exibido corresponde exatamente às Mensalidades e Pagamentos desse Aluno.

**Validates: Requirements 20.1, 20.2, 20.3**

### Property 34: Lista de Alunos com pagamentos pendentes corresponde aos alunos em pendência

Para qualquer conjunto de Alunos gerado aleatoriamente, a lista de Alunos com pagamentos pendentes exibida ao Administrador corresponde exatamente ao conjunto de Alunos em Acesso_com_Pendência nesse momento.

**Validates: Requirements 20.4**

### Property 35: Toda operação relevante gera um registro de auditoria correto

Para qualquer operação dentre as consideradas relevantes (criação, cancelamento e transferência de Agendamento; criação de Agendamento_Recorrente; cancelamento de Ocorrência; cadastro e edição de Aluno; definição e alteração de Frequência_Semanal, Dia_de_Vencimento e valor da mensalidade; registro de Pagamento), executada por um Aluno ou por um Administrador, a conclusão da operação sempre cria exatamente um Registro_de_Auditoria com autor, Perfil do autor, data e hora, tipo da operação e o registro afetado correspondentes à operação executada.

**Validates: Requirements 24.1, 24.2, 24.3**

### Property 36: Registros de auditoria são imutáveis

Para qualquer Registro_de_Auditoria criado, nenhuma sequência de operações do Sistema é capaz de alterar seu conteúdo ou de removê-lo.

**Validates: Requirements 24.4**

### Property 37: Nenhum registro é fisicamente excluído

Para qualquer Agendamento, Mensalidade ou Pagamento criado, o registro permanece consultável após qualquer sequência de operações do domínio, podendo ter sua situação alterada (por exemplo, para Cancelado ou Paga), mas nunca deixando de existir na base de dados.

**Validates: Requirements 15.4, 25.1**

### Property 38: Cálculo de fuso horário é consistente em America/Sao_Paulo

Para qualquer instante de tempo armazenado internamente, a conversão usada para exibição e para cálculo de vencimento e de atraso sempre interpreta esse instante no fuso America/Sao_Paulo, independentemente do fuso horário do servidor ou do dispositivo cliente.

**Validates: Requirements 26.1, 26.3**

### Property 39: Cálculo de semana delimita corretamente segunda a domingo

Para qualquer data gerada aleatoriamente, a semana calculada para essa data começa na segunda-feira imediatamente anterior ou igual a ela às 00:00 e termina no domingo seguinte às 23:59:59, ambos em America/Sao_Paulo.

**Validates: Requirements 26.2**

## Error Handling

### Formato de erro

Toda resposta de erro da API segue **Problem Details** (RFC 7807): `type`, `title`, `status` e, quando aplicável, a extensão `reason` com um código estável de motivo de negócio. O campo `reason` é o único dado que os front-ends usam para decidir a mensagem a exibir (traduzida em `packages/contracts`); nenhum front-end reavalia se a recusa deveria ter ocorrido.

### Catálogo de motivos de negócio

| `reason` | HTTP | Origem |
|---|---|---|
| `CREDENCIAIS_INVALIDAS` | 401 | Login (requisito 1.2) |
| `PERFIL_NAO_AUTORIZADO` | 403 | Operação exclusiva de outro perfil (requisito 2.3) |
| `REGISTRO_DE_OUTRO_ALUNO` | 403 | Isolamento de dados (requisito 2.2) |
| `CONFLITO_DE_AGENDAMENTO` | 409 | Requisito 6.1 |
| `HORARIO_BLOQUEADO` | 409 | Requisito 6.2 |
| `LIMITE_DE_FREQUENCIA_EXCEDIDO` | 409 | Requisito 7.1 |
| `ACESSO_COM_PENDENCIA` | 403 | Requisitos 18.2, 18.3, 18.4 |
| `AGENDAMENTO_NAO_ESTA_AGENDADO` | 409 | Requisito 8.4 (RD-06) |
| `PERIODO_DE_RECORRENCIA_INVALIDO` | 422 | Requisito 10.5 |
| `MENSALIDADE_JA_PAGA` | 409 | Requisito 16.3 (RD-12) |
| `DADO_OBRIGATORIO_INVALIDO` | 422 | Requisito 13.4 |
| `LIMITE_DE_PARAMETRO_VIOLADO` | 422 | Requisito 14.5 |
| `CONFLITO_DE_CONCORRENCIA` | 409 | Atualização concorrente do mesmo Agendamento (RowVersion) |

### Tratamento por camada

- **Domain**: expõe o resultado de uma validação como um tipo de resultado explícito (sucesso ou motivo de recusa), não como exceção, para os casos previstos nas regras de negócio (conflito, bloqueio, frequência, pendência, limites). Exceções de domínio existem apenas para violação de invariante (estado impossível).
- **Application**: converte o resultado do Domain em uma resposta de caso de uso (sucesso ou motivo); não captura exceções de infraestrutura, apenas propaga.
- **Infrastructure**: traduz violações de restrição do banco (ex.: índice único de agendamento duplicado) para o motivo de negócio equivalente, em vez de deixar vazar a exceção do driver do PostgreSQL.
- **Api**: um middleware central de tratamento de exceções converte qualquer exceção não tratada em uma resposta 500 genérica (sem detalhes internos) e registra o erro no log do servidor; resultados de caso de uso com motivo de recusa são convertidos para o Problem Details correspondente, com o `reason` do catálogo acima.

### Auditoria de tentativas recusadas

Pela premissa provisória de PEND-24/PEND-27, tentativas bloqueadas (ex.: Aluno em pendência tentando agendar) não geram Registro_de_Auditoria no MVP — apenas a resposta de erro ao solicitante. Se a resposta do usuário exigir rastrear tentativas recusadas, isso se adiciona como um novo `OperationType` no catálogo de Audit, sem mudar o esquema (ver "Decisões Dependentes de Pendências", PEND-24 e PEND-27).

## Testing Strategy

### Abordagem dual

- **Testes de propriedade** (property-based testing) cobrem as 39 Propriedades de Corretude, cada uma com exatamente um teste automatizado.
- **Testes unitários** cobrem exemplos específicos, casos de borda e integração entre componentes (ex.: existência das telas/rotas do requisito 10.1/21.1/22.1, valor inicial do limite de recorrência do requisito 23.1), evitando duplicar o que já é coberto por propriedade.
- **Testes de integração** cobrem o comportamento de ponta a ponta contra um PostgreSQL real, com 1 a 3 exemplos representativos por fluxo — não propriedades, pois o alvo é a integração com o banco e com o pipeline HTTP, não a lógica pura.

### Biblioteca e configuração dos testes de propriedade

- Biblioteca: **FsCheck** (biblioteca de testes de propriedade madura para .NET), usada em `backend/VittaNexo.Tests/Property`. Testes de propriedade não são implementados do zero.
- Mínimo de 100 execuções por teste de propriedade (configuração do FsCheck).
- Cada teste referencia a propriedade do design por comentário, no formato:
  `// Feature: vittanexo-mvp, Property N: <texto da propriedade>`
- Geradores (Arbitraries) compartilhados entre testes de propriedade e, quando útil, entre testes unitários: `Student`, `Appointment`, `Recurrence`, `MonthlyFee`, `Payment`, `User`, datas/horários dentro e fora de America/Sao_Paulo.

### Testes unitários (exemplos e casos de borda)

- RD-06: cancelar um Agendamento já Cancelado é recusado.
- RD-12: registrar Pagamento de uma Mensalidade já Paga é recusado.
- Requisito 14.4: cadastro sem Dia_de_Vencimento informado recebe o valor 10.
- Requisito 1.5/1.6: contas semente presentes apenas quando o ambiente é de desenvolvimento/demonstração.
- Requisito 11.4 (caso extremo de Property 17): nenhuma ocorrência válida numa recorrência resulta em série "não criada" com todas as datas e motivos.
- Requisito 26.4 (caso extremo de Property 26): transição exata de Em_Aberto para Atrasada à meia-noite do dia seguinte ao vencimento, em America/Sao_Paulo.
- Requisitos 10.1, 21.1, 22.1: existência das rotas/telas previstas por perfil (verificação de contrato, não de lógica).
- Requisito 23.1: valor inicial do Limite_Máximo_de_Recorrência é 12 meses.

### Testes de integração

Executados contra PostgreSQL real (ex.: Testcontainers), subindo o pipeline HTTP completo (`WebApplicationFactory`), com 1 a 3 exemplos por fluxo:

- Login com conta semente de Aluno e de Administrador (ambiente de desenvolvimento).
- Criação de Agendamento_Único com conflito real detectado pela restrição de unicidade do banco (ADR-07).
- Criação de Agendamento_Recorrente com criação parcial (ao menos uma ocorrência omitida).
- Registro de Pagamento que quita a última Mensalidade Atrasada e libera o Aluno automaticamente (Property 31, de ponta a ponta).
- Persistência e leitura de um Registro_de_Auditoria após uma operação relevante.

### Fora do escopo desta fase

- Testes de front-end (web/mobile): a estratégia específica (snapshot, testes de componente, testes end-to-end) pertence às fases Mobile (PROMPT 05) e Web (PROMPT 06); aqui apenas se garante que os contratos compartilhados (`packages/contracts`) tornam esses testes possíveis sem duplicar regra de negócio.
- Testes de carga/desempenho: dependem de PEND-15 (escala de uso), ainda não respondida.
- Qualquer execução real de 100+ iterações contra PostgreSQL ou rede: os testes de propriedade operam sobre a camada Domain/Application em memória (sem I/O), reservando o banco real para os poucos testes de integração.

## Ambientes de Desenvolvimento e Produção

O backend é um único artefato implantável; a diferença entre ambientes é só de configuração (estilo *12-factor*), nunca de código ou de regra de negócio.

| Aspecto | Desenvolvimento/Demonstração | Produção |
|---|---|---|
| Banco de dados | PostgreSQL local (Docker Compose, criado na Fundação) ou Testcontainers nos testes | PostgreSQL gerenciado; string de conexão via variável de ambiente/secret, nunca em código |
| Credenciais iniciais (RF-02) | Semeadas automaticamente (`User.IsSeedAccount = true`) | Nunca semeadas; rotina de seed verifica `ASPNETCORE_ENVIRONMENT` e não executa (requisitos 1.5, 1.6) |
| OpenAPI/Swagger UI | Habilitado | Desabilitado ou protegido por autenticação adicional |
| CORS | Permissivo para `localhost` dos apps web/mobile | Restrito às origens conhecidas dos apps publicados |
| Logs | Nível detalhado (Debug/Information) | Nível reduzido (Warning/Error), sem dados sensíveis (senha, token) |
| Migrações do EF Core | Aplicadas automaticamente ao iniciar | Aplicadas por um passo controlado de implantação, não automaticamente a cada start |
| HTTPS | Opcional em localhost | Obrigatório |

O provisionamento de infraestrutura (nuvem, CI/CD, segredos) pertence às fases de Fundação e Integração (PROMPT 03 e 07); este design define apenas o contrato de configuração que essas fases devem respeitar.

## Decisões Dependentes de Pendências

Para cada pendência (`PEND-nn`) de `BUSINESS-RULES.md` que afeta a arquitetura, esta tabela indica a premissa provisória adotada no design (geralmente a sugestão provisória já registrada em `BUSINESS-RULES.md`, usada apenas para tornar o modelo concreto), o ponto de variação já previsto na arquitetura e o que muda se a resposta do usuário for diferente. Nenhuma destas premissas está aprovada; a resposta do usuário prevalece sobre qualquer uma delas.

| PEND | Tema | Premissa provisória adotada | Ponto de variação na arquitetura | Se a resposta for outra |
|---|---|---|---|---|
| PEND-01 | Estrutura das aulas | Duração única; sem grade fixa de horários no modelo | `Appointment.ScheduledAt` é um instante livre, sem slot pré-definido; grade/duração podem vir de Settings | Se houver múltiplas modalidades/durações, adicionar `ClassTypeId` a `Appointment` e regra de duração por tipo, sem alterar as demais entidades |
| PEND-02 | Capacidade e conflito | Capacidade 1 por horário, sem recurso compartilhado | Índice único condicional em `(ScheduledAt) WHERE Status='Agendado'` (ADR-07) | Se houver capacidade N ou recurso (sala/instrutor), o índice migra para `(ResourceId, ScheduledAt)` e a validação passa a contar ocupação vs. capacidade, com uma nova entidade `Resource` |
| PEND-03 | Horários bloqueados | Administrador gerencia bloqueios específicos ou recorrentes semanais; bloqueio novo não afeta Agendamentos existentes | Entidade `BlockedSlot` (Kind: específico/recorrente) já modelada | Se um bloqueio novo precisar cancelar/sinalizar Agendamentos existentes, adicionar um processo de revalidação acionado na criação do bloqueio |
| PEND-04 | Janelas de antecedência | Sem antecedência mínima; Aluno não agenda/cancela/transfere no passado; Administrador sem restrição de tempo | Política isolada (`SchedulingWindowPolicy`) parametrizável via Settings | Se houver antecedência mínima/máxima, os parâmetros em Settings passam a ter valor diferente de zero/ilimitado; sem mudança estrutural |

| PEND | Tema | Premissa provisória adotada | Ponto de variação na arquitetura | Se a resposta for outra |
|---|---|---|---|---|
| PEND-05 | Contagem de frequência; efeito de cancelamento/transferência | Contagem por Agendamentos "Agendado" na semana (RD-01); cancelar libera vaga na mesma semana; transferir libera na origem e consome no destino | `ContarAgendamentosNaSemana` é uma função pura, consultada antes de cada escrita, na mesma transação | Se a liberação valer entre semanas (reposição) ou houver limite de cancelamentos, a função de contagem precisa de um histórico de "créditos", exigindo nova entidade |
| PEND-06 | Administrador e regras de agendamento | Administrador ignora frequência; conflito e bloqueio valem para todos, inclusive Administrador | Parâmetro de política por perfil na mesma função de validação (`ValidarAgendamento`) | Se o Administrador puder sobrepor conflito/bloqueio, a função ganha um parâmetro adicional de "força", sem mudar o modelo de dados |
| PEND-07 | Transferência de ocorrência | Transferência altera somente a ocorrência selecionada; sem edição de série | `Appointment` único e `Occurrence` (Appointment com `RecurrenceId`) usam o mesmo caso de uso de transferência | Se for necessário transferir todas as próximas ocorrências, adicionar um caso de uso em lote que itera sobre `RecurrenceId`, sem mudar o esquema |
| PEND-08 | Formato da recorrência | Um dia da semana e um horário por série; término na última repetição dentro do período a partir do início; sem edição de série | `Recurrence.DayOfWeek` derivado de `StartDate`; `PeriodMonths` validado contra Settings | Se precisar de múltiplos dias por série, `Recurrence` ganha uma tabela `RecurrenceWeekday`; se precisar de edição de série, adicionar caso de uso que recalcula ocorrências futuras |
| PEND-09 | Criação parcial de recorrência | Cria as ocorrências válidas e informa as omitidas, sem confirmação prévia | `GerarOcorrenciasRecorrente` retorna um resultado agregado numa única chamada transacional | Se exigir prévia com confirmação, adicionar caso de uso `PreviewRecurrence` (mesma validação, sem persistir) seguido de `ConfirmRecurrence` |

| PEND | Tema | Premissa provisória adotada | Ponto de variação na arquitetura | Se a resposta for outra |
|---|---|---|---|---|
| PEND-10 | Visões da agenda | Mostra passadas e futuras; cancelados marcados; sem filtro obrigatório na agenda geral | Endpoints de agenda já aceitam parâmetros de consulta opcionais (`from`, `to`, `studentId`, `status`) | Se exigir paginação/filtros adicionais, a mesma assinatura já suporta extensão sem mudar o contrato base |
| PEND-11 | Dados cadastrais do Aluno | Campos mínimos: nome completo (obrigatório), telefone, e-mail; sem dados de saúde | `Student` com campos opcionais adicionais fáceis de anexar (tabela única) | Se exigir CPF/unicidade, adicionar coluna com índice único; se exigir dados de saúde, avaliar tabela própria por sensibilidade (LGPD) |
| PEND-12 | Credenciais, senha, sessão, Perfil | Administrador define usuário/senha inicial e pode redefinir; Perfil somente leitura; sem recuperação automática; sessão expira pelo tempo de vida do token | JWT com expiração configurável em Settings (ADR-02); endpoint isolado de redefinição pelo Administrador | Se o Aluno puder alterar a própria senha ou recuperar acesso, adicionar `PUT /api/me/password` e um fluxo de recuperação, sem mudar o modelo de `User` |
| PEND-13 | Frequência semanal: valores e alteração | Inteiro de 1 a 7; vigência imediata; Agendamentos existentes não são alterados | Limites em `SettingParameter` (`Students.WeeklyFrequency.Min/Max`), não em constante de código | Se a mudança exigir efeito retroativo, adicionar um processo de revalidação dos Agendamentos futuros ao salvar o novo valor |
| PEND-14 | Inativação de Aluno | Fora do MVP; `Student` sem campo de status de atividade | Campo `IsActive` pode ser adicionado futuramente (coluna nova, padrão `true`), sem quebrar o esquema | Se entrar no MVP, adicionar o campo e a regra de bloqueio de login/agendamento para Alunos inativos |

| PEND | Tema | Premissa provisória adotada | Ponto de variação na arquitetura | Se a resposta for outra |
|---|---|---|---|---|
| PEND-16 | Geração das mensalidades | Geração automática no início de cada mês; mensalidade cheia no mês do cadastro; sem lançamento retroativo | Rotina periódica em `VittaNexo.Infrastructure` (`IHostedService`) cria `MonthlyFee` ausentes para o mês corrente | Se a geração precisar ser proporcional ou antecipada em N dias, a lógica fica isolada em `MonthlyFeeGenerationService`, sem mudar o esquema |
| PEND-17 | Dia de vencimento | Dias 1 a 28; vencimento no mesmo mês de referência | Função pura `CalcularVencimento(mesReferencia, diaVencimento)` | Se precisar aceitar 1-31 com ajuste para meses curtos, a função já encapsula essa decisão, sem mudar o esquema |
| PEND-18 | Vigência de alteração de valor/vencimento | Alteração vale para mensalidades ainda não geradas; mensalidades em aberto e pagas não mudam | `MonthlyFee.Amount`/`DueDate` são um snapshot, não uma referência dinâmica ao `Student` | Se a alteração também devesse afetar mensalidades em aberto não pagas, trocar para reprocessar `MonthlyFee` com `PaidAt` nulo a partir da vigência |
| PEND-19 | Registro de pagamento | Pagamento integral; data informada pelo Administrador; sem forma de pagamento nem observação | `Payment.Amount`/`PaidAt` obrigatórios; colunas adicionais são aditivas | Se aceitar pagamento parcial, a relação `MonthlyFee`-`Payment` deixa de ser 1:1 e passa a ser 1:N, com soma dos `Payment` determinando a situação |
| PEND-20 | Correção/estorno de pagamento | Fora do MVP; sem caso de uso de estorno | `Payment` é imutável (sem update/delete expostos) | Se entrar, adicionar `PaymentReversal` como novo registro (não como exclusão do `Payment` original), preservando o histórico |

| PEND | Tema | Premissa provisória adotada | Ponto de variação na arquitetura | Se a resposta for outra |
|---|---|---|---|---|
| PEND-21 | Multa, juros e desconto | Nenhum encargo; valor devido = valor da mensalidade | `CalcularSituacaoMensalidade` e `Amount` não preveem encargo | Se entrar, adicionar `LateFeeAmount`/`DiscountAmount` calculados a partir de regras em Settings, sem alterar o fluxo de pagamento |
| PEND-22 | Várias mensalidades atrasadas | Acesso normal só retorna quando não resta nenhuma Mensalidade Atrasada; qualquer ordem de pagamento aceita | `CalcularAcessoDoAluno` recalcula a cada leitura, sem campo mutável dedicado (ADR-04) | Se a liberação puder ser parcial (ex.: tolerância), a função de cálculo ganha uma regra adicional, mas continua sendo o único ponto de verdade |
| PEND-23 | Lista de pagamentos pendentes | Somente Alunos com mensalidade atrasada; na área Financeiro | `GET /api/students/pending` reaproveita `CalcularAcessoDoAluno` | Se precisar incluir "a vencer" ou outros campos, é uma projeção adicional sobre os mesmos dados, sem nova tabela |
| PEND-24 | Efeitos da pendência sobre agenda existente | Agendamentos existentes permanecem; tentativas bloqueadas não geram auditoria | Nenhuma revalidação automática de `Appointment` ao entrar em pendência | Se exigir cancelamento automático/sinalização, adicionar um processo acionado pela mudança de situação da última Mensalidade; se exigir auditoria de tentativas bloqueadas, adicionar um `OperationType` ao catálogo de Audit |
| PEND-25 | Conteúdo do Dashboard | Sem conteúdo definido; nenhum endpoint dedicado neste design | A tela de Dashboard (fases Web/Mobile) pode compor dados de endpoints já existentes (pendentes, agenda do dia) | Se exigir indicadores agregados, adicionar `GET /api/dashboard/summary` como projeção de leitura, sem nova escrita |

| PEND | Tema | Premissa provisória adotada | Ponto de variação na arquitetura | Se a resposta for outra |
|---|---|---|---|---|
| PEND-26 | Conteúdo de Configurações | Somente o parâmetro de limite de recorrência existe no MVP, não editável pela UI | `SettingParameter` já é uma tabela chave/valor, pronta para novos parâmetros e para uma futura tela de edição (ADR-09) | Se mais itens entrarem (bloqueios, grade de horários), cada um é uma nova chave em Settings ou uma entidade própria (ex.: `BlockedSlot`), sem redesenhar o módulo |
| PEND-27 | Auditoria | Lista mínima de RD-10; login não registrado; sem tela de consulta; retenção indefinida; valores anterior/novo guardados | `AuditLog` já modelado com `OldValue`/`NewValue`; `OperationType` é uma enumeração extensível | Se login/tentativas bloqueadas precisarem ser auditados, adicionar valores ao catálogo de `OperationType`; se exigir tela de consulta, adicionar `GET /api/audit-logs` (somente Administrador) |
| PEND-28 | Canais por perfil | Ambos os perfis podem usar web e mobile | A API é agnóstica de canal; `apps/web` e `apps/mobile` consomem os mesmos contratos via `packages/api-client` | Se um perfil for restrito a um canal, é uma decisão de roteamento nas fases Web/Mobile, sem impacto no backend |
| PEND-29 | Moeda, idioma e formatos | BRL, pt-BR, dd/mm/aaaa, 24 horas | `Amount` é `decimal` sem moeda embutida no tipo; formatação de exibição fica em `packages/shared-utils` | Se exigir multi-moeda, adicionar campo `Currency` a `MonthlyFee`/`Payment`, sem afetar o restante do modelo |
| PEND-30 | Dados de demonstração | Poucos Alunos fictícios cobrindo os cenários principais | Seed é um script de infraestrutura (`VittaNexo.Infrastructure/Seed`), condicionado ao ambiente, não uma regra de domínio | Mudanças na quantidade/cenários de seed não afetam o modelo, apenas o script |

As pendências PEND-15 (escala de uso) não altera o modelo de dados neste MVP; impacta apenas dimensionamento de infraestrutura, tratado nas fases de Fundação/Integração, fora do escopo deste documento.

## Rastreabilidade das Regras Aprovadas e Derivadas (RN/RD)

Nenhuma regra aprovada (`RN-nn`) ou derivada (`RD-nn`) de `BUSINESS-RULES.md` foi descartada neste design. A tabela indica onde cada uma aparece.

| ID | Onde aparece neste design |
|---|---|
| RN-01 | Data Models (`User.Role`); Components (Autorização por perfil) |
| RN-02 | Data Models (`User.IsSeedAccount`); Ambientes (seed condicionado ao ambiente) |
| RN-03 | Components (Students: só `POST` por Administrador, sem rota pública) |
| RN-04 | Property 1; Property 2 |
| RN-05 | Property 1 |
| RN-06 | Property 2; Property 6 |
| RN-07 | Property 8 |
| RN-08 | Data Models (`Student.WeeklyFrequency`) |
| RN-09 | Property 7 |
| RN-10 | Property 11; Property 13 |
| RN-11 | Property 7; Property 9 |
| RN-12 | Property 7 |
| RN-13 | Property 35 |
| RN-14 | Property 32 |
| RN-15 | Components (endpoints de Agendamento_Único e Agendamento_Recorrente) |
| RN-16 | Data Models (`Recurrence`); Property 15 |
| RN-17 | Property 15 |
| RN-18 | ADR-09; Settings (`SettingParameter`); PEND-26 |
| RN-19 | Property 16 |
| RN-20 | Property 16 |
| RN-21 | Property 17 |

| ID | Onde aparece neste design |
|---|---|
| RN-22 | Property 10 |
| RN-23 | Property 23; Data Models (`Student.DueDay`) |
| RN-24 | Property 22 |
| RN-25 | Property 24 |
| RN-26 | Property 25; Components (Payments) |
| RN-27 | Property 37; Components (Histórico de pagamentos) |
| RN-28 | Property 26 |
| RN-29 | Property 27; Property 28 |
| RN-30 | Property 26 |
| RN-31 | Property 26; Property 27 |
| RN-32 | Property 29 |
| RN-33 | Property 30 |
| RN-34 | Property 30 |
| RN-35 | Property 31 |
| RN-36 | Property 38; ADR-06 |
| RN-37 | Property 39 |
| RN-38 | Property 37; ADR-05 |
| RN-39 | Architecture (estrutura de diretórios e dependências entre módulos) |
| RN-40 | Overview |
| RN-41 | Overview (esta fase decide a stack, aprovada à parte pelo usuário, mas não o design visual) |
| RD-01 | Property 7; Components (`ContarAgendamentosNaSemana`) |
| RD-02 | Property 13; Data Models (nota sobre preservação do valor original) |
| RD-03 | Property 16; Property 17 |
| RD-04 | Property 27 |
| RD-05 | Property 34 |
| RD-06 | Property 12; Property 14 |
| RD-07 | Components (Identity: endpoint único de login para ambos os perfis) |
| RD-08 | Property 4; Property 5; ADR-08 |
| RD-09 | Property 9; ADR-07 |
| RD-10 | Property 35; Property 36 |
| RD-11 | Property 32 |
| RD-12 | Property 25 |

## Status

| Item | Situação |
|---|---|
| Arquitetura técnica (este documento) | Aguardando aprovação do usuário |
| `tasks.md` | Não criado; depende da aprovação deste design |

Este documento não implementa código nem altera nenhum arquivo além de `design.md`. Após a aprovação do usuário, a próxima etapa deste fluxo é a criação de `tasks.md`, que só deve ocorrer mediante solicitação explícita.
