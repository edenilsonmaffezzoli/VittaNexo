# Design Document

> Documento de Design da Autenticação Integrada do VittaNexo, em português do Brasil. Títulos estruturais em inglês seguem o formato exigido pela ferramenta. Esta é a fase de **design técnico**: endpoints, DTOs, modelo de dados e fluxos. Nenhum código é implementado nesta fase; trechos de C#, SQL e TypeScript são **ilustrativos**, para orientar a fase de tarefas/implementação.

## Overview

Este design estende a especificação aprovada `vittanexo-mvp` (ADR-02, ADR-03, ADR-08, ADR-09, ADR-10) para cobrir integralmente os Requisitos 1 a 24 de `requirements.md` desta spec: cadastro só pelo Administrador, login, emissão e renovação de tokens com rotação, sessão por canal, logout, revogação, identificação do usuário autenticado, proteção de rotas, tratamento de sessão expirada nos clientes, proteção contra força bruta, redefinição de senha assistida pelo Administrador e auditoria desses eventos.

### Decisões aprovadas que este design implementa

- **D-1 / Requisito 1** — não existe endpoint público de cadastro. A criação de Conta ocorre só dentro do caso de uso de criação de Aluno (`POST /api/students`, módulo Students), que chama um serviço do módulo Identity (`IIdentityAccountProvisioner.CreateAccountForStudentAsync`) executado por um Administrador autenticado.
- **D-2 / Requisitos 13 e 14** — não existe endpoint público de recuperação de senha. O Administrador redefine por `PUT /api/students/{id}/credentials`, que gera uma Senha_Temporária retornada uma única vez.
- **D-3** — a entidade `User` permanece própria, com hash de senha (ADR-03). A seção "Por que o ASP.NET Core Identity não foi adotado" abaixo repete e detalha a justificativa, porque esta spec adiciona sessão, refresh token e bloqueio — peças que poderiam, em outro contexto, motivar a adoção do Identity completo.
- **D-4 / Requisitos 4, 5, 6 e 22** — Access_Token de 5 minutos, Refresh_Token de 24 horas, no máximo uma Sessão Ativa por Canal, todos os quatro valores em `SettingParameter` (módulo Settings), nunca em constante de código.

### Extensão explícita do ADR-02

**ADR-02 (vittanexo-mvp)** definiu "autenticação por JWT emitido pelo próprio backend, sem provedor externo", com tempo de vida do token configurável em Settings, e mesmo endpoint de login para os dois perfis. Este design **estende** o ADR-02, sem revogar nenhuma parte dele:

- Mantido sem alteração: emissão de JWT pelo próprio backend; claim de perfil (`Aluno`/`Administrador`) e, quando `Aluno`, o identificador do Aluno; mesmo endpoint de login para os dois perfis (RD-07); tempo de vida configurável em Settings.
- Acrescentado por esta spec: um **Refresh_Token** opaco, separado do JWT, com Rotação a cada uso e detecção de Reuso (Requisito 5); o conceito de **Sessão**, com um identificador próprio (`sid`) incluído no JWT e um identificador único por token (`jti`), permitindo revogação imediata sem esperar a expiração (Requisitos 4, 6, 8); a regra de no máximo uma Sessão Ativa por Canal (Requisito 6); o Canal (`Web`/`Mobile`) como atributo da Sessão, nunca usado em decisão de autorização (Requisito 3).
- O JWT continua sendo a única credencial de autorização nas requisições à API; o Refresh_Token só é aceito pelo endpoint de renovação e pelo de logout.

### Por que o ASP.NET Core Identity não foi adotado (detalhamento sobre D-3)

Repete a decisão já registrada em `requirements.md`, com o detalhamento técnico que falta à fase de requisitos:

- O Identity completo traria tabelas prontas (`AspNetUsers`, `AspNetRoles`, `AspNetUserClaims`, `AspNetUserTokens`, etc.) desenhadas para cadastro público, provedores externos, confirmação por e-mail e dois fatores — nenhum desses recursos existe nesta spec (D-1, D-2, fora de escopo "login por provedor externo").
- O Identity **não** resolve, de fábrica, Refresh_Token com Rotação, detecção de Reuso, Sessão por Canal nem revogação por `sid`; essas tabelas (`Sessions`, `RefreshTokens`) e essa lógica seriam escritas à parte de qualquer forma, reduzindo o ganho de adotar o framework completo.
- Adotar o Identity exigiria mapear a entidade `User` já aprovada (com `StudentId`, `Role` nos valores `Student`/`Admin` do código atual) sobre o modelo `IdentityUser<TKey>`, com migração de esquema, para um ganho líquido pequeno: dois perfis internos, sem múltiplos provedores de login.
- O custo aceito é implementar e testar bloqueio (Requisito 12) e sessão/token (Requisitos 4, 5, 6, 8) por conta própria. A mitigação é: (a) manter o componente de hash do próprio framework — `Microsoft.AspNetCore.Identity.PasswordHasher<T>` — em vez do `BCrypt.Net` usado hoje pelo código não compilado (ver "Lacunas do código atual"); (b) cobrir os Requisitos 5, 6 e 12 com testes de propriedade (FsCheck), não apenas exemplos.
- Ponto de variação: se o escopo futuro incluir login por provedor externo, confirmação de e-mail ou autoatendimento de senha (fora do escopo atual), a adoção do Identity deve ser reavaliada nessa ocasião, sem que isso invalide o modelo de dados abaixo — `Users`, `Sessions` e `RefreshTokens` seriam preserváveis como tabelas satélites ao Identity.

## Architecture

### Visão geral em camadas

Mantém a Clean Architecture modular do `vittanexo-mvp`: um único processo ASP.NET Core, módulos **Identity**, **Students**, **Audit** e **Settings** relevantes a esta spec, cada um atravessando `Domain`, `Application` e `Infrastructure`. Comunicação em processo, por interface C#, nunca por rede.

```mermaid
graph TB
    subgraph Api["VittaNexo.Api"]
        AuthController["AuthController\n/api/auth/*"]
        MeController["MeController\n/api/me"]
        SessionsController["SessionsController\n/api/sessions/*"]
        StudentsController["StudentsController\n/api/students/*\n(cadastro e credenciais)"]
        AuthMiddleware["Middleware: JwtBearer + exceções"]
    end
    subgraph App["VittaNexo.Application.Identity"]
        LoginUC["LoginUseCase"]
        RefreshUC["RefreshTokenUseCase"]
        LogoutUC["LogoutUseCase"]
        SessionsUC["ListSessionsUseCase / RevokeSessionUseCase"]
        ChangePwdUC["ChangeOwnPasswordUseCase"]
        ResetPwdUC["AdminResetPasswordUseCase"]
        Provisioner["IIdentityAccountProvisioner"]
        AuthzSvc["ICurrentUserContext / Authorization"]
    end
    subgraph Infra["VittaNexo.Infrastructure.Identity"]
        TokenSvc["ITokenService (JWT + Refresh)"]
        Hasher["IPasswordHasher"]
        LockoutSvc["ILockoutService"]
        Repos["UserRepository, SessionRepository,\nRefreshTokenRepository, LockoutRepository"]
    end
    SettingsMod["Settings\n(Auth.* parâmetros)"]
    AuditMod["Audit\n(IAuditLogger)"]

    AuthController --> LoginUC
    AuthController --> RefreshUC
    AuthController --> LogoutUC
    MeController --> AuthzSvc
    SessionsController --> SessionsUC
    StudentsController --> Provisioner
    StudentsController --> ResetPwdUC

    LoginUC --> TokenSvc
    LoginUC --> Hasher
    LoginUC --> LockoutSvc
    RefreshUC --> TokenSvc
    LoginUC --> SettingsMod
    RefreshUC --> SettingsMod
    LockoutSvc --> SettingsMod

    LoginUC --> AuditMod
    RefreshUC --> AuditMod
    LogoutUC --> AuditMod
    SessionsUC --> AuditMod
    ResetPwdUC --> AuditMod
    ChangePwdUC --> AuditMod

    TokenSvc --> Repos
    LockoutSvc --> Repos
```

## Components and Interfaces

| Componente | Camada | Responsabilidade |
|---|---|---|
| `AuthController` | Api | `/api/auth/login`, `/api/auth/refresh`, `/api/auth/logout` |
| `MeController` | Api | `GET /api/me` |
| `SessionsController` | Api | `GET /api/sessions`, `DELETE /api/sessions/{id}` |
| `StudentsController` (ampliado) | Api | `POST /api/students` (cadastro), `PUT /api/students/{id}/credentials` (redefinição) e `POST /api/students/{id}/sessions/revoke-all` |
| `LoginUseCase` | Application | valida Credenciais, consulta `ILockoutService`, emite tokens, cria Sessão, audita |
| `RefreshTokenUseCase` | Application | valida Refresh_Token, detecta Reuso, aplica Rotação, atualiza Sessão |
| `LogoutUseCase` | Application | revoga Sessão a partir de Access_Token ou Refresh_Token |
| `ListSessionsUseCase` / `RevokeSessionUseCase` | Application | consulta e revoga Sessões do próprio Usuário ou, para Administrador, de um Aluno |
| `ChangeOwnPasswordUseCase` | Application | troca de senha pelo próprio Usuário (inclusive Troca_Obrigatória_de_Senha) |
| `AdminResetPasswordUseCase` | Application | gera Senha_Temporária, substitui hash, revoga Sessões, encerra bloqueio |
| `IIdentityAccountProvisioner` | Application | cria a Conta ao cadastrar um Aluno (chamado pelo módulo Students) |
| `ICurrentUserContext` | Application | contexto do usuário autenticado (userId, perfil, studentId, sessionId, canal) montado a partir dos claims validados — usado pela autorização centralizada do ADR-08 |
| `ITokenService` | Infrastructure | gera/valida Access_Token (JWT), gera Refresh_Token, calcula hash do Refresh_Token |
| `IPasswordHasher` | Infrastructure | hash e verificação de senha (framework, não Identity completo) |
| `ILockoutService` | Infrastructure | contadores de Tentativa_Falha e Bloqueio_Temporário, por nome e por origem |
| `UserRepository`, `SessionRepository`, `RefreshTokenRepository`, `LockoutRepository` | Infrastructure | persistência |

