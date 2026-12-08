# Problemas conhecidos

Classificação: Crítico (impede compilar, executar ou compromete segurança), Alto, Médio, Baixo.
"Verificado" indica que foi confirmado por execução. "Observado no código" indica leitura sem execução.

## Crítico

| ID | Problema | Local | Origem |
|---|---|---|---|
| C-01 | O backend não compila. `VittaNexo.Application` usa `IConfiguration` e JWT sem referenciar os pacotes. | `Application/VittaNexo.Application.csproj`, `Services/AuthService.cs` | Verificado |
| C-02 | `CreateAsync` busca o aluno passando a data (`request.ScheduledDate`) no lugar de `request.StudentId`. Não compila e, se compilasse, nunca acharia o aluno. | `Application/Services/SchedulingService.cs`, linha 90 | Verificado (grep) |
| C-03 | O mobile não passa no typecheck. `tokens.json` tem sintaxe TypeScript (`as const`) dentro de JSON. | `apps/mobile/src/theme/tokens.json` | Verificado |
| C-04 | O web não compila (8 erros TypeScript). | `apps/web/src` | Verificado |
| C-05 | O token JWT do web fica em `localStorage`, contra a regra "não armazenar tokens no Local Storage". | `apps/web/src/contexts/AuthContext.tsx` | Observado no código |
| C-06 | O segredo JWT tem valor padrão no código e em `appsettings.json`. Credenciais não devem estar no código. | `Api/Program.cs`, `Api/appsettings.json`, `AuthService.cs` | Observado no código |

## Alto

| ID | Problema | Local | Origem |
|---|---|---|---|
| A-01 | Não existem migrations. O backend usa `EnsureCreatedAsync`, que não é versionável. O pedido era criar migrations. | `Api/Program.cs` | Verificado (nenhum arquivo de migration) |
| A-02 | Os usuários demo são criados sem vínculo com um `Student`. `GET /api/students/me` e rotas do aluno falham para `usuarioteste`. | `Api/Program.cs` | Observado no código |
| A-03 | Os agendamentos não usam transação. Recorrência cria ocorrência por ocorrência sem `BeginTransaction`. Conflito e limite semanal são verificados e depois gravados sem controle de concorrência. Dois pedidos simultâneos podem passar, inclusive dois alunos disputando a última vaga de um horário (lotação). | `SchedulingService.cs`, `SchedulingRepository.cs` | Observado no código |
| A-04 | O limite semanal conta só `Scheduled` e depois subtrai os cancelados da mesma semana. Isso reduz o uso contado abaixo do real e deixa o aluno ultrapassar o limite. Transferência marca o status como `Transferred`, que sai da contagem. | `SchedulingRepository.GetWeeklyScheduledCountAsync`, `GetWeeklyCancelledCountAsync`, `SchedulingService.TransferAsync` | Observado no código |
| A-05 | O bloqueio por pendência não cobre o cancelamento. `CreateAsync`, `CreateRecurringAsync` e `TransferAsync` chamam `CanStudentScheduleAsync`, mas `CancelAsync` não chama. Um aluno com "Acesso com pendência" consegue cancelar, contra a regra aprovada. | `SchedulingService.CancelAsync` | Observado no código |
| A-06 | O fuso America/Sao_Paulo e a semana de segunda a domingo não estão tratados de forma centralizada. O cálculo usa `DateTime.UtcNow`. A mensalidade atrasada depende do status gravado (`Overdue`), e nada atualiza `Pending` para `Overdue`. | `MonthlyPaymentRepository`, `StudentService.MapToDto` | Observado no código |
| A-07 | Faltam camadas pedidas: tratamento global de exceções, versionamento de API, health checks, validação de entrada e logging estruturado. | `Api` | Observado no código |
| A-08 | Faltam `packages/` (api-client, contracts, shared-utils), `.gitignore`, `.env.example`, configuração do monorepo e README raiz. | `vittanexo/` | Verificado |
| A-09 | Os tipos da API estão duplicados à mão no web e no mobile. Nenhum contrato é gerado do OpenAPI. | `apps/*/src/services/api.ts` | Observado no código |
| A-10 | O web não tem configuração de lint (C-04 relacionado) nem testes. O mobile não tem testes. | `apps/web`, `apps/mobile` | Verificado |

