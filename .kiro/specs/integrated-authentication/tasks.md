# Implementation Plan: Autenticação Integrada (integrated-authentication)

## Overview

Este plano implementa a autenticação integrada do VittaNexo descrita em `requirements.md` e `design.md`: backend ASP.NET Core (.NET 10, C#, EF Core, PostgreSQL), website React (TypeScript, Vite), aplicativo Expo (React Native, Expo Router) e o pacote compartilhado `packages/contracts`. Todos os caminhos abaixo são relativos à raiz do workspace (`c:\Edenilson\VittaNexo`), com o código em `vittanexo/`.

Como o código atual de autenticação em `vittanexo/` nunca foi compilado nem testado, a primeira tarefa estabiliza a base existente (build, testes, typecheck) antes de qualquer extensão. As demais tarefas seguem a ordem de dependência: contratos, modelo de dados e migrations, Settings, Audit, remoção do segredo JWT padrão, hash e bloqueio, tokens/sessões/refresh, autorização e erros, endpoints, seed de demonstração, cookies/CSRF na web, SecureStore no mobile, interceptor de sessão expirada, troca obrigatória de senha (separável), testes de integração e documentação.

Convenções adotadas por este plano:

- **Registro de dependências por convenção.** A tarefa 3.3 cria um registro por varredura de assembly (classes `*UseCase` na Application; classes concretas da Infrastructure com interface homônima `I{Nome}`), de modo que as tarefas seguintes não editem `DependencyInjection.cs`. As classes existentes mantêm o registro explícito atual.
- **Hash de senha.** A escolha deixada em aberto pelo design fica fechada aqui: `Microsoft.AspNetCore.Identity.PasswordHasher<User>` substitui `BCrypt.Net` (tarefa 7.1). Como o código atual nunca rodou em produção, não há migração de hashes; contas de demonstração do banco local são recriadas pelo seed.
- **`Auth.MaxSessionsPerChannel`.** O índice único parcial do design só sustenta o valor 1. Nesta versão a validação de inicialização (tarefa 4.2) recusa valor diferente de 1, até que uma migration futura substitua o índice por um contador transacional.
- **Testes.** Os testes de propriedade dos Requisitos 5, 6 e 12 (mitigação exigida pelo design para o bloqueio e a sessão/token próprios), o teste de respostas genéricas de credenciais (Requisito 16) e o teste de integração ponta a ponta são obrigatórios. Os demais testes de propriedade, unitários e de integração são complementares e marcados com `*`.
- **Tarefas dependentes de premissa ou pendência** trazem a linha "Depende de: AUTH-PREM-nn / AUTH-PEND-nn". Se a resposta do usuário mudar o valor ou o comportamento, só o item indicado muda.

## Tasks

- [ ] 1. Compilar e estabilizar a base de autenticação existente
  - [ ] 1.1 Compilar e estabilizar o backend existente
    - Executar `dotnet restore`, `dotnet build` e `dotnet test` em `vittanexo/backend/VittaNexo.sln` e corrigir todos os erros de compilação e de teste (`AuthService.cs`, `AuthController.cs`, `Program.cs`, `UserRepository.cs`, `VittaNexoDbContext.cs`, `DependencyInjection.cs`, DTOs)
    - Garantir que a migration inicial existe e aplica em um PostgreSQL local, e que os testes existentes (`SchedulingServiceTests`, `StudentServiceTests`) passam
    - Não adicionar funcionalidade nem alterar comportamento além do necessário para compilar e subir
    - _Requisitos: base para 2.1, 2.3, 4.1 (seção "Estado atual do código")_

  - [ ] 1.2 Estabilizar o website e o aplicativo mobile existentes
    - Em `vittanexo/apps/web` e `vittanexo/apps/mobile`: instalar dependências, executar typecheck, lint e build, e corrigir os erros em `AuthContext.tsx`, `services/api.ts` e nas telas de login
    - Confirmar que o login atual funciona contra a API estabilizada na tarefa 1.1, sem implementar nada novo
    - _Requisitos: base para 9.4, 9.5, 17.5 (seção "Estado atual do código")_

  - [ ] 1.3 Preparar a infraestrutura de testes
    - Backend (`vittanexo/backend/VittaNexo.Tests`): adicionar FsCheck, `Testcontainers.PostgreSql` e `Microsoft.AspNetCore.Mvc.Testing`; criar as pastas `Property/` e `Integration/` e uma fábrica de `WebApplicationFactory` com PostgreSQL real
    - Web e mobile: configurar o executor de testes (Vitest no web, Jest com `jest-expo` no mobile) e `fast-check`
    - _Requisitos: Testing Strategy do design_

- [ ] 2. Criar o pacote compartilhado `packages/contracts`
  - [ ] 2.1 Criar `vittanexo/packages/contracts` com os tipos de autenticação
    - Criar o workspace raiz (`vittanexo/package.json` com workspaces) e o pacote TypeScript `packages/contracts`
    - Definir `Role` (`Aluno` | `Administrador`), `Channel` (`Web` | `Mobile`), enum `AuthReason` do catálogo de motivos, `LoginRequest`, `LoginResponse`, `RefreshRequest`, `MeResponse`, `SessionSummary`, `TemporaryPasswordResponse` e o tipo `ProblemDetails` com `reason`
    - Não incluir o campo `mustChangePassword`; ele é adicionado pela tarefa 17.1 (AUTH-PREM-01)
    - Não incluir regras de negócio (política de senha, bloqueio, autorização)
    - _Requisitos: 2.2, 3.1, 9.1, 23.1, 23.3, 23.4, 24.1, 24.4_

  - [ ] 2.2 Integrar o pacote nos apps web e mobile
    - Configurar a dependência de workspace, `tsconfig` paths e a configuração do Metro para monorepo no mobile
    - Substituir em `AuthContext.tsx` (web e mobile) os tipos `'Student' | 'Admin'` pelo `Role` do contrato (`Aluno` | `Administrador`), ajustando as comparações de navegação por Perfil
    - _Requisitos: 23.3, 23.4_

- [ ] 3. Modelo de dados e migrations de autenticação
  - [ ] 3.1 Estender o Domain com as entidades de autenticação
    - Estender `User` com `UsernameNormalized`, `IsSeedAccount`, `TempPasswordExpiresAt` e `RowVersion`
    - Criar as entidades `Session`, `RefreshToken`, `LoginLockout`, `LoginRateLimit` e os enums de Canal e situação da Sessão (`Ativa`, `Encerrada`, `Revogada`, `Expirada`)
    - Criar o mapeamento de borda entre o papel interno (`Student`/`Admin`) e o Perfil dos contratos (`Aluno`/`Administrador`)
    - A coluna `must_change_password` não entra aqui; ela pertence à tarefa 17.1 (AUTH-PREM-01)
    - Depende de: AUTH-PREM-04 (`TempPasswordExpiresAt`)
    - _Requisitos: 2.4, 4.5, 6.1, 12.9, 20.1, 23.2_

  - [ ] 3.2 Configurar o EF Core e gerar a migration
    - Mapear as tabelas `sessions`, `refresh_tokens`, `login_lockouts`, `login_rate_limits` e as novas colunas de `users` em `VittaNexoDbContext`, com datas `timestamptz` (UTC) e sem exclusão física
    - Criar os índices: `ix_users_username_normalized` (único), `ix_sessions_one_active_per_channel` (único parcial `WHERE status = 'Ativa'`), `ix_refresh_tokens_hash` (único), `ix_refresh_tokens_family`, `ix_refresh_tokens_session`, `ix_sessions_user_id`
    - Preencher `username_normalized` dos usuários existentes na própria migration
    - Verificar que a migration aplica em PostgreSQL limpo e sobre o banco da tarefa 1.1
    - _Requisitos: 4.5, 5.5, 6.1, 6.5, 12.9_

  - [ ] 3.3 Criar interfaces de repositório, repositórios e o registro por convenção
    - Criar `ISessionRepository`, `IRefreshTokenRepository`, `ILockoutRepository` (contador por nome e limite por origem) e estender `IUserRepository` (busca por nome normalizado)
    - Implementar os repositórios em `VittaNexo.Infrastructure/Repositories`
    - Criar o registro por varredura descrito no Overview e chamá-lo uma única vez a partir de `DependencyInjection.cs`
    - _Requisitos: 4.5, 5.5, 6.1, 12.9_

- [ ] 4. Integração com Settings (parâmetros de autenticação)
  - [ ] 4.1 Registrar as chaves `Auth.*` e criar o leitor de parâmetros
    - Reaproveitar `SettingParameter` (ADR-09); se a tabela ainda não existir no código, criá-la com migration
    - Semear de forma idempotente `Auth.AccessTokenMinutes`=5, `Auth.RefreshTokenHours`=24, `Auth.MaxSessionsPerChannel`=1, `Auth.Lockout.MaxFailedAttempts`=5, `Auth.Lockout.WindowMinutes`=15, `Auth.Lockout.DurationMinutes`=15, `Auth.RateLimit.LoginAttemptsPerWindow`=20, `Auth.Password.MinLength`=8, `Auth.Password.MaxLength`=128, `Auth.TemporaryPassword.ValidityHours`=24, `Auth.RefreshReuseGraceSeconds`=0
    - Criar `IAuthSettings`, que lê o valor no momento da operação, com tipos validados e sem constantes de código
    - Depende de: AUTH-PREM-02 (limiares de bloqueio), AUTH-PREM-03 (limites de senha), AUTH-PREM-04 (validade da senha temporária), AUTH-PREM-05 (limite por origem), AUTH-PREM-06 (tolerância de reuso)
    - _Requisitos: 22.1, 22.2, 4.1, 4.4, 6.1, 12.2, 12.8, 13.7, 15.3_

  - [ ] 4.2 Validar os parâmetros na inicialização
    - Implementar `IHostedService` de validação, registrado dentro da extensão de Settings da tarefa 4.1: parâmetro ausente, de tipo inválido ou fora do intervalo impede a inicialização e registra o nome do parâmetro
    - Recusar `Auth.MaxSessionsPerChannel` diferente de 1, com mensagem clara (limitação do índice único parcial)
    - _Requisitos: 22.4, 6.1_

  - [ ]* 4.3 Escrever testes unitários da leitura de parâmetros
    - Alterar um parâmetro e verificar que só tokens e Sessões emitidos depois usam o novo valor
    - _Requisitos: 22.2, 22.3_

- [ ] 5. Integração com Audit
  - [ ] 5.1 Estender `AuditLog` e `IAuditLogger` para eventos de autenticação
    - Acrescentar os `OperationType`: `LoginSucceeded`, `LoginFailed`, `LockoutApplied`, `Logout`, `TokenRefreshed`, `RefreshTokenReuseDetected`, `SessionRevoked`, `SessionReplacedByNewLogin`, `PasswordResetByAdmin`, `PasswordChangedByUser`
    - Gravar tipo, data/hora UTC, resultado, Canal, origem, `userId` (nulo quando a Conta não foi identificada) e `sessionId`; nunca senha, hash, tokens, senha temporária, cookies nem o nome informado de usuário inexistente
    - Fazer a gravação participar da mesma transação do `DbContext` da operação; falha de gravação desfaz a operação
    - Garantir imutabilidade (sem `UPDATE`/`DELETE` no repositório e bloqueio no banco) e gerar a migration das novas colunas
    - _Requisitos: 21.1, 21.2, 21.3, 21.4, 21.5, 21.6, 21.7_

  - [ ]* 5.2 Escrever teste de propriedade para a imutabilidade da auditoria
    - **Property 41: Registros de auditoria são imutáveis**
    - **Validates: Requirements 21.5**

- [ ] 6. Segredo JWT, algoritmo e HTTPS
  - [ ] 6.1 Remover o segredo JWT padrão e validar o segredo na inicialização
    - Remover o literal `"VittaNexoSecretKey2024!..."` de `AuthService.cs` e de `Program.cs` e limpar `appsettings.json`
    - Ler `Jwt:Secret` somente de variável de ambiente ou cofre (user-secrets em desenvolvimento); recusar a inicialização se ausente, com menos de 32 bytes ou igual a um valor de exemplo conhecido (lista de bloqueio com o literal antigo), registrando o motivo sem imprimir o valor
    - Fixar o algoritmo de assinatura, recusar `none`, validar emissor e público e usar tolerância de relógio de 30 segundos
    - _Requisitos: 19.1, 19.2, 19.3, 4.6_

  - [ ] 6.2 Configurar HTTPS, HSTS e proteção dos logs
    - Em produção: `UseHttpsRedirection` e `UseHsts`; `Strict-Transport-Security` em todas as respostas HTTPS
    - Configurar logging para nunca registrar `Authorization`, cookies, tokens, senhas nem o segredo (sem log de cabeçalhos de requisição)
    - _Requisitos: 19.4, 19.6_

  - [ ]* 6.3 Escrever teste de propriedade para a validação de inicialização
    - **Property 37: Inicialização recusa segredos e parâmetros inválidos**
    - **Validates: Requirements 19.2, 22.4**

- [ ] 7. Hash de senha, política de senha e bloqueio
  - [ ] 7.1 Implementar `IPasswordHasher` e `PasswordPolicy`
    - Implementar `IPasswordHasher` sobre `Microsoft.AspNetCore.Identity.PasswordHasher<User>` e remover `BCrypt.Net`
    - Implementar a verificação de hash de custo equivalente contra um valor de referência fixo quando o usuário não existe
    - Implementar `PasswordPolicy` com limites de `Auth.Password.MinLength/MaxLength` e recusa de senha igual à atual, devolvendo `SENHA_FORA_DA_POLITICA`
    - Depende de: AUTH-PREM-03
    - _Requisitos: 15.1, 15.2, 15.3, 16.2, 1.6_

  - [ ] 7.2 Implementar `ILockoutService`
    - Verificar o bloqueio antes de qualquer cálculo de hash; contar Tentativa_Falha mesmo para nome inexistente; aplicar Bloqueio_Temporário ao atingir o limite na janela, sem prorrogar o término; zerar o contador em login bem-sucedido ou redefinição pelo Administrador
    - Aplicar o limite por endereço de origem em `login_rate_limits`, além do bloqueio por nome; persistir tudo no banco; manter as Sessões existentes ativas durante o bloqueio
    - Depende de: AUTH-PREM-02, AUTH-PREM-05
    - _Requisitos: 12.1, 12.2, 12.3, 12.4, 12.5, 12.6, 12.7, 12.8, 12.9, 12.10_

  - [ ]* 7.3 Escrever teste de propriedade para o hash de senha
    - **Property 32: Mesma senha em Contas diferentes produz hashes diferentes**
    - **Validates: Requirements 15.1, 15.2**

  - [ ] 7.4 Escrever teste de propriedade para o contador e o Bloqueio_Temporário
    - **Property 24: Contador e Bloqueio_Temporário evoluem de forma determinística**
    - **Validates: Requirements 12.1, 12.2, 12.5, 12.6, 12.10**

  - [ ] 7.5 Escrever teste de propriedade para o limite por origem
    - **Property 26: Limite por origem é independente do limite por nome**
    - **Validates: Requirements 12.8**

- [ ] 8. Tokens, Sessões e renovação com Rotação e detecção de Reuso
  - [ ] 8.1 Implementar `ITokenService`
    - Gerar o Access_Token JWT com `sub`, `role` (`Aluno`/`Administrador`), `studentId` quando Aluno, `channel`, `sid`, `jti`, `iat` e `exp`, com validade lida de `Auth.AccessTokenMinutes`; nunca incluir senha, hash ou outros dados cadastrais
    - Gerar o Refresh_Token opaco com pelo menos 256 bits de entropia, validade lida de `Auth.RefreshTokenHours`, e calcular o hash SHA-256 para persistência; o valor em claro nunca é gravado
    - Remover a geração de JWT de 8 horas de `AuthService.cs`
    - Depende de: AUTH-PREM-07 (o prazo do Refresh_Token é renovado a cada Rotação, sem limite absoluto; AUTH-PEND-04)
    - _Requisitos: 4.1, 4.2, 4.3, 4.4, 4.5, 23.1_

  - [ ] 8.2 Implementar a criação e a revogação de Sessões
    - Criar a Sessão em transação que revoga a Sessão Ativa anterior do par (usuário, canal) antes de inserir a nova, tratando a violação transitória do índice único com nova tentativa
    - Manter a Sessão de outro Canal intacta; implementar revogação por identificador, por usuário e em lote; atualizar `last_used_at`
    - Registrar `SessionReplacedByNewLogin` e `SessionRevoked` na mesma transação
    - _Requisitos: 6.1, 6.2, 6.3, 6.4, 6.5, 8.5, 21.1_

  - [ ] 8.3 Implementar `RefreshTokenUseCase`
    - Localizar o token por hash; marcar `used_at` com `UPDATE ... WHERE used_at IS NULL` atômico, de modo que só uma de duas requisições concorrentes tenha efeito
    - Em Reuso: revogar a Sessão inteira e todo `refresh_tokens` da família, registrar `RefreshTokenReuseDetected` e responder `SESSAO_ENCERRADA`; aplicar `Auth.RefreshReuseGraceSeconds` na comparação
    - Em sucesso: reler Perfil e vínculo com o Aluno da Conta, emitir novo par na mesma família, atualizar `last_used_at`, usar o Canal gravado na Sessão e registrar `TokenRefreshed`
    - Qualquer falha (expirado, desconhecido, Sessão não Ativa) devolve o mesmo `SESSAO_ENCERRADA`
    - Depende de: AUTH-PREM-06, AUTH-PREM-07
    - _Requisitos: 5.1, 5.2, 5.3, 5.4, 5.5, 5.6, 5.7, 3.6, 16.6_

  - [ ]* 8.4 Escrever teste de propriedade para os claims do Access_Token
    - **Property 8: Claims do Access_Token são completos e exclusivos**
    - **Validates: Requirements 4.2, 4.3**

  - [ ]* 8.5 Escrever teste de propriedade para a validade dos tokens
    - **Property 9: Validade dos tokens segue os parâmetros de Settings**
    - **Validates: Requirements 4.1, 4.4, 5.2, 22.3**

  - [ ]* 8.6 Escrever teste de propriedade para o Refresh_Token
    - **Property 10: Refresh_Token é único, aleatório e nunca persistido em claro**
    - **Validates: Requirements 4.4, 4.5**

  - [ ] 8.7 Escrever teste de propriedade para a Rotação
    - **Property 13: Rotação de Refresh_Token preserva a cadeia e os dados atuais da Conta**
    - **Validates: Requirements 5.1, 5.6, 5.7**

  - [ ] 8.8 Escrever teste de propriedade para o Reuso
    - **Property 14: Reuso de Refresh_Token revoga toda a família**
    - **Validates: Requirements 5.3**

  - [ ] 8.9 Escrever teste de propriedade para a renovação concorrente
    - **Property 15: No máximo uma renovação concorrente com o mesmo token é aceita**
    - **Validates: Requirements 5.5**

  - [ ] 8.10 Escrever teste de propriedade para o limite de Sessões por Canal
    - **Property 16: No máximo uma Sessão Ativa por Canal**
    - **Validates: Requirements 6.1, 6.2, 6.4**

  - [ ] 8.11 Escrever teste de propriedade para logins concorrentes
    - **Property 17: Logins concorrentes no mesmo Canal convergem para uma Sessão**
    - **Validates: Requirements 6.5**

- [ ] 9. Checkpoint - Ensure all tests pass
  - Ensure all tests pass, ask the user if questions arise.

- [ ] 10. Autorização centralizada, Perfis, formato de erros e validação de token
  - [ ] 10.1 Implementar o catálogo de motivos e o middleware de erros
    - Criar o enum de `reason` e o mapeamento de resultado de caso de uso para Problem Details (`type`, `title`, `status`, `reason`), conforme o catálogo do design
    - Criar o middleware que converte exceção não tratada em 500 genérico, sem pilha, nome de classe interna ou mensagem de exceção
    - Registrar `AddHttpContextAccessor` e incluir `WWW-Authenticate` em toda resposta 401
    - _Requisitos: 24.1, 24.2, 24.3_

  - [ ] 10.2 Implementar `ICurrentUserContext` e a autorização centralizada
    - Montar o contexto (userId, Perfil, studentId, sessionId, Canal) a partir dos claims validados; o Canal é exposto só como dado informativo e nunca entra em regra de autorização
    - Aplicar a autorização por Perfil nos casos de uso (ADR-08) e devolver `PERFIL_NAO_AUTORIZADO` (403)
    - Converter `Student`/`Admin` para `Aluno`/`Administrador` em claims, `UserDto` e respostas, e atualizar as verificações de papel dos controladores e serviços existentes (`StudentsController`, `PaymentsController`, `SchedulingsController`, `TimeBlocksController`, `AuditController`)
    - _Requisitos: 10.2, 10.3, 3.4, 23.1, 23.2_

  - [ ] 10.3 Implementar a validação do Access_Token por requisição
    - Configurar `JwtBearer` com eventos que, a cada requisição, conferem a Sessão do `sid` no banco, de modo que a revogação valha na requisição seguinte
    - Responder `SESSAO_EXPIRADA` somente quando a única causa é a expiração dentro de Sessão Ativa; qualquer outra recusa (malformado, assinatura ou algoritmo inválido, Perfil fora de `Aluno`/`Administrador`, Sessão não Ativa) responde `SESSAO_ENCERRADA`
    - Definir a política de autorização padrão que exige autenticação em todo endpoint, exceto login, renovação e logout (`[AllowAnonymous]`)
    - _Requisitos: 4.6, 4.7, 4.8, 4.9, 8.5, 10.1, 23.5_

  - [ ]* 10.4 Escrever teste de propriedade para o motivo de recusa
    - **Property 12: Motivo de recusa reflete a causa de forma consistente**
    - **Validates: Requirements 4.7, 4.8, 4.9, 5.4, 6.3, 8.5, 16.6**

  - [ ]* 10.5 Escrever teste de propriedade para a proteção de rotas
    - **Property 22: Toda rota protegida exige Perfil e autenticação corretos**
    - **Validates: Requirements 10.1, 10.2, 1.3, 13.5**

  - [ ]* 10.6 Escrever teste de propriedade para o Canal na autorização
    - **Property 6: O Canal nunca influencia autorização**
    - **Validates: Requirements 3.4**

  - [ ]* 10.7 Escrever teste de propriedade para a nomenclatura de Perfis
    - **Property 38: Perfis nos contratos são sempre `Aluno`/`Administrador`**
    - **Validates: Requirements 23.1, 23.2**

  - [ ]* 10.8 Escrever teste de propriedade para o formato de erros
    - **Property 39: Erros de autenticação seguem sempre o mesmo formato**
    - **Validates: Requirements 24.1, 24.2, 24.3**

  - [ ]* 10.9 Escrever teste de propriedade para a validação de token
    - **Property 11: Validação de token recusa qualquer adulteração**
    - **Validates: Requirements 4.6, 4.8, 19.3, 23.5**

- [ ] 11. Casos de uso e endpoints de autenticação
  - [ ] 11.1 Implementar a entrega de tokens por Canal
    - `Web`: cookies `vn_at` e `vn_rt` com `HttpOnly`, `Secure` (inclusive em desenvolvimento) e `SameSite=Strict`, `Path` do `vn_rt` restrito a `/api/auth`, `Max-Age` igual à validade do token, tokens omitidos do corpo
    - `Mobile`: tokens no corpo, sem cookies
    - Incluir `Cache-Control: no-store` em toda resposta que entrega ou renova tokens; implementar a expiração dos cookies para o logout Web
    - Depende de: AUTH-PREM-08 (`SameSite=Strict`; AUTH-PEND-05)
    - _Requisitos: 3.7, 3.8, 4.10, 5.8, 5.9, 7.2, 17.1, 17.2, 17.3, 19.7_

  - [ ] 11.2 Implementar `LoginUseCase` e `POST /api/auth/login`
    - Validar, nesta ordem: Canal (`CANAL_INVALIDO`), presença e tamanho de usuário e senha (`DADO_OBRIGATORIO_INVALIDO`, sem hash), bloqueio por nome e por origem, e então as Credenciais com hash de custo uniforme
    - Determinar o Perfil só pela Conta; recusar Conta `Aluno` sem Aluno vinculado e senha temporária expirada com a Resposta_Genérica_de_Credenciais; criar a Sessão, emitir tokens e registrar `LoginSucceeded`, `LoginFailed` e `LockoutApplied`
    - Responder com Perfil, `studentId` e `accessTokenExpiresAt`; aposentar o `AuthService` antigo e o `AuthController` antigo
    - Depende de: AUTH-PREM-04 (recusa de senha temporária expirada)
    - _Requisitos: 2.1, 2.2, 2.3, 2.4, 2.5, 2.6, 2.7, 2.8, 3.1, 3.2, 3.3, 3.5, 12.3, 12.4, 13.7, 16.1_

  - [ ] 11.3 Implementar renovação e logout (`POST /api/auth/refresh`, `POST /api/auth/logout`)
    - `refresh`: ler o Refresh_Token do cookie (`Web`) ou do corpo (`Mobile`) conforme o Canal da Sessão, usar `RefreshTokenUseCase` e entregar o novo par pela entrega da tarefa 11.1
    - `logout`: criar `LogoutUseCase` que revoga a Sessão pelo `sid` do Access_Token (aceitando expirado) ou pelo Refresh_Token válido; responder 204 sempre, inclusive para Sessão já não Ativa; expirar cookies no Canal `Web`; registrar `Logout`
    - _Requisitos: 5.1, 5.8, 5.9, 7.1, 7.2, 7.3, 7.4, 21.1_

  - [ ] 11.4 Implementar `GET /api/me`
    - Criar `MeController` retornando userId, username, Perfil, `studentId` (quando Aluno) e Canal da Sessão; nunca hash, tokens ou outras Sessões; 401 sem Access_Token válido
    - O campo `mustChangePassword` é acrescentado pela tarefa 17.1 (AUTH-PREM-01)
    - _Requisitos: 9.1, 9.2, 9.3_

  - [ ] 11.5 Implementar listagem e revogação de Sessões
    - Criar `ListSessionsUseCase` e `RevokeSessionUseCase` (próprias Sessões, e revogação em lote por Administrador) e `SessionsController` com `GET /api/sessions` (id, Canal, criação e último uso) e `DELETE /api/sessions/{id}` (403 `REGISTRO_DE_OUTRO_ALUNO` para Sessão de outro Usuário)
    - _Requisitos: 8.1, 8.2, 8.3, 8.4, 21.1_

  - [ ] 11.6 Implementar o cadastro de Conta somente pelo Administrador
    - Criar `IIdentityAccountProvisioner.CreateAccountForStudentAsync` e chamá-lo de `StudentService`/`POST /api/students` (somente Administrador), gravando só o hash, com `USUARIO_JA_EXISTE` (409) e `SENHA_FORA_DA_POLITICA` (422)
    - Remover qualquer endpoint público de cadastro ou de registro existente
    - _Requisitos: 1.1, 1.2, 1.3, 1.4, 1.5, 1.6_

  - [ ] 11.7 Implementar a redefinição assistida e a revogação em lote por Administrador
    - Criar `AdminResetPasswordUseCase` e `PUT /api/students/{id}/credentials`: gerar Senha_Temporária, substituir o hash, definir `temp_password_expires_at`, revogar todas as Sessões Ativas do Aluno, encerrar o bloqueio e zerar o contador, registrar `PasswordResetByAdmin` sem a senha; 403 para Aluno e 404 para Aluno inexistente; a senha aparece só nessa resposta
    - Criar `POST /api/students/{id}/sessions/revoke-all` (Administrador)
    - Não criar nenhum endpoint público de recuperação de senha
    - Depende de: AUTH-PREM-04 e AUTH-PEND-03 (senha temporária gerada pelo Sistema, 24 horas, exibida uma vez), AUTH-PEND-01 (nenhuma verificação automática de identidade do Aluno), AUTH-PEND-02 (recuperação da senha do Administrador fica fora do Sistema)
    - _Requisitos: 13.1, 13.3, 13.4, 13.5, 13.6, 13.8, 13.9, 8.4, 8.6, 12.7_

  - [ ] 11.8 Escrever teste de propriedade para a resposta genérica de credenciais e bloqueio
    - **Property 25: Bloqueio e credenciais inválidas produzem a mesma resposta para qualquer nome**
    - **Validates: Requirements 12.3, 12.4, 16.1**

  - [ ]* 11.9 Escrever teste de propriedade para o login bem-sucedido
    - **Property 2: Login bem-sucedido é determinístico a partir da Conta**
    - **Validates: Requirements 2.1, 2.2, 2.4, 2.6, 2.8**

  - [ ]* 11.10 Escrever teste de propriedade para a validação de entrada do login
    - **Property 3: Entrada obrigatória do login é validada antes do hash**
    - **Validates: Requirements 2.5**

  - [ ]* 11.11 Escrever teste de propriedade para a integridade Conta-Aluno
    - **Property 4: Integridade Conta-Aluno**
    - **Validates: Requirements 2.7**

  - [ ]* 11.12 Escrever teste de propriedade para o Canal inválido
    - **Property 5: Canal inválido é sempre recusado**
    - **Validates: Requirements 3.1, 3.2**

  - [ ]* 11.13 Escrever teste de propriedade para a consistência do Canal
    - **Property 7: O Canal é fixado na criação da Sessão e usado de forma consistente**
    - **Validates: Requirements 3.5, 3.6, 3.7, 3.8, 5.8, 5.9**

  - [ ]* 11.14 Escrever teste de propriedade para o logout
    - **Property 18: Logout é idempotente e específico da Sessão**
    - **Validates: Requirements 7.1, 7.3, 7.4**

  - [ ]* 11.15 Escrever teste de propriedade para o isolamento de Sessões
    - **Property 19: Listagem e revogação de Sessões respeitam o isolamento por Usuário**
    - **Validates: Requirements 8.1, 8.2, 8.3, 8.4**

  - [ ]* 11.16 Escrever teste de propriedade para `GET /api/me`
    - **Property 21: `GET /api/me` reflete exatamente o Usuário e a Sessão atuais**
    - **Validates: Requirements 9.1, 9.2**

  - [ ]* 11.17 Escrever teste de propriedade para o cadastro
    - **Property 1: Cadastro restrito e validado**
    - **Validates: Requirements 1.1, 1.2, 1.3, 1.5, 1.6**

  - [ ]* 11.18 Escrever teste de propriedade para a Senha_Temporária
    - **Property 28: Redefinição assistida gera segredo único e nunca persistido em claro**
    - **Validates: Requirements 13.3, 13.4**

  - [ ]* 11.19 Escrever teste de propriedade para a Senha_Temporária expirada
    - **Property 29: Senha_Temporária expirada é tratada como credencial inválida**
    - **Validates: Requirements 13.7**

  - [ ]* 11.20 Escrever teste de propriedade para a revogação após redefinição
    - **Property 20: Mudança de senha revoga Sessões de forma consistente com o autor** (parte da redefinição pelo Administrador; a parte do Usuário está na tarefa 17.7)
    - **Validates: Requirements 8.6, 13.8**

  - [ ]* 11.21 Escrever teste de propriedade para a política de senha
    - **Property 31: Política de senha é aplicada de forma uniforme em todos os pontos de entrada** (cadastro e redefinição; a troca pelo Usuário está na tarefa 17.8)
    - **Validates: Requirements 1.6, 15.3**

  - [ ]* 11.22 Escrever teste de propriedade para os cookies
    - **Property 34: Cookies de Sessão têm os atributos e a validade corretos**
    - **Validates: Requirements 17.1, 17.3, 19.7**

  - [ ]* 11.23 Escrever teste de propriedade para a auditoria das operações
    - **Property 40: Toda operação relevante gera exatamente um Registro_de_Auditoria correto** (o evento `PasswordChangedByUser` é coberto quando a tarefa 17 existir)
    - **Validates: Requirements 21.1, 21.2, 21.4, 21.7, 13.9**

  - [ ]* 11.24 Escrever teste de propriedade para a falha de auditoria
    - **Property 42: Falha ao auditar desfaz a operação de Sessão ou de senha**
    - **Validates: Requirements 21.6**

- [ ] 12. Credenciais de demonstração vinculadas ao Student
  - [ ] 12.1 Reescrever o seed de demonstração
    - Remover o seed de `Program.cs` e criar um seeder que, somente em desenvolvimento ou demonstração, cria o `Student` e a Conta `usuarioteste`/`senhateste` vinculada a ele e a Conta `usuarioadm`/`senhaadm`, ambas com `IsSeedAccount`, usando `IPasswordHasher`
    - Em produção não criar Contas_Semente; se existir uma, recusar o login dela com a Resposta_Genérica_de_Credenciais e registrar um alerta no log
    - _Requisitos: 20.1, 20.2, 20.3, 20.4_

  - [ ]* 12.2 Escrever testes unitários do seed
    - Verificar o vínculo Conta-Aluno, a ausência de seed em produção e a recusa de login de Conta_Semente em produção
    - _Requisitos: 20.1, 20.2, 20.3, 20.4_

- [ ] 13. Checkpoint do backend - Ensure all tests pass
  - Ensure all tests pass, ask the user if questions arise.

- [ ] 14. Cookies, CSRF e o Cliente_Web
  - [ ] 14.1 Implementar a autenticação por cookie, o CSRF e o CORS na API
    - Fazer o `JwtBearer` ler o Access_Token do cookie `vn_at` quando não houver cabeçalho `Authorization`
    - Emitir o cookie legível `vn_csrf` (login e renovação no Canal `Web`) e exigir o cabeçalho `X-CSRF-Token` (double-submit) em POST, PUT, PATCH e DELETE autenticados por cookie; validar `Origin` contra as origens permitidas; recusar com `CSRF_INVALIDO` (403); dispensar a verificação em requisições autenticadas só por `Authorization: Bearer`
    - Configurar CORS apenas com origens explícitas, lidas de configuração, e credenciais habilitadas, sem curinga
    - Depende de: AUTH-PREM-08 e AUTH-PEND-05 (Web e API no mesmo domínio registrável; se não, `SameSite=None; Secure` com este CSRF obrigatório)
    - _Requisitos: 17.7, 17.8, 17.9, 17.10, 17.11_

  - [ ] 14.2 Reescrever a autenticação do Cliente_Web
    - Em `apps/web/src/services/api.ts`: `withCredentials: true`, envio de `X-CSRF-Token` lido de `vn_csrf` nas escritas, sem `Authorization` manual
    - Em `AuthContext.tsx`: remover o armazenamento de token e de usuário; determinar a Sessão por `GET /api/me` na carga; login com `channel: "Web"`; logout por `POST /api/auth/logout`; remover do `localStorage` as chaves legadas `vittanexo_auth_token` e `vittanexo_user` uma única vez
    - Não guardar tokens em `localStorage`, `sessionStorage`, IndexedDB nem URLs; descartar a senha da memória após o envio; exibir a mensagem retornada pela API em falha de login
    - _Requisitos: 9.4, 15.5, 16.7, 17.4, 17.5, 17.6, 7.6, 2.1_

  - [ ] 14.3 Proteger rotas e ajustar telas do website
    - Criar `RequireAuth` em `App.tsx`: indicador de carregamento enquanto `GET /api/me` está pendente, redirecionamento para `/login` sem Sessão e para a página inicial do Aluno quando o Perfil não permite a rota; a decisão vem só da resposta da API
    - Remover qualquer tela ou link de cadastro; substituir a página `ForgotPassword.tsx` pela orientação "Esqueceu a senha? Procure o Administrador." na tela de login; remover credenciais de demonstração do build de produção
    - _Requisitos: 10.4, 10.5, 10.7, 10.8, 1.7, 13.2, 20.5, 23.3_

  - [ ]* 14.4 Escrever teste de propriedade para o anti-CSRF
    - **Property 35: Exigência de anti-CSRF depende só do mecanismo de autenticação usado**
    - **Validates: Requirements 17.7, 17.8, 17.9, 17.11**

  - [ ]* 14.5 Escrever testes unitários do website
    - `RequireAuth` (carregando, sem Sessão, Perfil incompatível), limpeza do `localStorage` legado e ausência de link de cadastro
    - _Requisitos: 10.4, 10.5, 10.7, 17.5, 1.7_

- [ ] 15. SecureStore e o Cliente_Mobile
  - [ ] 15.1 Criar o armazenamento seguro de tokens
    - Criar `apps/mobile/src/services/tokenStore.ts` sobre o Expo SecureStore: gravar, ler e limpar Access_Token e Refresh_Token; falha de leitura vale como não autenticado; nenhum uso de AsyncStorage, arquivo ou log para tokens e senhas
    - _Requisitos: 18.1, 18.2, 18.5_

  - [ ] 15.2 Reescrever a autenticação do Cliente_Mobile
    - Em `src/services/api.ts` e `src/contexts/AuthContext.tsx`: `Authorization: Bearer` com o token do `tokenStore`; login com `channel: "Mobile"` e gravação dos tokens; consulta a `GET /api/me` na inicialização; logout que limpa os tokens mesmo com a API inacessível
    - Recusar URL base sem HTTPS em produção; nunca persistir a senha digitada; remover credenciais de demonstração do build de produção
    - _Requisitos: 7.5, 9.5, 15.5, 15.6, 18.3, 18.4, 19.5, 20.5_

  - [ ] 15.3 Proteger rotas e ajustar telas do aplicativo
    - Em `app/_layout.tsx` e `app/(app)/_layout.tsx`: `<Redirect href="/login" />` sem Sessão e redirecionamento para a página inicial do Aluno quando o Perfil não permite a rota
    - Remover tela ou link de cadastro; trocar `(auth)/forgot-password.tsx` pela orientação "Esqueceu a senha? Procure o Administrador."
    - _Requisitos: 10.6, 10.7, 1.8, 13.2, 23.4_

  - [ ]* 15.4 Escrever testes unitários do armazenamento de tokens
    - Gravação e leitura no SecureStore, falha de leitura tratada como não autenticado
    - _Requisitos: 18.1, 18.5_

- [ ] 16. Interceptor de sessão expirada
  - [ ] 16.1 Implementar o interceptor compartilhado em `packages/contracts`
    - Criar uma função que, diante de 401 com `SESSAO_EXPIRADA`, inicia uma única renovação (promise compartilhada entre requisições simultâneas) e repete a requisição original uma única vez; com `SESSAO_ENCERRADA` não tenta renovar
    - Falha de renovação por 401 ou segunda recusa descarta a sessão local e aciona o callback de saída com as mensagens "Sua sessão expirou. Entre novamente." ou "Sua sessão foi encerrada. Entre novamente."; erro de rede ou 5xx mantém a sessão e permite nova tentativa
    - Receber por injeção a forma de obter e gravar tokens e de enviar o Refresh_Token, mantendo o pacote livre de regra de negócio
    - Depende de: AUTH-PREM-06 (um único pedido de renovação por Cliente evita falso positivo de Reuso)
    - _Requisitos: 11.1, 11.2, 11.3, 11.4, 11.5, 11.6, 24.4_

  - [ ] 16.2 Ligar o interceptor ao Cliente_Web
    - Usar o interceptor em `apps/web/src/services/api.ts`; ao descartar a sessão, chamar o logout da API para remover os cookies e navegar para o login com a mensagem
    - _Requisitos: 11.1, 11.2, 11.3, 11.5, 11.8_

  - [ ] 16.3 Ligar o interceptor ao Cliente_Mobile
    - Usar o interceptor em `apps/mobile/src/services/api.ts` com o `tokenStore`; gravar o novo par no SecureStore antes de usá-lo em outra requisição; ao descartar a sessão, remover os tokens
    - _Requisitos: 11.1, 11.2, 11.4, 11.5, 11.7, 18.3_

  - [ ]* 16.4 Escrever teste de propriedade para o interceptor
    - **Property 23: O interceptor do Cliente renova no máximo uma vez por falha e nunca duplica renovação concorrente**
    - **Validates: Requirements 11.1, 11.2, 11.5**

  - [ ]* 16.5 Escrever teste de propriedade para a persistência no Mobile
    - **Property 36: Cliente Mobile persiste o novo par de tokens antes de reutilizá-lo**
    - **Validates: Requirements 18.3**

  - [ ]* 16.6 Escrever testes unitários do interceptor
    - Falha de renovação por 401, por rede e por 5xx; segunda recusa após o reenvio; mensagens exibidas
    - _Requisitos: 11.3, 11.4, 11.6_

- [ ] 17. Troca obrigatória de senha (AUTH-PREM-01)

  > **Grupo separável.** Todo o grupo 17 depende da premissa AUTH-PREM-01, que o usuário não aprovou. Se a premissa for rejeitada, remova a tarefa 17 inteira e desfaça os pontos de contato listados na seção "Mapa de remoção da tarefa 17" em Notes. Nada fora desse mapa depende do grupo. Se for aprovada, AUTH-PEND-06 mantém `PUT /api/me/password` exposto ao Cliente apenas neste fluxo.

  - [ ] 17.1 Acrescentar `must_change_password` ao modelo, aos casos de uso e aos contratos
    - Migration separada adicionando `users.must_change_password` (padrão `false`) e a propriedade em `User`
    - Marcar a Conta como Troca_Obrigatória_de_Senha em `IIdentityAccountProvisioner` (criação) e em `AdminResetPasswordUseCase` (redefinição)
    - Acrescentar `mustChangePassword` a `LoginResponse` e `MeResponse` no backend e em `packages/contracts`, preenchido por `LoginUseCase` e `MeController`
    - Depende de: AUTH-PREM-01
    - _Requisitos: 14.1, 2.2, 9.1_

  - [ ] 17.2 Implementar `ChangeOwnPasswordUseCase` e `PUT /api/me/password`
    - Validar a senha atual (incorreta devolve `SENHA_ATUAL_INCORRETA`, 422, e conta como Tentativa_Falha da Conta) e a nova senha pela `PasswordPolicy` (igual à atual ou fora da política devolve `SENHA_FORA_DA_POLITICA`)
    - Substituir o hash, remover a marca de troca obrigatória, revogar as demais Sessões do Usuário e preservar a atual, usar `row_version` contra concorrência e registrar `PasswordChangedByUser` na mesma transação
    - Depende de: AUTH-PREM-01, AUTH-PEND-06
    - _Requisitos: 14.3, 14.4, 14.5, 8.7, 21.1_

  - [ ] 17.3 Implementar a restrição de operações durante a troca obrigatória
    - Criar o filtro de autorização que, para Conta marcada, só permite `PUT /api/me/password`, `GET /api/me`, renovação e logout, e recusa o restante com `TROCA_DE_SENHA_OBRIGATORIA` (403)
    - Depende de: AUTH-PREM-01
    - _Requisitos: 14.2_

  - [ ] 17.4 Criar a tela de troca de senha no website
    - Criar `apps/web/src/pages/ChangePassword.tsx` e a navegação forçada para ela quando `mustChangePassword` for verdadeiro, omitindo as demais telas até a conclusão
    - Depende de: AUTH-PREM-01
    - _Requisitos: 14.6_

  - [ ] 17.5 Criar a tela de troca de senha no aplicativo
    - Criar `apps/mobile/app/(auth)/change-password.tsx` e a navegação forçada quando `mustChangePassword` for verdadeiro, omitindo as demais telas até a conclusão
    - Depende de: AUTH-PREM-01
    - _Requisitos: 14.6_

  - [ ]* 17.6 Escrever teste de propriedade para a troca obrigatória
    - **Property 30: Troca obrigatória de senha restringe operações até a conclusão**
    - **Validates: Requirements 14.1, 14.2, 14.3, 14.4**

  - [ ]* 17.7 Escrever teste de propriedade para a revogação após troca pelo Usuário
    - **Property 20: Mudança de senha revoga Sessões de forma consistente com o autor** (parte da troca pelo próprio Usuário)
    - **Validates: Requirements 8.7**

  - [ ]* 17.8 Escrever teste de propriedade para a política de senha na troca
    - **Property 31: Política de senha é aplicada de forma uniforme em todos os pontos de entrada** (ponto de entrada da troca)
    - **Validates: Requirements 14.5, 15.3**

- [ ] 18. Integração final e testes ponta a ponta
  - [ ] 18.1 Consolidar o pipeline e a composição da API
    - Revisar `Program.cs` e a ordem do pipeline (HTTPS/HSTS, tratamento de exceção, CORS, autenticação, CSRF, autorização, filtro de troca obrigatória quando existir) e garantir que nenhuma classe criada nas tarefas anteriores fique sem registro ou uso
    - Aplicar migrations na inicialização em desenvolvimento e confirmar `dotnet build` sem erros
    - _Requisitos: 10.1, 17.7, 19.4, 22.4_

  - [ ] 18.2 Escrever o teste de integração ponta a ponta do ciclo de sessão
    - Com `WebApplicationFactory` e PostgreSQL real (Testcontainers): login, `GET /api/me`, renovação, reuso do token antigo e logout, nos Canais `Web` (cookies e CSRF) e `Mobile` (corpo e `Authorization`)
    - Verificar também que novo login no mesmo Canal revoga a Sessão anterior e que o outro Canal permanece Ativo
    - _Requisitos: 2.1, 3.7, 3.8, 5.1, 5.3, 6.2, 6.4, 7.1, 9.1, 17.7_

  - [ ]* 18.3 Escrever testes de integração complementares
    - Bloqueio persistido após reinício simulado (12.9); redefinição assistida com revogação de Sessões; recusa de inicialização sem segredo (19.2); HSTS e redirecionamento em produção (19.4)
    - _Requisitos: 12.9, 13.3, 13.8, 19.2, 19.4_

  - [ ]* 18.4 Escrever testes unitários complementares
    - Cookie expirado no logout Web (7.2), 404 de Aluno inexistente (13.6), `Path` do cookie `vn_rt` (17.2), CORS sem curinga (17.10), HTTPS obrigatório no Mobile em produção (19.5)
    - _Requisitos: 7.2, 13.6, 17.2, 17.10, 19.5_

  - [ ]* 18.5 Escrever teste de propriedade para dados sensíveis
    - **Property 33: Dados sensíveis nunca aparecem fora do armazenamento de credenciais**
    - **Validates: Requirements 15.4, 19.6, 13.4, 21.3**

  - [ ]* 18.6 Escrever teste de propriedade para o tempo de resposta do login
    - **Property 27: Diferença de tempo de resposta entre usuário existente e inexistente é desprezível**
    - **Validates: Requirements 16.2, 16.3**

- [ ] 19. Documentação técnica
  - [ ] 19.1 Atualizar a documentação da API
    - Atualizar `vittanexo/backend/docs/API.md` com os endpoints, DTOs, catálogo de motivos, entrega de tokens por Canal, CSRF e os parâmetros `Auth.*`
    - _Requisitos: 24.1, 22.1_

  - [ ] 19.2 Documentar configuração e operação
    - Atualizar os `README.md` de `apps/web` e `apps/mobile` e criar `vittanexo/backend/docs/AUTH-SETUP.md` com: variável de ambiente `Jwt__Secret` e user-secrets, origens CORS permitidas, ambiente de demonstração e credenciais semente, e o estado das premissas e pendências AUTH-PREM-01 a AUTH-PREM-08 e AUTH-PEND-01 a AUTH-PEND-06
    - _Requisitos: 19.1, 20.1, 20.3_

- [ ] 20. Checkpoint final - Ensure all tests pass
  - Ensure all tests pass, ask the user if questions arise.

## Notes

- Tarefas com `*` são complementares e podem ser puladas para um MVP mais rápido. Os testes de propriedade dos Requisitos 5, 6 e 12, o teste da resposta genérica de credenciais (Propriedade 25) e o teste de integração ponta a ponta (18.2) são obrigatórios.
- Cada tarefa referencia requisitos específicos para rastreabilidade. As tarefas de teste de propriedade citam o número da propriedade do design.
- Os pontos de checkpoint (9, 13 e 20) validam a construção incremental.
- Não há tarefas de implantação, coleta de feedback ou execução manual do aplicativo; a verificação é feita por testes automatizados.
- Servidores de desenvolvimento (`npm run dev`, `npx expo start`, `dotnet watch`) não devem ser iniciados pelo agente. Use `vitest --run`, `jest --ci` e `dotnet test`.

### Dependência de premissas e pendências

| Item | Tarefas que dependem | Efeito se a resposta for outra |
|---|---|---|
| AUTH-PREM-01 (troca obrigatória) | 17 (todas) | Remover a tarefa 17 conforme o mapa abaixo |
| AUTH-PREM-02 (limiares de bloqueio) | 4.1, 7.2 | Alterar três valores em Settings |
| AUTH-PREM-03 (senha de 8 a 128) | 4.1, 7.1 | Alterar valores em Settings; classes de caracteres exigem ajuste em `PasswordPolicy` |
| AUTH-PREM-04, AUTH-PEND-03 (Senha_Temporária de 24 horas) | 3.1, 4.1, 11.2, 11.7 | Trocar por senha digitada ou token de redefinição altera 11.7 e a coluna `temp_password_expires_at` |
| AUTH-PREM-05 (20 tentativas por origem) | 4.1, 7.2 | Alterar o valor ou remover o limite por origem |
| AUTH-PREM-06 (reuso sem tolerância) | 4.1, 8.3, 16.1 | Definir `Auth.RefreshReuseGraceSeconds` maior que zero |
| AUTH-PREM-07, AUTH-PEND-04 (sem limite absoluto de Sessão) | 8.1, 8.3 | Acrescentar `sessions.absolute_expires_at` e verificá-lo na Rotação |
| AUTH-PREM-08, AUTH-PEND-05 (mesmo domínio registrável) | 11.1, 14.1 | Trocar para `SameSite=None; Secure`, mantendo o CSRF |
| AUTH-PEND-01 (confirmação de identidade na redefinição) | 11.7 | Acrescentar campo de confirmação ao DTO |
| AUTH-PEND-02 (recuperação da senha do Administrador) | 11.7 | Procedimento operacional fora do Sistema; nenhum endpoint criado |
| AUTH-PEND-06 (Aluno altera a própria senha fora da troca obrigatória) | 17.2 | Basta expor a tela ao Cliente; nenhuma mudança de endpoint |

### Mapa de remoção da tarefa 17 (se AUTH-PREM-01 for rejeitada)

Além de excluir as tarefas 17.1 a 17.8, desfazer estes pontos de contato, todos introduzidos pela tarefa 17.1 ou por ela estendidos:

- Migration separada de `must_change_password` e a propriedade `MustChangePassword` em `User`.
- Marcação da Conta em `IIdentityAccountProvisioner` (11.6) e em `AdminResetPasswordUseCase` (11.7).
- Campo `mustChangePassword` em `LoginResponse`, `MeResponse` e `packages/contracts`, e seu preenchimento em `LoginUseCase` (11.2) e `MeController` (11.4).
- Registro do filtro de autorização no pipeline (`Program.cs`, tarefa 18.1) e as telas `ChangePassword.tsx` e `change-password.tsx` com a navegação forçada.
- `PUT /api/me/password` deixa de existir e, com ele, a revogação de Sessões do Requisito 8.7; o Requisito 14 é removido de `requirements.md` e de `design.md` em fase própria.

### Limitação conhecida

`Auth.MaxSessionsPerChannel` só aceita o valor 1 nesta versão (ver Overview e tarefa 4.2). Valores maiores exigem trocar o índice `ix_sessions_one_active_per_channel` por um contador transacional.

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1.1", "1.2"] },
    { "id": 1, "tasks": ["1.3"] },
    { "id": 2, "tasks": ["2.1", "3.1", "6.1"] },
    { "id": 3, "tasks": ["2.2", "3.2", "6.2"] },
    { "id": 4, "tasks": ["3.3", "15.1"] },
    { "id": 5, "tasks": ["4.1"] },
    { "id": 6, "tasks": ["4.2", "4.3", "5.1"] },
    { "id": 7, "tasks": ["5.2", "6.3", "7.1", "8.1"] },
    { "id": 8, "tasks": ["7.2", "7.3", "8.2", "8.4", "8.5", "8.6"] },
    { "id": 9, "tasks": ["7.4", "7.5", "8.3", "8.10", "8.11"] },
    { "id": 10, "tasks": ["8.7", "8.8", "8.9"] },
    { "id": 11, "tasks": ["9"] },
    { "id": 12, "tasks": ["10.1"] },
    { "id": 13, "tasks": ["10.2", "10.3"] },
    { "id": 14, "tasks": ["10.4", "10.6", "10.8", "10.9", "11.1"] },
    { "id": 15, "tasks": ["11.2", "11.4", "11.5", "11.6"] },
    { "id": 16, "tasks": ["11.3", "11.7", "12.1"] },
    { "id": 17, "tasks": ["10.5", "10.7", "11.8", "11.9", "11.10", "11.11", "11.12", "11.13", "11.14", "11.15", "11.16", "11.17", "11.18", "11.19", "11.20", "11.21", "11.22", "11.23", "11.24", "12.2"] },
    { "id": 18, "tasks": ["13"] },
    { "id": 19, "tasks": ["14.1", "15.2", "16.1", "17.1"] },
    { "id": 20, "tasks": ["14.2", "14.4", "15.3", "15.4", "16.4", "17.2", "17.3"] },
    { "id": 21, "tasks": ["14.3", "16.2", "16.3", "17.6", "17.7", "17.8"] },
    { "id": 22, "tasks": ["14.5", "16.5", "16.6", "17.4", "17.5"] },
    { "id": 23, "tasks": ["18.1"] },
    { "id": 24, "tasks": ["18.2", "18.3", "18.4", "18.5", "18.6", "19.1", "19.2"] },
    { "id": 25, "tasks": ["20"] }
  ]
}
```