## Data Models

Mantém o padrão do `vittanexo-mvp`: PostgreSQL, EF Core, colunas de data/hora `timestamptz` (UTC), sem exclusão física (ADR-05). Nenhuma tabela armazena senha ou token em texto puro.

### Diagrama de entidades

```mermaid
erDiagram
    USERS ||--o{ SESSIONS : "possui"
    SESSIONS ||--o{ REFRESH_TOKENS : "emite"
    USERS ||--o| STUDENTS : "vincula (quando Aluno)"
    USERS ||--o{ AUDIT_LOGS : "autor"

    USERS {
        uuid id PK
        varchar username
        varchar username_normalized
        varchar password_hash
        varchar role
        uuid student_id FK
        bool is_active
        bool is_seed_account
        bool must_change_password
        timestamptz temp_password_expires_at
        timestamptz created_at
        timestamptz updated_at
        int row_version
    }
    SESSIONS {
        uuid id PK
        uuid user_id FK
        varchar channel
        varchar status
        timestamptz created_at
        timestamptz last_used_at
        timestamptz revoked_at
        varchar revoked_reason
    }
    REFRESH_TOKENS {
        uuid id PK
        uuid session_id FK
        uuid family_id
        uuid replaced_by_id
        varchar token_hash
        timestamptz expires_at
        timestamptz used_at
        timestamptz revoked_at
        varchar revoked_reason
        timestamptz created_at
    }
    LOGIN_LOCKOUTS {
        varchar username_normalized PK
        int failed_count
        timestamptz window_started_at
        timestamptz locked_until
        timestamptz updated_at
    }
    LOGIN_RATE_LIMITS {
        inet source_ip PK
        timestamptz window_started_at
        int attempt_count
    }
```

### DDL ilustrativo

```sql
-- Extensão da tabela já aprovada em vittanexo-mvp (User do módulo Identity)
ALTER TABLE users
    ADD COLUMN IF NOT EXISTS username_normalized varchar(256) NOT NULL,
    ADD COLUMN IF NOT EXISTS is_seed_account boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS must_change_password boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS temp_password_expires_at timestamptz NULL,
    ADD COLUMN IF NOT EXISTS row_version integer NOT NULL DEFAULT 0; -- concorrência otimista (troca de senha / bloqueio)

CREATE UNIQUE INDEX IF NOT EXISTS ix_users_username_normalized ON users (username_normalized);

CREATE TABLE sessions (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id uuid NOT NULL REFERENCES users(id),
    channel varchar(10) NOT NULL CHECK (channel IN ('Web', 'Mobile')),
    status varchar(20) NOT NULL CHECK (status IN ('Ativa', 'Encerrada', 'Revogada', 'Expirada')),
    created_at timestamptz NOT NULL DEFAULT now(),
    last_used_at timestamptz NOT NULL DEFAULT now(),
    revoked_at timestamptz NULL,
    revoked_reason varchar(50) NULL
);

-- Garante, no banco, no máximo uma Sessão Ativa por usuário e canal (Requisito 6.1, valor inicial de Auth.MaxSessionsPerChannel = 1).
-- Para MaxSessionsPerChannel > 1 no futuro, este índice é substituído por um contador verificado em transação (ver Concurrency).
CREATE UNIQUE INDEX ix_sessions_one_active_per_channel
    ON sessions (user_id, channel)
    WHERE status = 'Ativa';

CREATE INDEX ix_sessions_user_id ON sessions (user_id);

CREATE TABLE refresh_tokens (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    session_id uuid NOT NULL REFERENCES sessions(id),
    family_id uuid NOT NULL,              -- igual ao session_id: identifica a cadeia de Rotação da Sessão
    replaced_by_id uuid NULL REFERENCES refresh_tokens(id),
    token_hash varchar(512) NOT NULL,     -- SHA-256 do valor opaco; o valor em claro nunca é persistido
    expires_at timestamptz NOT NULL,
    used_at timestamptz NULL,             -- marcado no instante da Rotação (consumo)
    revoked_at timestamptz NULL,
    revoked_reason varchar(50) NULL,
    created_at timestamptz NOT NULL DEFAULT now()
);

CREATE UNIQUE INDEX ix_refresh_tokens_hash ON refresh_tokens (token_hash);
CREATE INDEX ix_refresh_tokens_family ON refresh_tokens (family_id);
CREATE INDEX ix_refresh_tokens_session ON refresh_tokens (session_id);

CREATE TABLE login_lockouts (
    username_normalized varchar(256) PRIMARY KEY,
    failed_count integer NOT NULL DEFAULT 0,
    window_started_at timestamptz NOT NULL DEFAULT now(),
    locked_until timestamptz NULL,
    updated_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE login_rate_limits (
    source_ip inet NOT NULL,
    window_started_at timestamptz NOT NULL,
    attempt_count integer NOT NULL DEFAULT 0,
    PRIMARY KEY (source_ip, window_started_at)
);

-- Reaproveita a tabela SettingParameter já aprovada em vittanexo-mvp (ADR-09); novas chaves, mesmo esquema.
-- Reaproveita a tabela de auditoria já aprovada (AuditLog); novos valores de OperationType, mesmo esquema.
```

**Nunca texto puro:** `password_hash` guarda saída de `IPasswordHasher` (hash lento com sal, Requisito 15.1); `refresh_tokens.token_hash` guarda SHA-256 do valor opaco apresentado ao Cliente (Requisito 4.5) — o valor em claro existe apenas em memória, entre a geração e a resposta HTTP, e nunca é logado (Requisito 19.6).

**Família de Refresh_Token:** `family_id` identifica toda a cadeia de Rotação de uma Sessão. Nesta versão, `family_id = session_id` (uma Sessão tem uma única cadeia viva por vez); a coluna é mantida separada para permitir, sem migração de esquema, uma política futura de múltiplas cadeias por Sessão. A detecção de Reuso (Requisito 5.3) revoga toda Sessão e, por tabela, todo `refresh_tokens` com o mesmo `family_id` ainda não revogado.

## Endpoints and DTOs

Endpoints finos na Api, que só traduzem HTTP ↔ caso de uso (mesmo padrão do `vittanexo-mvp`). Perfis nos contratos: `Aluno` e `Administrador` (Requisito 23); o papel interno do código (`Student`/`Admin`) nunca atravessa a borda da Api.

| Método | Rota | Perfil | Requisitos |
|---|---|---|---|
| POST | `/api/students` | Administrador | 1 |
| POST | `/api/auth/login` | Anônimo | 2, 3, 12, 16 |
| POST | `/api/auth/refresh` | Anônimo (requer Refresh_Token) | 5 |
| POST | `/api/auth/logout` | Aluno, Administrador (aceita token expirado, exige Refresh ou Access ainda identificável) | 7 |
| GET | `/api/me` | Aluno, Administrador | 9 |
| PUT | `/api/me/password` | Aluno, Administrador (inclusive em Troca_Obrigatória_de_Senha) | 14, 8.7 |
| GET | `/api/sessions` | Aluno, Administrador | 8.1 |
| DELETE | `/api/sessions/{id}` | Aluno, Administrador (só a própria Sessão) | 8.2, 8.3 |
| PUT | `/api/students/{id}/credentials` | Administrador | 13 |
| POST | `/api/students/{id}/sessions/revoke-all` | Administrador | 8.4 |

### `POST /api/auth/login`

```json
// Requisição
{ "username": "usuarioteste", "password": "senhateste", "channel": "Mobile" }

// Resposta 200 (Mobile — tokens no corpo, Requisito 3.8)
{
  "role": "Aluno",
  "studentId": "f3b1c2d4-....",
  "accessTokenExpiresAt": "2025-03-10T12:05:00Z",
  "mustChangePassword": false,
  "accessToken": "<jwt>",
  "refreshToken": "<opaco-base64url>"
}

// Resposta 200 (Web — Requisito 3.7): mesmo corpo sem accessToken/refreshToken;
// tokens entregues via Set-Cookie: vn_at=<jwt>; HttpOnly; Secure; SameSite=Strict
//                       Set-Cookie: vn_rt=<opaco>; HttpOnly; Secure; SameSite=Strict; Path=/api/auth

// Resposta 401 (Resposta_Genérica_de_Credenciais — Requisito 16.1)
{ "type": "https://vittanexo/erros/credenciais-invalidas", "title": "Usuário ou senha inválidos.", "status": 401, "reason": "CREDENCIAIS_INVALIDAS" }

// Resposta 429 (Bloqueio_Temporário — Requisito 12.3), cabeçalho Retry-After: 900
{ "type": "https://vittanexo/erros/autenticacao-bloqueada", "title": "Muitas tentativas. Tente novamente mais tarde.", "status": 429, "reason": "AUTENTICACAO_TEMPORARIAMENTE_BLOQUEADA" }
```