## Médio

| ID | Problema | Origem |
|---|---|---|
| M-01 | Dependência com vulnerabilidade conhecida: `System.Security.Cryptography.Pkcs 9.0.0` (alta, GHSA-846f-f764-76mx; moderada, GHSA-2fmv-rv2c-59x7), trazida em `VittaNexo.Api`. | Verificado |
| M-02 | A tela "Esqueci minha senha" no web e no mobile só exibe "em desenvolvimento". A spec `integrated-authentication` define recuperação assistida pelo Administrador, então a tela deve ser substituída por uma orientação ao usuário. | Observado no código |
| M-03 | As telas de agendar, transferir e recorrência não existem no mobile. A rota `/(app)/schedule/new` usada em botões não existe. No web, só o aluno cancela, e o administrador não agenda, não transfere e não cria recorrência. | Observado no código |
| M-04 | Os dados do dashboard administrativo calculam "total recebido" a partir de pagamentos pendentes (`GetPendingAsync`), então o valor tende a zero. | Observado no código |
| M-05 | Textos e documentos usam "© 2024" com a data atual em 2026. | Observado no código |

## Baixo

| ID | Problema |
|---|---|
| B-01 | Imports e variáveis não usados no web e no mobile. |
| B-02 | `alert()` e `confirm()` do navegador no web no lugar de componentes de modal e mensagem. |
| B-03 | Os componentes `Layout` e telas usam texto fixo em português, sem camada de internacionalização. Aceitável para o MVP. |

## Itens não auditados
Acessibilidade em dispositivo, desempenho, compatibilidade Android e iOS, LGPD, cobertura de testes e comportamento com PostgreSQL real não foram avaliados nesta rodada.

---

## Atualização (rodada 2, 04/12/2026)

| ID | Estado |
|---|---|
| C-01 | **Resolvido.** O backend compila. |
| C-02 | **Resolvido.** A busca usa `request.StudentId`. |
| C-03 | **Resolvido.** `tokens.json` é JSON válido e o mobile passa no typecheck. |
| C-04 | **Resolvido.** O web compila. |
| M-01 | **Resolvido.** `System.Security.Cryptography.Pkcs` fixado em 10.0.15, sem avisos de vulnerabilidade. |
| A-10 | **Parcial.** O web tem configuração de lint. Web e mobile continuam sem testes. |
| C-05, C-06, A-01 a A-09, M-02 a M-05, B-01 a B-03 | **Abertos.** C-05 e C-06 serão tratados na spec `integrated-authentication`. |

### Novos achados
| ID | Gravidade | Problema |
|---|---|---|
| N-01 | Alto | Faltam os arquivos de imagem do `app.json` (`icon.png`, `splash-icon.png`, `adaptive-icon.png`, `favicon.png`). Um build de EAS falha. |
| N-02 | Alto | A rota `/(app)/schedule/new` não existe no mobile e quebra em execução (M-03 relacionado). |
| N-03 | Médio | `npm audit` do mobile: 23 vulnerabilidades (1 crítica, 5 altas), não analisadas. |
| N-04 | Médio | A connection string de desenvolvimento só funciona com o `user-secrets` da máquina atual. Outro desenvolvedor precisa criar o banco e o segredo. Falta documentar isso num README. |
| N-05 | Baixo | 4 avisos de lint no web e 12 no mobile. |

---

## Achados funcionais do diagnóstico visual (04/12/2026)

Encontrados durante a análise da modernização visual. Ficam fora do escopo dela e não foram corrigidos.