### `POST /api/auth/refresh`

```json
// Requisição (Mobile, Requisito 5.9)
{ "refreshToken": "<opaco-base64url>" }
// Requisição (Web, Requisito 5.8): corpo vazio; Refresh_Token lido do cookie vn_rt

// Resposta 200: mesmo formato de login (novo par de tokens, por cookie ou corpo conforme o Canal da Sessão)

// Resposta 401 (Reuso detectado ou token expirado/desconhecido/revogado — Requisito 5.3, 5.4)
{ "type": "https://vittanexo/erros/sessao-encerrada", "title": "Sessão encerrada.", "status": 401, "reason": "SESSAO_ENCERRADA" }
```

### `POST /api/auth/logout`

```json
// Requisição: corpo vazio; usa Access_Token (Authorization) ou Refresh_Token (cookie/corpo) para identificar a Sessão
// Resposta 204, sempre, mesmo se a Sessão já não está Ativa (Requisito 7.4)
```

### `GET /api/me`

```json
{
  "userId": "a1b2...",
  "username": "usuarioteste",
  "role": "Aluno",
  "studentId": "f3b1c2d4-....",
  "channel": "Mobile",
  "mustChangePassword": false
}
```

### `PUT /api/me/password`

```json
// Requisição
{ "currentPassword": "senhaAtual123", "newPassword": "NovaSenhaForte456" }

// Resposta 204

// Resposta 422 (Requisito 14.4)
{ "type": "https://vittanexo/erros/senha-atual-incorreta", "title": "Senha atual incorreta.", "status": 422, "reason": "SENHA_ATUAL_INCORRETA" }
```

### `GET /api/sessions` e `DELETE /api/sessions/{id}`

```json
// GET 200
[
  { "id": "s1-...", "channel": "Web", "createdAt": "2025-03-09T10:00:00Z", "lastUsedAt": "2025-03-10T11:50:00Z" },
  { "id": "s2-...", "channel": "Mobile", "createdAt": "2025-03-10T08:00:00Z", "lastUsedAt": "2025-03-10T11:58:00Z" }
]
// DELETE -> 204; 403 REGISTRO_DE_OUTRO_ALUNO se a Sessão não pertence ao chamador (Requisito 8.3)
```

### `PUT /api/students/{id}/credentials` (redefinição assistida)

```json
// Requisição: corpo vazio (o Administrador não escolhe a senha — Requisito 13.3)
// Resposta 200 — Senha_Temporária aparece só aqui, nunca de novo
{ "temporaryPassword": "Tc-92kLq", "expiresAt": "2025-03-11T12:00:00Z" }

// Resposta 403 (Aluno tentando — Requisito 13.5) / 404 (Aluno inexistente — Requisito 13.6)
```

### `POST /api/students/{id}/sessions/revoke-all`

```json
// Resposta 204 — revoga todas as Sessões Ativas do Aluno indicado (Requisito 8.4)
```

### Catálogo de motivos (estende o catálogo de `vittanexo-mvp` e repete o de `requirements.md`)

| `reason` | HTTP | Origem |
|---|---|---|
| `CREDENCIAIS_INVALIDAS` | 401 | Req. 2.3, 16.1 |
| `SESSAO_EXPIRADA` | 401 | Req. 4.7 (aciona renovação no Cliente) |
| `SESSAO_ENCERRADA` | 401 | Req. 4.8, 4.9, 5.3, 5.4, 23.5 (não aciona renovação) |
| `AUTENTICACAO_TEMPORARIAMENTE_BLOQUEADA` | 429 | Req. 12.3, 12.8 |
| `CANAL_INVALIDO` | 400 | Req. 3.2 |
| `USUARIO_JA_EXISTE` | 409 | Req. 1.5 |
| `SENHA_FORA_DA_POLITICA` | 422 | Req. 1.6, 14.5 |
| `SENHA_ATUAL_INCORRETA` | 422 | Req. 14.4 |
| `TROCA_DE_SENHA_OBRIGATORIA` | 403 | Req. 14.2 |
| `CSRF_INVALIDO` | 403 | Req. 17.8, 17.9 |
| `PERFIL_NAO_AUTORIZADO` | 403 | Req. 1.3, 10.2, 13.5 |
| `REGISTRO_DE_OUTRO_ALUNO` | 403 | Req. 8.3 |
| `DADO_OBRIGATORIO_INVALIDO` | 422 | Req. 2.5 |

## Sequence Diagrams

### Login Web

```mermaid
sequenceDiagram
    participant C as Cliente_Web
    participant A as API (AuthController)
    participant L as LockoutService
    participant U as UserRepository
    participant T as TokenService
    participant Au as Audit
    C->>A: POST /api/auth/login {username,password,channel:"Web"}
    A->>L: bloqueado(usuario_normalizado)?
    alt bloqueado
        L-->>A: sim (locked_until)
        A-->>C: 429 AUTENTICACAO_TEMPORARIAMENTE_BLOQUEADA + Retry-After
    else não bloqueado
        A->>U: busca por username_normalizado
        A->>A: verifica hash (tempo uniforme mesmo se usuário não existe)
        alt credenciais inválidas
            A->>L: incrementa Tentativa_Falha
            A->>Au: LoginFailed
            A-->>C: 401 CREDENCIAIS_INVALIDAS
        else credenciais válidas
            A->>A: revoga Sessão Ativa anterior do Canal Web (se houver)
            A->>T: gera Access_Token + Refresh_Token, cria Sessão
            A->>L: zera contador
            A->>Au: LoginSucceeded (+ SessionReplaced se havia anterior)
            A-->>C: 200 Set-Cookie vn_at, vn_rt (HttpOnly, Secure, SameSite=Strict) + corpo sem tokens
        end
    end
```

### Login Mobile

```mermaid
sequenceDiagram
    participant C as Cliente_Mobile
    participant A as API
    participant T as TokenService
    participant S as SecureStore
    C->>A: POST /api/auth/login {username,password,channel:"Mobile"}
    A-->>C: 200 { accessToken, refreshToken, role, studentId, mustChangePassword }
    C->>S: grava accessToken e refreshToken no Armazenamento_Seguro_Mobile
    Note over A,C: mesma lógica de bloqueio/auditoria do fluxo Web; só a entrega dos tokens muda (Requisito 3.8)
```

### Renovação com Rotação

```mermaid
sequenceDiagram
    participant C as Cliente
    participant A as API (/api/auth/refresh)
    participant R as RefreshTokenRepository
    participant T as TokenService
    C->>A: refreshToken (cookie ou corpo)
    A->>R: busca por hash(refreshToken)
    alt não encontrado, expirado ou Sessão não Ativa
        A-->>C: 401 SESSAO_ENCERRADA
    else encontrado e válido, used_at nulo
        A->>R: marca used_at = now(), replaced_by_id = novo.id (transação)
        A->>T: gera novo Access_Token + novo Refresh_Token (mesma family_id)
        A->>R: atualiza last_used_at da Sessão
        A-->>C: 200 novo par de tokens (cookie ou corpo, conforme o Canal da Sessão)
    end
```

### Detecção de Reuso de Refresh_Token

```mermaid
sequenceDiagram
    participant Atacante as Cliente (token já usado)
    participant A as API (/api/auth/refresh)
    participant R as RefreshTokenRepository
    participant Au as Audit
    Atacante->>A: refreshToken (used_at != nulo)
    A->>R: detecta Reuso_de_Refresh_Token
    A->>R: revoga toda a Sessão e todo refresh_tokens.family_id correspondente,\nincluindo o token mais recente ainda não usado
    A->>Au: RefreshTokenReuseDetected (userId, sessionId, origem)
    A-->>Atacante: 401 SESSAO_ENCERRADA
    Note over A: próxima requisição do dono legítimo com o token mais recente\ntambém falha com SESSAO_ENCERRADA — o Cliente deve re-autenticar (Requisito 11.5)
```

### Logout

```mermaid
sequenceDiagram
    participant C as Cliente
    participant A as API (/api/auth/logout)
    participant Se as SessionRepository
    participant Au as Audit
    C->>A: POST /api/auth/logout (Access_Token e/ou Refresh_Token)
    A->>Se: identifica Sessão pelo sid do token válido apresentado
    alt Sessão Ativa
        A->>Se: marca Encerrada
        A->>Au: Logout
    else Sessão já não Ativa
        Note over A: nenhuma alteração (Requisito 7.4)
    end
    A-->>C: 204 (sempre), Set-Cookie de expiração se Canal Web
```

### Revogação de sessão (própria ou pelo Administrador)

```mermaid
sequenceDiagram
    participant U as Usuário (ou Administrador)
    participant A as API
    participant Se as SessionRepository
    participant Au as Audit
    alt revogação própria
        U->>A: DELETE /api/sessions/{id}
        A->>A: verifica que {id} pertence ao chamador (senão 403 REGISTRO_DE_OUTRO_ALUNO)
    else Administrador revoga todas de um Aluno
        U->>A: POST /api/students/{id}/sessions/revoke-all
    end
    A->>Se: marca Sessão(ões) como Revogada
    A->>Au: SessionRevoked (uma vez por Sessão)
    A-->>U: 204
```

### Redefinição de senha assistida pelo Administrador

```mermaid
sequenceDiagram
    participant Adm as Administrador
    participant A as API (/api/students/{id}/credentials)
    participant U as UserRepository
    participant L as LockoutService
    participant Se as SessionRepository
    participant Au as Audit
    Adm->>A: PUT /api/students/{id}/credentials
    A->>U: gera Senha_Temporária, substitui password_hash, must_change_password=true, temp_password_expires_at
    A->>L: encerra Bloqueio_Temporário e zera contador (Requisito 12.7)
    A->>Se: revoga todas as Sessões Ativas do Aluno (Requisito 8.6)
    A->>Au: PasswordResetByAdmin (autor=Administrador, afetado=Aluno) — nunca grava a Senha_Temporária
    A-->>Adm: 200 { temporaryPassword, expiresAt } (única vez)
```

### Troca obrigatória de senha no primeiro acesso

```mermaid
sequenceDiagram
    participant C as Cliente
    participant A as API
    C->>A: POST /api/auth/login (com Senha_Temporária)
    A-->>C: 200 { mustChangePassword: true, ... }
    C->>C: navega para tela de troca de senha, omite demais telas (Requisito 14.6)
    C->>A: PUT /api/me/password { currentPassword: Senha_Temporária, newPassword }
    alt senha atual correta e nova válida
        A->>A: substitui hash, must_change_password=false, revoga demais Sessões (Requisito 8.7)
        A-->>C: 204
    else senha atual incorreta
        A-->>C: 422 SENHA_ATUAL_INCORRETA (conta como Tentativa_Falha)
    end
```

### Sessão expirada no Cliente (renovação silenciosa)

```mermaid
sequenceDiagram
    participant C as Cliente (interceptor HTTP)
    participant A as API
    C->>A: GET /api/qualquer-rota (Access_Token expirado)
    A-->>C: 401 SESSAO_EXPIRADA
    C->>C: existe renovação em andamento? aguarda-a; senão inicia uma
    C->>A: POST /api/auth/refresh
    alt renovação ok
        A-->>C: 200 novo par de tokens
        C->>A: repete a requisição original (uma única vez) com o novo Access_Token
        A-->>C: 200 (ou erro de negócio normal)
    else renovação falha com 401
        A-->>C: 401 SESSAO_ENCERRADA ou falha de renovação
        C->>C: descarta sessão local, navega para login com mensagem apropriada (Requisito 11.3/11.5)
    end
```

## Security Rules

- **Hash de senha** (Requisito 15): `IPasswordHasher` com algoritmo lento e sal único por senha (ex.: PBKDF2 via `Microsoft.AspNetCore.Identity.PasswordHasher<User>`, substituindo o `BCrypt.Net` do código atual — ambos são adequados; a escolha definitiva fica para a fase de tarefas, mantendo a interface). Nunca reversível; senhas de 8 a 128 caracteres.
- **Bloqueio** (Requisito 12): `ILockoutService` consulta e atualiza `login_lockouts` **antes** de qualquer verificação de hash — se bloqueado, nem o hash é calculado (12.3). O contador incrementa mesmo para nome inexistente (12.1), para não revelar a diferença por tempo de resposta.
- **Limite por origem** (Requisito 12.8): `login_rate_limits` por IP de origem, na mesma janela de `Auth.Lockout.WindowMinutes`; aplicado **além** do bloqueio por nome, nunca em vez dele.
- **Anti-enumeração** (Requisito 16): uma única função `AuthenticateAsync` sempre executa um cálculo de hash de custo equivalente, mesmo quando o usuário não existe (hash contra um valor de referência fixo), para que a resposta e o tempo de resposta não distingam as duas causas. O catálogo de motivos usa exatamente o mesmo `CREDENCIAIS_INVALIDAS` para as duas causas, e o mesmo `SESSAO_ENCERRADA` para toda falha de renovação (5.4) e para toda recusa de Bloqueio_Temporário (12.4), com o mesmo status, título e cabeçalhos.
- **CSRF** (Requisito 17): aplicável só quando a requisição é autenticada por Cookie_de_Sessão. O endpoint de login (Web) também emite um Token_Anti_CSRF em um cookie legível por JavaScript (`vn_csrf`, sem `HttpOnly`) e o Cliente o reenvia em um cabeçalho (`X-CSRF-Token`) em toda requisição de escrita; a Api compara os dois valores (padrão *double-submit cookie*). Requisições autenticadas por `Authorization: Bearer` (Mobile) dispensam esse cabeçalho (17.11).
- **Cabeçalhos**: `Cache-Control: no-store` em toda resposta de emissão/renovação de token (4.10); `WWW-Authenticate` em toda resposta 401 (24.3); `Strict-Transport-Security` em toda resposta HTTPS em produção (19.4).
- **HTTPS/HSTS**: `app.UseHttpsRedirection()` already presente; adicionar `app.UseHsts()` condicionado a `IsProduction()`. Cookies de sessão sempre com `Secure`, inclusive em desenvolvimento (19.7), para que o comportamento observado em teste seja o mesmo de produção.
- **Segredos fora do código** (Requisito 19): `Jwt:Secret` só de variável de ambiente ou cofre; `Program.cs` atual tem um valor padrão embutido (`"VittaNexoSecretKey2024!..."`) — ver "Lacunas do código atual". Validação de inicialização: ausente, com menos de 32 bytes, ou igual a esse valor conhecido ⇒ falha no `Startup`, log sem imprimir o segredo.
- **Claims do JWT com `sessionId`/`jti`** (Requisito 4.2): toda emissão inclui `sub` (userId), `role` (`Aluno`/`Administrador`), `studentId` quando aplicável, `channel`, `sid` (Sessão), `jti` (identificador único do próprio token), `iat`, `exp`. A validação, a cada requisição, confere se a Sessão de `sid` está `Ativa` no banco — é o que permite revogação imediata (4.9), algo que a validação padrão de assinatura/expiração do `JwtBearer` não cobre por si só (exige um `IClaimsTransformation`/filtro adicional consultando `SessionRepository`).
- **`channel` nunca usado para autorização** (Requisito 3.4): o middleware de autorização (`ICurrentUserContext`) expõe `Channel` apenas como dado informativo; nenhuma regra de `[Authorize]`, de caso de uso ou de isolamento de dados consulta esse campo. Code review e a Propriedade 6 (abaixo) são a defesa contra regressão.

## Concurrency

- **Reuso simultâneo do mesmo Refresh_Token** (Requisito 5.5): a marcação de uso (`used_at = now()`) ocorre dentro de uma transação com `UPDATE ... WHERE id = @id AND used_at IS NULL`. O banco garante que, de duas requisições concorrentes com o mesmo token, só uma altera a linha (a outra recebe zero linhas afetadas) — sem precisar de `SELECT FOR UPDATE` explícito, porque o próprio `UPDATE` condicional é atômico no PostgreSQL. A requisição que não conseguiu o `UPDATE` trata o caso como token já usado (Reuso, 5.3) ou, com a folga `Auth.RefreshReuseGraceSeconds` (hoje 0, AUTH-PREM-06), como uma renovação concorrente tolerada que devolve o mesmo novo par de tokens já emitido pela primeira.
- **Dois logins simultâneos no mesmo Canal** (Requisito 6.5): a criação de Sessão ocorre em uma transação que primeiro revoga qualquer Sessão Ativa existente do par (usuário, canal) e depois insere a nova, respeitando o índice único parcial `ix_sessions_one_active_per_channel`. Se as duas transações colidirem, o PostgreSQL serializa uma antes da outra pelo índice; a segunda a comitar vê a Sessão da primeira já revogada (ou recebe uma violação de unicidade transitória, tratada com uma nova tentativa) — ao final, exatamente uma Sessão Ativa permanece.
- **Troca de senha / redefinição concorrente com login**: `users.row_version` (concorrência otimista) evita que uma redefinição do Administrador e uma troca pelo próprio Usuário colidam silenciosamente; a segunda escrita detecta a mudança de versão e recarrega o estado antes de decidir (ex.: se a Conta já foi marcada com Troca_Obrigatória_de_Senha por uma redefinição, a troca em andamento é reavaliada contra a nova senha temporária).
- **Falha ao gravar auditoria** (Requisito 21.6): toda alteração de Sessão ou de senha e o registro de auditoria correspondente ocorrem na mesma transação de banco; se a gravação de auditoria falhar, a transação inteira é desfeita (`ROLLBACK`) e a Api responde 500 genérico — nunca um estado de Sessão/senha alterado sem o registro correspondente.

## Clients

### Web (React, TypeScript, Vite)

- **Cookies**: `AuthContext` deixa de gerenciar o token diretamente; a Api define `vn_at`/`vn_rt` (`HttpOnly`, `Secure`, `SameSite=Strict`) e `vn_csrf` (legível). `apps/web/src/services/api.ts` passa a usar `axios.create({ withCredentials: true })`, sem mais `Authorization` manual.
- **Interceptor 401 com renovação silenciosa e fila** (Requisito 11.1, 11.2), pseudocódigo:

```ts
let refreshPromise: Promise<void> | null = null;

api.interceptors.response.use(undefined, async (error) => {
  const { response, config } = error;
  if (response?.status === 401 && response.data?.reason === "SESSAO_EXPIRADA" && !config.__retried) {
    refreshPromise ??= api.post("/api/auth/refresh").finally(() => { refreshPromise = null; });
    try {
      await refreshPromise;                 // demais requisições aguardam a mesma promise (11.2)
      return api({ ...config, __retried: true });   // repete uma única vez (11.1)
    } catch {
      authStore.clearAndRedirectToLogin("Sua sessão expirou. Entre novamente."); // 11.3
      throw error;
    }
  }
  if (response?.status === 401 && response.data?.reason === "SESSAO_ENCERRADA") {
    authStore.clearAndRedirectToLogin("Sua sessão foi encerrada. Entre novamente."); // 11.5, sem tentar renovar
  }
  throw error;
});
```

- **Proteção de rotas** (Requisito 10.4–10.8): um componente `RequireAuth` consulta `GET /api/me` uma vez ao carregar a aplicação (9.4), exibe indicador de carregamento enquanto pendente, e decide entre renderizar a rota, redirecionar para `/login` (sem Sessão) ou para a home do Aluno (perfil incompatível) — nunca decide por dados guardados localmente, só pela resposta da Api.
- **Remoção de `localStorage` legado** (Requisito 17.5): no carregamento, `AuthProvider` executa `localStorage.removeItem("vittanexo_auth_token")` e `localStorage.removeItem("vittanexo_user")` uma única vez, cobrindo a lacuna do código atual.

### Mobile (React Native, Expo, Expo Router)

- **Armazenamento**: `SecureStore` continua sendo o único lugar para `accessToken`/`refreshToken` (Requisito 18.1); nenhuma mudança de API além de gravar o novo par **antes** de usá-lo em outra chamada (18.3) e de tratar falha de leitura como não autenticado (18.5).
- **Mesmo interceptor**: a lógica de fila/renovação única é idêntica à do Web, implementada sobre o mesmo cliente HTTP compartilhado (ver `packages/contracts` abaixo), mudando apenas a função de obter/gravar tokens (`SecureStore` em vez de cookie automático) e o envio do Refresh_Token no corpo (5.9) em vez de cookie.
- **Proteção de rotas no Expo Router**: um layout raiz protegido (`app/(protected)/_layout.tsx`) consulta o estado de `AuthContext` (atualizado por `GET /api/me`, com renovação prévia se necessário — Requisito 9.5) e usa `<Redirect href="/login" />` quando não autenticado, ou redireciona para a home do Aluno em caso de perfil incompatível (10.6, 10.7).

### Contratos compartilhados

Reaproveita o **ADR-10** do `vittanexo-mvp`: tipos de requisição/resposta de autenticação (`LoginRequest`, `LoginResponse`, `MeResponse`, `SessionSummary`, enum de `Role` com os valores `Aluno`/`Administrador`, enum de `reason`) ficam em `packages/contracts`, consumidos por `apps/web` e `apps/mobile`. Nenhuma regra de negócio (política de senha, decisão de bloqueio, decisão de autorização) é duplicada nesses pacotes — eles contêm só tipos e a função de interceptor acima, que é mecanismo de transporte, não regra de negócio.

## Settings Integration

Reaproveita a tabela `SettingParameter` (ADR-09). Chaves e valores iniciais — já definidos em `requirements.md`, repetidos aqui por completude:

| Chave | Valor inicial | Lido por |
|---|---|---|
| `Auth.AccessTokenMinutes` | 5 | `TokenService` (emissão) |
| `Auth.RefreshTokenHours` | 24 | `TokenService` (emissão) |
| `Auth.MaxSessionsPerChannel` | 1 | `LoginUseCase` (criação de Sessão) |
| `Auth.Lockout.MaxFailedAttempts` | 5 | `LockoutService` |
| `Auth.Lockout.WindowMinutes` | 15 | `LockoutService` |
| `Auth.Lockout.DurationMinutes` | 15 | `LockoutService` |
| `Auth.RateLimit.LoginAttemptsPerWindow` | 20 por origem | `LockoutService` |
| `Auth.Password.MinLength` / `MaxLength` | 8 / 128 | `PasswordPolicy` |
| `Auth.TemporaryPassword.ValidityHours` | 24 | `AdminResetPasswordUseCase` |
| `Auth.RefreshReuseGraceSeconds` | 0 | `RefreshTokenUseCase` |

Nenhum desses valores é constante de código (Requisito 22.2); cada leitura ocorre no momento da operação (22.2), e uma alteração só afeta tokens/Sessões emitidos depois (22.3) porque o valor lido é gravado junto com o token/Sessão (ex.: `expires_at` já calculado), não recalculado depois. Falha de inicialização se um parâmetro obrigatório estiver ausente ou fora do tipo esperado (22.4), com o nome do parâmetro no log.

## Audit Integration

Reaproveita `IAuditLogger`/`AuditLog` (módulo Audit). Novos valores de `OperationType`, mesmo esquema de tabela:

`LoginSucceeded`, `LoginFailed`, `LockoutApplied`, `Logout`, `TokenRefreshed`, `RefreshTokenReuseDetected`, `SessionRevoked`, `SessionReplacedByNewLogin`, `PasswordResetByAdmin`, `PasswordChangedByUser`.

Cada registro grava tipo, data/hora UTC, resultado, Canal quando conhecido, endereço de origem, `userId` quando a Conta foi identificada (nunca para nome inexistente — Requisito 21.4) e `sessionId` quando existir; nunca senha, hash, Access_Token, Refresh_Token, Senha_Temporária ou cookie (Requisito 21.3). A gravação ocorre na mesma transação da operação (ver Concurrency).

## Premissas a validar e pendências abertas

Repetidas de `requirements.md`, sem decisão própria deste design — cada uma tem, abaixo, o **ponto de variação** correspondente no modelo.

| ID | Premissa/pendência | Ponto de variação neste design | Se a resposta for outra |
|---|---|---|---|
| AUTH-PREM-01 | Troca obrigatória de senha no primeiro acesso | `users.must_change_password` + motivo `TROCA_DE_SENHA_OBRIGATORIA` + Requisito 14 inteiro | Remover a coluna e o motivo; `PUT /api/me/password` deixa de existir fora de uso voluntário; Senha_Temporária permanece válida sem forçar troca |
| AUTH-PREM-02 | Limiares de bloqueio (5/15/15) | Valores em `SettingParameter` (`Auth.Lockout.*`), lidos a cada tentativa | Ajustar os três valores, sem mudança de esquema ou de código |
| AUTH-PREM-03 | Senha de 8 a 128 caracteres, sem classes de caracteres | `Auth.Password.MinLength`/`MaxLength` em Settings; `PasswordPolicy` sem verificação de classes | Adicionar verificação de classes de caracteres em `PasswordPolicy`, sem mudar o restante do fluxo |
| AUTH-PREM-04 | Senha_Temporária gerada pelo sistema, 24h, exibida uma vez | `users.temp_password_expires_at`, resposta de `PUT /api/students/{id}/credentials` só expõe o valor nessa chamada | Se o Administrador digitar a senha, o endpoint passa a receber o valor no corpo; se adotar link, troca-se por um token de redefinição de uso único com tabela própria |
| AUTH-PREM-05 | Limite de 20 tentativas por origem na janela | `login_rate_limits` + `Auth.RateLimit.LoginAttemptsPerWindow` | Ajustar o valor ou remover a tabela/verificação |
| AUTH-PREM-06 | Reuso sem tolerância (0s) | `Auth.RefreshReuseGraceSeconds` consultado na detecção de Reuso (ver Concurrency) | Definir folga > 0 sem mudar o modelo, só a janela de tolerância na comparação de `used_at` |
| AUTH-PREM-07 | Refresh_Token renova o prazo a cada Rotação, sem limite absoluto de Sessão | `refresh_tokens.expires_at` recalculado a cada emissão a partir de `Auth.RefreshTokenHours`; nenhuma coluna de limite absoluto em `sessions` | Adicionar `sessions.absolute_expires_at`, verificado na Rotação além da expiração do próprio token (ligado a AUTH-PEND-04) |
| AUTH-PREM-08 | Web e Api no mesmo domínio registrável (`SameSite=Strict`) | Atributo `SameSite=Strict` fixado na emissão do cookie | Se domínios diferentes, trocar para `SameSite=None; Secure` e manter a exigência de Token_Anti_CSRF já prevista (ligado a AUTH-PEND-05) |
| AUTH-PEND-01 | Como o Administrador confirma a identidade do Aluno na redefinição | Nenhum campo de verificação automática no endpoint; a auditoria registra só autor/afetado/data | Se adotado um canal de contato cadastrado, adicionar um campo de confirmação (ex.: últimos dígitos de telefone) ao DTO sem mudar o fluxo |
| AUTH-PEND-02 | Como o Administrador recupera a própria senha sem outro Administrador | Fora do modelo de dados desta spec (procedimento operacional) | Se decidido um fluxo no Sistema, precisaria de um papel "superadministrador" ou de uma rota de emergência — fora deste design |
| AUTH-PEND-03 | Senha_Temporária ou link de redefinição | Modelo atual usa Senha_Temporária (coluna `temp_password_expires_at`, sem tabela de tokens de redefinição) | Ver AUTH-PREM-04 |
| AUTH-PEND-04 | Duração máxima absoluta da Sessão | Nenhuma coluna de limite absoluto em `sessions` nesta versão | Ver AUTH-PREM-07 |
| AUTH-PEND-05 | Web e Api no mesmo domínio registrável em produção | `SameSite=Strict` assumido na emissão do cookie | Ver AUTH-PREM-08 |
| AUTH-PEND-06 | Aluno pode alterar a própria senha fora da troca obrigatória | `PUT /api/me/password` já existe tecnicamente (usado também pelo Requisito 8.7); hoje só é exposto ao Cliente no fluxo do Requisito 14 | Se aprovado, basta expor a tela ao Cliente — nenhuma mudança de endpoint ou de modelo |