| ID | Gravidade | Problema | Origem |
|---|---|---|---|
| F-01 | **Alto** | As aulas aparecem com **um dia a menos** no web e no mobile. A API devolve `"scheduledDate":"2026-12-07T00:00:00Z"`, e `new Date(...)` no fuso America/Sao_Paulo vira 06/12 às 21:00. A causa é o conversor UTC que adicionei ao `DbContext` para o PostgreSQL aceitar as datas: ele marca a data da aula, que é só um dia, como meia-noite UTC. | Verificado na API |
| F-02 | Alto | O botão "Agendar" do mobile leva a `/(app)/schedule/new`, que não existe. | Observado no código (N-02) |
| F-03 | Médio | Telas previstas no MVP que não existem: edição de aluno, agendamento, transferência e recorrência pela interface (aluno e administrador) e Configurações. A modernização não as cria. | Observado no código |
| F-04 | Médio | Controle sem ação: a chave "Notificações" no Perfil mobile. | Observado no código |
| F-05 | Médio | As credenciais de demonstração aparecem na tela de login em qualquer ambiente, inclusive num build de produção. | Observado no código |
| F-06 | Baixo | O "Total recebido" do painel admin soma pagamentos da lista de pendentes e tende a zero (M-04). | Observado no código |

### Atualização (07/12/2026)

| ID | Estado |
|---|---|
| F-01 | **Resolvido nas telas.** Web e mobile exibem a data da aula pelo dia de calendário (`AAAA-MM-DD`). O banco continua gravando o dia como meia-noite UTC. |
| F-02 / F-03 (agendamento) | **Resolvido.** Aluno agenda aula avulsa pelo web ("Agendar aula" no Início e na Agenda) e pelo app (botão "Agendar"). Transferência, recorrência e agendamento pelo administrador continuam sem tela. |
| A-04 | **Resolvido.** A contagem semanal descontava as canceladas duas vezes e permitia passar do limite (o aluno demo chegou a 3 aulas com limite 2). Agora conta só as aulas ativas, em semana de segunda a domingo no fuso America/Sao_Paulo. Teste de regressão em `SchedulingServiceTests`. |
| N-06 | Baixo | No app rodando no navegador, a confirmação "Aula agendada" (`Alert.alert`) não aparece, porque o React Native Web não implementa alertas nativos. A aula aparece na lista. |

---

## Gestão de Clientes (07/12/2026)

Situação depois da especificação `client-management` (perfis ADM, Cliente e Aluno).

| ID | Estado |
|---|---|
| F-04 | **Parcial.** "Alterar senha" no Perfil passou a funcionar no web e no mobile (formulário com senha atual, senha nova e confirmação), e o item saiu da descrição de F-04. A chave "Notificações" do Perfil mobile continua sem ação. |
| C-05 | **Aberto.** O token do Portal continua em `localStorage` (`apps/web/src/lib/session.ts`). A gestão de Clientes guarda ali também a indicação de troca obrigatória de senha. A troca para cookie seguro continua prevista na spec `integrated-authentication`. A redefinição e a troca de senha já invalidam os tokens antigos do usuário. |

### Limitações conhecidas da gestão de Clientes

| ID | Gravidade | Problema | Origem |
|---|---|---|---|
| G-01 | Baixo | A mensalidade da plataforma não tem cobrança automática nem envio de boleto ou Pix. O ADM registra cada pagamento à mão (decisão D-3). | Decisão aprovada |
| G-02 | Médio | A mensalidade da plataforma só é gerada para o mês atual, no cadastro do Cliente e quando o ADM abre o Portal. Um mês em que o ADM não abriu o Portal, ou em que o Cliente estava inativo, não é gerado depois. Se for preciso cobrar esse mês, não há tela para lançá-lo. | Observado no código (`ClientInvoiceService.EnsureCurrentMonthAsync`) |
| G-03 | Baixo | A lista de Clientes carrega todos os Clientes com as faturas e aplica busca e filtros na memória da API. Serve para a escala do MVP; com muitos Clientes, a busca e a paginação precisam ir para o banco. | Observado no código (`ClientService.GetListAsync`) |
| G-04 | Baixo | O limite de alunos é conferido antes de gravar, sem trava. Dois cadastros ou reativações simultâneos do mesmo Cliente no limite podem passar juntos e deixar um Aluno a mais (mesma classe de problema de A-03). | Observado no código (`StudentService`) |
| G-05 | Baixo | O ADM não opera dados do estúdio (alunos, agenda, horários, mensalidades de alunos). Não existe acesso de suporte aos dados de um Cliente; o ADM só vê as contagens de Alunos ativos (decisão D-1). | Decisão aprovada |
| G-06 | Baixo | Há um único login por Cliente (decisão D-7). Funcionários do estúdio compartilham o mesmo usuário e aparecem com o mesmo autor na auditoria. | Decisão aprovada |