## Lacunas entre o código atual e este design

O código em `vittanexo/` nunca foi compilado nem testado (informado pelo usuário). A tabela a seguir vem da leitura de `VittaNexo.Application/Services/AuthService.cs`, `VittaNexo.Api/Program.cs`, `apps/web/src/contexts/AuthContext.tsx` e `apps/mobile/src/contexts/AuthContext.tsx`.

| Lacuna observada no código | Onde está | Fechada por |
|---|---|---|
| JWT com `expires: DateTime.UtcNow.AddHours(8)`, sem Refresh_Token | `AuthService.GenerateJwtToken` | Requisitos 4, 5 — `Auth.AccessTokenMinutes` (5 min) + tabela `refresh_tokens` |
| Segredo de assinatura com valor padrão embutido (`"VittaNexoSecretKey2024!..."`) em dois lugares (`AuthService.cs` e `Program.cs`) | `AuthService.GenerateJwtToken`, `Program.cs` (`jwtSecret`) | Requisito 19.1, 19.2 — remoção do literal, validação de inicialização |
| Nenhum controle de tentativas incorretas | `AuthService.AuthenticateAsync` | Requisito 12 — `ILockoutService` + tabelas `login_lockouts`/`login_rate_limits` |
| Usuários de demonstração criados em `Program.cs` sem `StudentId` (`new User { Username = "usuarioteste", ..., Role = UserRole.Student }`, sem vínculo com um `Student`) | `Program.cs` (seed) | Requisito 20.2 — rotina de seed passa a criar o `Student` e vincular `StudentId` antes do `User` |
| Website guarda token e usuário em `localStorage` (`TOKEN_KEY`, `USER_KEY`) | `apps/web/src/contexts/AuthContext.tsx` | Requisito 17 — cookies `HttpOnly`/`Secure`/`SameSite=Strict`; limpeza do `localStorage` legado |
| `AuthService`/claims sem `sessionId` (`sid`) nem `jti`; `LoginResponse` sem indicação de Sessão | `AuthService.GenerateJwtToken`, `DTOs.LoginResponse` | Requisitos 4.2, 6, 8 — `sid`/`jti` nos claims, tabela `sessions` |
| Perfis `UserRole.Student`/`UserRole.Admin` expostos diretamente em `UserDto.Role` (`user.Role.ToString()`) | `AuthService.AuthenticateAsync`, `UserDto` | Requisito 23 — conversão na borda para `Aluno`/`Administrador` |
| `AuthContext` (web e mobile) tipam `role: 'Student' | 'Admin'` e não tratam `mustChangePassword`, `sessionId` nem erro por `reason` | `apps/web` e `apps/mobile` `AuthContext.tsx` | Requisitos 11, 14, 23 — contrato atualizado em `packages/contracts`, interceptor com `reason` |
| `Program.cs` não valida o segredo nem aplica HSTS/lockout na inicialização | `Program.cs` | Requisitos 12.9, 19.2, 19.4 — verificações de inicialização e middleware adicional |

## Correctness Properties

*Uma propriedade é uma característica ou comportamento que deve valer para todas as execuções válidas do sistema — uma afirmação formal sobre o que o sistema deve fazer. As propriedades ligam a especificação legível por humanos a garantias de correção verificáveis por máquina.*

Após o prework de cada critério de aceite (24 requisitos), a reflexão abaixo consolidou critérios redundantes (ex.: a mesma verificação de Sessão inativa aparece nos Requisitos 4.9, 5.4, 6.3, 8.5 e 16.6; a mesma resposta genérica de credenciais aparece nos Requisitos 2.3, 12.4 e 16.1) em propriedades únicas e mais abrangentes.

### Property 1: Cadastro restrito e validado

Para qualquer tentativa de criar uma Conta fora de `POST /api/students` executado por um Administrador autenticado, ou com nome já existente, ou com senha fora da política, o Sistema sempre recusa a criação com o status e o motivo correspondentes, e nenhuma Conta nova é persistida.

**Validates: Requirements 1.1, 1.2, 1.3, 1.5, 1.6**

### Property 2: Login bem-sucedido é determinístico a partir da Conta

Para qualquer Conta ativa, sem Bloqueio_Temporário, com Credenciais e Canal válidos, o login sempre cria exatamente uma nova Sessão e uma resposta cujo Perfil, identificador de Aluno e indicador de Troca_Obrigatória_de_Senha correspondem exatamente aos dados da Conta no momento do login, independentemente de qualquer Perfil informado pelo Cliente no corpo da requisição.

**Validates: Requirements 2.1, 2.2, 2.4, 2.6, 2.8**

### Property 3: Entrada obrigatória do login é validada antes do hash

Para qualquer requisição de login cujo nome de usuário ou senha esteja ausente, vazio ou exceda 256 caracteres, o Sistema sempre recusa com `DADO_OBRIGATORIO_INVALIDO`, sem executar verificação de hash.

**Validates: Requirements 2.5**

### Property 4: Integridade Conta-Aluno

Para qualquer Conta de Perfil Aluno sem um Aluno vinculado, toda tentativa de login é recusada com a Resposta_Genérica_de_Credenciais, nunca com uma mensagem distinta que revele a inconsistência ao Cliente.

**Validates: Requirements 2.7**

### Property 5: Canal inválido é sempre recusado

Para qualquer valor de `channel` diferente de `Web` e `Mobile`, o login é sempre recusado com `CANAL_INVALIDO`, antes de qualquer verificação de Credenciais.

**Validates: Requirements 3.1, 3.2**

### Property 6: O Canal nunca influencia autorização

Para qualquer par de requisições idênticas em tudo exceto o Canal da Sessão, a decisão de autorização (Perfil permitido, isolamento de dados, acesso a rotas) é sempre a mesma.

**Validates: Requirements 3.4**

### Property 7: O Canal é fixado na criação da Sessão e usado de forma consistente

Para qualquer Sessão criada, o Canal gravado na Sessão é igual ao Canal do claim do Access_Token emitido para essa Sessão, é o mesmo Canal usado em toda renovação subsequente (mesmo que o Cliente envie um valor diferente), e determina sempre a mesma forma de entrega dos tokens (cookie para `Web`, corpo para `Mobile`) em login e em renovação.

**Validates: Requirements 3.5, 3.6, 3.7, 3.8, 5.8, 5.9**

### Property 8: Claims do Access_Token são completos e exclusivos

Para qualquer Access_Token emitido, o token decodificado contém exatamente `sub`, `role`, `studentId` (quando Aluno), `channel`, `sid`, `jti`, `iat` e `exp` com os valores da Sessão e da Conta correspondentes, e nunca contém senha, hash de senha ou qualquer dado cadastral fora dessa lista.

**Validates: Requirements 4.2, 4.3**

### Property 9: Validade dos tokens segue os parâmetros de Settings

Para qualquer valor configurado em `Auth.AccessTokenMinutes` e `Auth.RefreshTokenHours`, todo Access_Token e Refresh_Token emitido depois da configuração expira exatamente após esse intervalo, contado da própria emissão.

**Validates: Requirements 4.1, 4.4, 5.2, 22.3**

### Property 10: Refresh_Token é único, aleatório e nunca persistido em claro

Para qualquer conjunto de Refresh_Tokens emitidos, nenhum valor em claro se repete, cada valor tem a entropia mínima exigida, e o valor persistido no banco nunca é igual ao valor em claro apresentado ao Cliente.

**Validates: Requirements 4.4, 4.5**

### Property 11: Validação de token recusa qualquer adulteração

Para qualquer Access_Token com assinatura inválida, emissor, público ou algoritmo diferentes do configurado (inclusive algoritmo `none`), ou com Perfil fora de `{Aluno, Administrador}`, a validação sempre recusa a requisição com `SESSAO_ENCERRADA`; para qualquer token íntegro dentro da tolerância de relógio de 30 segundos, a validação sempre aceita.

**Validates: Requirements 4.6, 4.8, 19.3, 23.5**

### Property 12: Motivo de recusa reflete a causa de forma consistente

Para qualquer requisição autenticada recusada, o motivo é `SESSAO_EXPIRADA` se, e somente se, a única causa é a expiração do Access_Token dentro de uma Sessão ainda Ativa; em qualquer outro caso de recusa de autenticação (token malformado, Sessão não Ativa, Refresh_Token expirado/desconhecido/revogado, substituição por novo login), o motivo é sempre `SESSAO_ENCERRADA`, sem distinção adicional na resposta.

**Validates: Requirements 4.7, 4.8, 4.9, 5.4, 6.3, 8.5, 16.6**

### Property 13: Rotação de Refresh_Token preserva a cadeia e os dados atuais da Conta

Para qualquer Refresh_Token válido de uma Sessão Ativa, apresentá-lo sempre produz um novo Access_Token e um novo Refresh_Token, marca o apresentado como usado, atualiza a data do último uso da Sessão, e o novo Access_Token reflete o Perfil e o vínculo com o Aluno lidos da Conta no momento da renovação (não os do login original).

**Validates: Requirements 5.1, 5.6, 5.7**

### Property 14: Reuso de Refresh_Token revoga toda a família

Para qualquer Refresh_Token já marcado como usado que seja apresentado novamente, o Sistema sempre revoga a Sessão inteira e todo Refresh_Token da mesma família ainda não revogado, inclusive o mais recente.

**Validates: Requirements 5.3**

### Property 15: No máximo uma renovação concorrente com o mesmo token é aceita

Para qualquer par de requisições de renovação simultâneas apresentando o mesmo Refresh_Token válido, no máximo uma delas resulta em uma nova Rotação bem-sucedida.

**Validates: Requirements 5.5**

### Property 16: No máximo uma Sessão Ativa por Canal

Para qualquer Usuário e qualquer Canal, o número de Sessões Ativas simultâneas nunca excede `Auth.MaxSessionsPerChannel`; um novo login nesse Canal sempre revoga qualquer Sessão Ativa anterior desse mesmo Canal antes de ativar a nova, sem afetar a Sessão Ativa de outro Canal do mesmo Usuário.

**Validates: Requirements 6.1, 6.2, 6.4**

### Property 17: Logins concorrentes no mesmo Canal convergem para uma Sessão

Para qualquer par de logins simultâneos do mesmo Usuário no mesmo Canal, ao final de ambas as operações existe exatamente uma Sessão Ativa nesse Canal.

**Validates: Requirements 6.5**

### Property 18: Logout é idempotente e específico da Sessão

Para qualquer Sessão, solicitar logout com um Access_Token ou Refresh_Token válido dessa Sessão sempre a revoga; repetir o logout numa Sessão já não Ativa sempre responde com sucesso sem alterar qualquer outra Sessão do mesmo ou de outro Usuário.

**Validates: Requirements 7.1, 7.3, 7.4**

### Property 19: Listagem e revogação de Sessões respeitam o isolamento por Usuário

Para qualquer Usuário, a listagem das próprias Sessões contém só os campos permitidos (nunca tokens ou hashes) e só Sessões desse Usuário; para qualquer tentativa de um Aluno revogar uma Sessão de outro Usuário, o Sistema sempre recusa com `REGISTRO_DE_OUTRO_ALUNO`; para qualquer Aluno indicado por um Administrador, a revogação em lote sempre encerra todas as Sessões Ativas desse Aluno e nenhuma de outro.

**Validates: Requirements 8.1, 8.2, 8.3, 8.4**

### Property 20: Mudança de senha revoga Sessões de forma consistente com o autor

Para qualquer redefinição de senha pelo Administrador, todas as Sessões Ativas do Aluno afetado são revogadas; para qualquer troca de senha pelo próprio Usuário, todas as suas Sessões Ativas são revogadas, exceto a que executou a troca.

**Validates: Requirements 8.6, 8.7, 13.8**

### Property 21: `GET /api/me` reflete exatamente o Usuário e a Sessão atuais

Para qualquer Usuário autenticado, a resposta de `GET /api/me` contém exatamente userId, username, Perfil, identificador de Aluno (quando Perfil Aluno), Canal da Sessão e indicador de Troca_Obrigatória_de_Senha correspondentes ao estado atual da Conta e da Sessão, e nunca contém hash, tokens ou identificadores de outras Sessões.

**Validates: Requirements 9.1, 9.2**

### Property 22: Toda rota protegida exige Perfil e autenticação corretos

Para qualquer endpoint fora da lista de exceções (login, renovação, logout), uma requisição sem Access_Token válido é sempre recusada com 401; para qualquer endpoint exclusivo de um Perfil, uma requisição de Usuário do outro Perfil é sempre recusada com `PERFIL_NAO_AUTORIZADO`.

**Validates: Requirements 10.1, 10.2, 1.3, 13.5**

### Property 23: O interceptor do Cliente renova no máximo uma vez por falha e nunca duplica renovação concorrente

Para qualquer requisição recusada com `SESSAO_EXPIRADA`, o Cliente sempre tenta exatamente uma renovação seguida de exatamente um reenvio da requisição original; para qualquer conjunto de requisições que falhem enquanto uma renovação já está em andamento, nenhuma delas dispara uma segunda chamada de renovação; para qualquer requisição recusada com `SESSAO_ENCERRADA`, o Cliente nunca tenta renovar.

**Validates: Requirements 11.1, 11.2, 11.5**

### Property 24: Contador e Bloqueio_Temporário evoluem de forma determinística

Para qualquer sequência de tentativas de login de um mesmo nome normalizado, o contador de Tentativas_Falhas aumenta a cada recusa por credenciais inválidas (mesmo que a Conta não exista) e volta a zero a cada login bem-sucedido; ao atingir o limite configurado dentro da janela configurada, um Bloqueio_Temporário é sempre aplicado com a duração configurada, e tentativas adicionais durante esse Bloqueio nunca alteram a data de término; Sessões já existentes dessa Conta permanecem Ativas durante o Bloqueio.

**Validates: Requirements 12.1, 12.2, 12.5, 12.6, 12.10**

### Property 25: Bloqueio e credenciais inválidas produzem a mesma resposta para qualquer nome

Para qualquer nome de usuário, existente ou não, bloqueado ou com credenciais incorretas, a resposta de recusa de login tem o mesmo status, título, mensagem e cabeçalhos relevantes do respectivo motivo (`AUTENTICACAO_TEMPORARIAMENTE_BLOQUEADA` ou `CREDENCIAIS_INVALIDAS`), sem revelar por qual das duas causas a tentativa foi recusada nem se o nome existe.

**Validates: Requirements 12.3, 12.4, 16.1**

### Property 26: Limite por origem é independente do limite por nome

Para qualquer endereço de origem, o número de tentativas de login aceitas nessa origem dentro da janela configurada nunca excede `Auth.RateLimit.LoginAttemptsPerWindow`, mesmo quando as tentativas usam nomes de usuário diferentes.

**Validates: Requirements 12.8**

### Property 27: Diferença de tempo de resposta entre usuário existente e inexistente é desprezível

Para uma amostra de 100 tentativas de login com senha incorreta contra um usuário existente e 100 tentativas contra um usuário inexistente, a diferença entre os tempos de resposta medianos é sempre menor que 50 milissegundos.

**Validates: Requirements 16.2, 16.3**

### Property 28: Redefinição assistida gera segredo único e nunca persistido em claro

Para qualquer redefinição de senha pelo Administrador, a Senha_Temporária gerada é diferente da senha anterior e de qualquer Senha_Temporária gerada em redefinições anteriores da mesma Conta dentro do período observado, e nenhum registro de log, de auditoria ou de consulta posterior contém seu valor em texto puro.

**Validates: Requirements 13.3, 13.4**

### Property 29: Senha_Temporária expirada é tratada como credencial inválida

Para qualquer Senha_Temporária cujo prazo configurado em `Auth.TemporaryPassword.ValidityHours` já tenha passado, uma tentativa de login com ela é sempre recusada pela Resposta_Genérica_de_Credenciais.

**Validates: Requirements 13.7**

### Property 30: Troca obrigatória de senha restringe operações até a conclusão

Para qualquer Conta marcada com Troca_Obrigatória_de_Senha (por criação ou por redefinição), toda operação fora de alterar a própria senha, consultar `GET /api/me`, renovar ou fazer logout é sempre recusada com `TROCA_DE_SENHA_OBRIGATORIA`; uma troca bem-sucedida sempre remove a marca e aplica a Property 20; uma senha atual incorreta é sempre recusada com `SENHA_ATUAL_INCORRETA` e sempre conta como uma Tentativa_Falha da Conta.

**Validates: Requirements 14.1, 14.2, 14.3, 14.4**

### Property 31: Política de senha é aplicada de forma uniforme em todos os pontos de entrada

Para qualquer senha fora do intervalo de 8 a 128 caracteres, ou igual à senha atual em uma troca, a operação (cadastro, troca ou redefinição) é sempre recusada com `SENHA_FORA_DA_POLITICA`, nos três pontos de entrada (Requisitos 1, 14 e 15) de forma idêntica.

**Validates: Requirements 1.6, 14.5, 15.3**

### Property 32: Mesma senha em Contas diferentes produz hashes diferentes

Para qualquer par de Contas que recebam a mesma senha, os valores de hash armazenados são sempre diferentes entre si, e nenhum dos dois permite recuperar a senha original.

**Validates: Requirements 15.1, 15.2**

### Property 33: Dados sensíveis nunca aparecem fora do armazenamento de credenciais

Para qualquer resposta da Api, qualquer linha de log e qualquer Registro_de_Auditoria gerado pelo Sistema, nenhum contém senha em texto puro, hash de senha, Access_Token, Refresh_Token, Cookie_de_Sessão, o cabeçalho `Authorization`, o Segredo_de_Assinatura ou uma Senha_Temporária.