---

## Atividades, Profissionais e Matrículas (08/12/2026)

Situação depois da especificação `studio-activities`. As regras estão na seção 2.7 de `docs/requirements/BUSINESS-RULES.md`.

### Limitações conhecidas das Atividades

| ID | Gravidade | Problema | Origem |
|---|---|---|---|
| AT-01 | Médio | A lotação por Atividade e o limite semanal por Matrícula são conferidos antes de gravar, sem trava. Dois agendamentos simultâneos podem passar juntos: dois Alunos disputando a última vaga de um horário, ou o mesmo Aluno passando do limite semanal da Atividade. É a mesma classe de problema de A-03 e G-04. | Observado no código (`SchedulingService.CheckOccupancyAsync`, `WeeklyLimitReasonAsync`) |
| AT-02 | Baixo | O limite semanal e as vagas descontam só os agendamentos cancelados. A aula transferida (situação `Transferred`) continua contando na semana e no horário de destino, que é o comportamento esperado, mas qualquer outra situação futura além de `Cancelled` também contaria. | Observado no código (`SchedulingRepository`, `ActivityRules.WeeklyUsage`) |
| AT-03 | Baixo | A transferência não confere se a Atividade está inativa. Uma aula já marcada numa Atividade desativada pode ser transferida para outro horário da mesma Atividade. Decisão: desativar não cancela as aulas futuras, e a transferência é tratada como ajuste de uma aula que já existe. | Decisão de implementação (`SchedulingService.TransferAsync`) |
| AT-04 | Baixo | O conflito de Profissional é conferido só na grade (criação e edição de horário e troca do Responsável padrão). Os agendamentos herdam o Responsável do horário e não passam por nova conferência. O Cliente que agenda passando da lotação, ou uma aula mantida depois da remoção de um horário, não gera aviso de conflito do Profissional. | Observado no código (`ActivityRules.FindGridConflict`) |
| AT-05 | Alto | O APK instalado no tablet não conhece as Atividades. Depois do deploy da API, ele deixa de agendar (a API passa a exigir `activityId`) e não mostra a grade por Atividade. Precisa de um build novo do App. | Verificado no contrato da API |
| AT-06 | Médio | O Portal e o App continuam sem testes unitários (A-10). As telas novas de Atividades, Profissionais, Matrículas, grade por Atividade e agendamento foram conferidas só por roteiros de navegador com Playwright. | Verificado (`apps/web/package.json`, `apps/mobile/package.json` sem script de teste) |
| AT-07 | Baixo | A migração `AddActivities` remove `Students.WeeklyFrequency` e `Clients.DefaultSlotCapacity` depois de copiar os valores para o "Pilates" e as Matrículas. O `Down` recria as colunas a partir desses dados (lotação do "Pilates" e soma das Matrículas em Atividades ativas), mas apaga as tabelas de Atividades, Profissionais e Matrículas e a ligação das aulas com a Atividade e o Responsável. Os Bloqueios de uma Atividade passam a valer para o estúdio inteiro. Nenhum horário, aula, série, Bloqueio ou Aluno é apagado. O backup com `pg_dump` antes do deploy é obrigatório. | Observado no código (`20261208131927_AddActivities.cs`) |