**Validates: Requirements 15.4, 19.6, 13.4, 21.3**

### Property 34: Cookies de Sessão têm os atributos e a validade corretos

Para qualquer login ou renovação no Canal Web, os cookies emitidos sempre têm `HttpOnly`, `Secure` e `SameSite=Strict`, e o `Max-Age` de cada cookie é sempre igual à validade do token que ele transporta, em qualquer ambiente, inclusive desenvolvimento.

**Validates: Requirements 17.1, 17.3, 19.7**

### Property 35: Exigência de anti-CSRF depende só do mecanismo de autenticação usado

Para qualquer requisição de escrita (POST, PUT, PATCH, DELETE) autenticada por Cookie_de_Sessão, a ausência ou invalidade do Token_Anti_CSRF ou um `Origin` fora das origens permitidas sempre resultam em `CSRF_INVALIDO`; para qualquer requisição autenticada por cabeçalho `Authorization` sem Cookie_de_Sessão, a ausência desse token nunca causa recusa.

**Validates: Requirements 17.7, 17.8, 17.9, 17.11**

### Property 36: Cliente Mobile persiste o novo par de tokens antes de reutilizá-lo

Para qualquer renovação concluída no Cliente_Mobile, a gravação do novo par de tokens no Armazenamento_Seguro_Mobile sempre ocorre antes de qualquer outra requisição autenticada usar esse par.

**Validates: Requirements 18.3**

### Property 37: Inicialização recusa segredos e parâmetros inválidos

Para qualquer Segredo_de_Assinatura ausente, com menos de 32 bytes ou igual a um valor de exemplo conhecido, e para qualquer Parâmetro_de_Autenticação obrigatório ausente ou de tipo/intervalo inválido, a inicialização da Api sempre falha, com o nome do parâmetro (nunca o valor do segredo) registrado no log.

**Validates: Requirements 19.2, 22.4**

### Property 38: Perfis nos contratos são sempre `Aluno`/`Administrador`

Para qualquer Conta com papel interno `Student` ou `Admin`, todo claim de token e todo campo de resposta exposto pela Api contém sempre `Aluno` ou `Administrador`, nunca o valor interno.

**Validates: Requirements 23.1, 23.2**

### Property 39: Erros de autenticação seguem sempre o mesmo formato

Para qualquer erro de autenticação ou autorização do catálogo desta spec, a resposta é sempre Problem Details com `type`, `title`, `status` e `reason` preenchidos, nunca contém rastro de pilha, nome de classe interna ou mensagem de exceção, e toda resposta 401 sempre inclui o cabeçalho `WWW-Authenticate`.

**Validates: Requirements 24.1, 24.2, 24.3**

### Property 40: Toda operação relevante gera exatamente um Registro_de_Auditoria correto

Para qualquer operação dentre as listadas no Requisito 21.1 (login bem-sucedido, login recusado, aplicação de Bloqueio_Temporário, logout, renovação, Reuso detectado, revogação, substituição de Sessão, redefinição pelo Administrador, troca pelo Usuário), a conclusão da operação sempre cria exatamente um Registro_de_Auditoria com os campos exigidos, com `userId` presente se, e somente se, a Conta foi identificada.

**Validates: Requirements 21.1, 21.2, 21.4, 21.7, 13.9**

### Property 41: Registros de auditoria são imutáveis

Para qualquer Registro_de_Auditoria criado por esta spec, nenhuma sequência de operações do Sistema é capaz de alterar seu conteúdo ou de removê-lo.

**Validates: Requirements 21.5**

### Property 42: Falha ao auditar desfaz a operação de Sessão ou de senha

Para qualquer operação de Sessão ou de senha em que a gravação do Registro_de_Auditoria correspondente falhe, o estado de Sessão e de senha permanece exatamente como antes da tentativa, e a Api responde 500 genérico.

**Validates: Requirements 21.6**

## Testing Strategy

### Abordagem dual

- **Testes de propriedade** (FsCheck, `backend/VittaNexo.Tests/Property`, reaproveitando a configuração do `vittanexo-mvp`): cobrem as 42 propriedades acima, com no mínimo 100 iterações cada, usando geradores de `User`, `Session`, `RefreshToken`, senhas (válidas, vazias, só espaço, nos limites 7/8/128/129 caracteres), Canais e sequências de tentativas de login. Cada teste referencia a propriedade do design: **Feature: integrated-authentication, Property N: {texto da propriedade}**.
- **Testes unitários** (exemplos e casos de borda): comportamento específico que não varia com entrada ampla — ex.: 7.2 (Set-Cookie de expiração no logout Web), 9.4/9.5 (chamada a `GET /api/me` na inicialização do Cliente), 13.6 (Aluno inexistente ⇒ 404), 20.1/20.2 (seed vincula Aluno e Conta), 17.2/17.5/17.6/17.10/19.5/19.7 (atributos fixos de cookie/CORS/URL).
- **Testes de integração** (1 a 3 exemplos por fluxo, contra PostgreSQL real via Testcontainers e `WebApplicationFactory`, mesmo padrão do `vittanexo-mvp`): login → `GET /api/me` → renovação → logout ponta a ponta; persistência de `login_lockouts` sobrevivendo a reinício simulado (12.9); redirecionamento HTTPS/HSTS em produção (19.4); inicialização falhando com segredo ausente (19.2, parte de integração além da unidade de validação).
- **Fora de escopo de PBT**: verificação estrutural de ausência de rota pública (1.7, 1.8, 13.1, 16.4), configuração de CORS/ambiente (17.10, 19.1, 20.3, 20.5) e decisões arquiteturais sem comportamento observável isolado (10.3, 22.2) — cobertos por teste de configuração/smoke ou por revisão de código, nunca por iteração aleatória.

### Geradores compartilhados

`User` (com e sem `StudentId`, com e sem `must_change_password`), `Session` (Ativa/Encerrada/Revogada/Expirada, por Canal), `RefreshToken` (válido, usado, expirado, de família revogada), senha (dentro e fora da política), nome de usuário (com variação de caixa/espaços para testar a normalização), payload de claim adulterado (para a Property 11).

## Error Handling

Mesmo padrão do `vittanexo-mvp`: **Domain** expõe resultado explícito (sucesso/motivo), não exceção, para os casos previstos (credenciais inválidas, bloqueio, perfil, política de senha); **Application** converte o resultado em resposta de caso de uso; **Infrastructure** traduz violação de restrição do banco (ex.: índice único de username) para o motivo de negócio equivalente; **Api** tem um middleware central que converte exceção não tratada em 500 genérico (sem detalhe interno, Requisito 24.2) e aplica o catálogo de motivos (seção "Endpoints and DTOs") para os resultados de caso de uso, sempre incluindo `WWW-Authenticate` em respostas 401 (24.3).

## Traceability

| Requisito | Seção do design |
|---|---|
| 1 (cadastro) | Endpoints (`POST /api/students`), Property 1 |
| 2 (login) | Endpoints (`POST /api/auth/login`), Sequence: Login Web/Mobile, Properties 2–4 |
| 3 (Canal) | Security Rules, Property 5–7 |
| 4 (tokens) | Data Models (`refresh_tokens`), Security Rules, Properties 8–12 |
| 5 (renovação/rotação) | Sequence: Renovação, Detecção de Reuso; Concurrency; Properties 13–15 |
| 6 (uma sessão por canal) | Data Models (índice único), Concurrency; Properties 16–17 |
| 7 (logout) | Sequence: Logout; Property 18 |
| 8 (controle/revogação de sessões) | Endpoints (`/api/sessions`); Sequence: Revogação; Properties 19–20 |
| 9 (identificação do usuário) | Endpoints (`GET /api/me`); Property 21 |
| 10 (proteção de rotas) | Components (`ICurrentUserContext`), Clients (proteção de rotas); Property 22 |
| 11 (sessão expirada nos clientes) | Clients (interceptor); Sequence: Sessão expirada; Property 23 |
| 12 (força bruta/bloqueio) | Data Models (`login_lockouts`, `login_rate_limits`); Security Rules; Properties 24–26 |
| 13 (redefinição assistida) | Endpoints (`PUT /api/students/{id}/credentials`); Sequence: Redefinição; Properties 28–29 |
| 14 (troca obrigatória) | Sequence: Troca obrigatória; Property 30 |
| 15 (hash e política de senha) | Security Rules, Por que não adotar Identity; Properties 31–33 |
| 16 (anti-enumeração) | Security Rules; Properties 25, 27 |
| 17 (tokens e CSRF no Web) | Clients (Web); Security Rules; Properties 34–35 |
| 18 (tokens no Mobile) | Clients (Mobile); Property 36 |
| 19 (segredos/HTTPS) | Security Rules; Property 37; Lacunas do código atual |
| 20 (credenciais de demonstração) | Lacunas do código atual; Testing Strategy |
| 21 (auditoria) | Audit Integration; Properties 40–42 |
| 22 (parâmetros configuráveis) | Settings Integration; Properties 9, 37 |
| 23 (nomenclatura de Perfis) | Endpoints, Property 11, Property 38; Lacunas do código atual |
| 24 (formato de erro) | Error Handling; Property 39 |
