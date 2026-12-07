# Implementation Plan: Gestão de Clientes (ADM, Cliente, Aluno)

## Overview

A implementação começa pelo backend: domínio, separação por Cliente, migração, autenticação e regras de cobrança. Depois vem o Portal (telas do Cliente e do ADM) e, por fim, o App. Cada etapa termina com build e testes. A migração só é aplicada no Supabase depois de testada numa cópia local do banco.

Linguagens: C# (.NET 10) no backend, TypeScript (React 19 e Expo SDK 58) no Portal e no App.

## Tasks

- [x] 1. Domínio, separação por Cliente e migração
  - [x] 1.1 Criar as entidades e colunas novas
    - Criar `Client` e `ClientInvoice` com os campos e limites do design, a interface `ITenantOwned` e `UserRole.Client = 3`
    - Adicionar `ClientId`, `MustChangePassword` e `TokenVersion` em `User`, e `ClientId` em `Student`, `AvailableSlot`, `TimeBlock`, `Scheduling`, `SchedulingSeries` e `MonthlyPayment`
    - Adicionar `Client.DefaultSlotCapacity`
    - Configurar no `VittaNexoDbContext` os tamanhos, precisões, FKs e índices, incluindo o único `(ClientId, Year, Month)` de `ClientInvoices` e `(ClientId, DayOfWeek, StartTime)` de `AvailableSlots`
    - _Requirements: 1.1, 2.1, 5.1_

  - [x] 1.2 Implementar o `TenantContext` e os filtros globais
    - Criar `ITenantContext` (scoped) lendo a claim `clientId` e registrá-lo na injeção de dependências
    - Aplicar `HasQueryFilter` por `ClientId` em todas as entidades `ITenantOwned`
    - Sobrescrever `SaveChanges`/`SaveChangesAsync` para preencher o `ClientId` das entidades novas e recusar `ClientId` de outro Cliente
    - Criar nos repositórios os métodos agregados do ADM com `IgnoreQueryFilters()`, retornando só contagens de Alunos ativos por Cliente
    - _Requirements: 1.2, 1.3, 1.4, 1.5_

  - [x] 1.3 Escrever o teste de propriedade do isolamento entre Clientes
    - **Property 1: Isolamento entre Clientes**
    - Adicionar FsCheck.Xunit 3.6.0 ao `VittaNexo.Tests` e usar `MaxTest = 200`
    - Gerar vários Clientes com Alunos, horários, bloqueios, agendamentos e mensalidades no EF Core InMemory
    - Conferir listas, busca por id e `CountActiveInWindowAsync` para um Cliente X do token, e que acrescentar dados de outros Clientes não muda os resultados de X
    - **Validates: Requirements 1.2, 1.3, 1.4, 1.5**

  - [x] 1.4 Criar a migração `AddClients` com a transferência dos dados atuais
    - Gerar a migração e acrescentar o SQL dos passos 3 a 5 do design: criar o Studio Demo com Id fixo quando houver dados, copiar a lotação padrão, preencher os `ClientId` (inclusive `Users.ClientId` dos alunos), tornar as colunas obrigatórias e remover a chave antiga de `SettingParameters`
    - Garantir que o `Down` desfaz as alterações de esquema
    - _Requirements: 15.1, 15.2, 15.3, 15.5, 1.1_

  - [x] 1.5 Atualizar o seed de demonstração
    - Garantir o Studio Demo, o `clientedemo` (perfil `Client`, senha `senhacliente`, sem troca obrigatória), o vínculo do `usuarioteste` e a fatura do mês atual
    - Manter o `usuarioadm` com perfil `Admin`
    - _Requirements: 15.3, 15.4_

  - [x] 1.6 Testar a migração numa cópia local do banco
    - Fazer `pg_dump` do Supabase, guardar o arquivo como backup fora do repositório e restaurar no Postgres local
    - Aplicar a migração na cópia e conferir com consultas o Studio Demo, os `ClientId` preenchidos, a lotação copiada, o `usuarioadm` como `Admin` e `MustChangePassword = false` nos usuários antigos
    - Aplicar também num banco vazio e subir a API com o seed
    - _Requirements: 15.1, 15.2, 15.3, 15.4, 15.5_

- [x] 2. Autenticação, senha provisória e troca obrigatória
  - [x] 2.1 Implementar o `PasswordService` e ajustar o `AuthService`
    - Criar `ValidateTemporary`, `ValidateNew`, `SetTemporary` (hash, `MustChangePassword = true`, `TokenVersion + 1`) e `Change` (confere a atual, hash, `MustChangePassword = false`, `TokenVersion + 1`)
    - Incluir as claims `clientId`, `tv` e `mcp` no token e os campos `mustChangePassword` e `clientId` na resposta de login
    - Fazer o login retornar o motivo da recusa e o `AuthController` responder 403 com as mensagens de Cliente inativo e de Aluno de Cliente inativo
    - _Requirements: 3.2, 3.3, 12.1_

  - [x] 2.2 Implementar o `AccountStatusMiddleware`
    - Registrar entre `UseAuthentication` e `UseAuthorization`
    - Responder 401 `SESSAO_INVALIDA` quando `tv` difere do banco, 403 `CLIENTE_INATIVO` quando o Cliente do usuário está inativo e 403 `TROCA_DE_SENHA_OBRIGATORIA` fora de `POST /api/auth/change-password`
    - _Requirements: 3.4, 10.3, 11.3, 12.2_

  - [x] 2.3 Criar o endpoint de troca de senha
    - `POST /api/auth/change-password` com `{ currentPassword, newPassword }`, retornando um `LoginResponse` novo
    - Responder 400 com as mensagens de senha atual incorreta, tamanho e senha igual à atual
    - Registrar a troca no log de auditoria, sem senha e sem hash
    - _Requirements: 12.3, 12.4, 12.5, 12.6, 13.3, 16.3_

  - [x] 2.4 Escrever os testes de exemplo das regras de senha
    - Limites 5/6/100/101 da senha provisória e 7/8/100/101 da senha nova, senha atual errada, senha igual à atual e incremento de `TokenVersion`
    - Conferir que o conteúdo da auditoria não contém a senha nem o hash
    - _Requirements: 9.3, 12.3, 12.4, 12.5, 12.6, 16.3_

  - [x] 2.5 Escrever os testes de integração do login e do middleware
    - Adicionar `Microsoft.AspNetCore.Mvc.Testing` e montar a `WebApplicationFactory` com InMemory
    - Cobrir login com Cliente inativo e Aluno de Cliente inativo, token antigo recusado depois da redefinição, bloqueio de rotas durante a troca obrigatória e o fluxo completo de troca
    - _Requirements: 3.2, 3.3, 3.4, 10.3, 11.3, 12.1, 12.2, 12.3_

- [x] 3. Operações do estúdio no perfil Cliente
  - [x] 3.1 Trocar o perfil exigido nas rotas e serviços do estúdio
    - Trocar `Roles = "Admin"` por `"Client"` e `"Admin,Student"` por `"Client,Student"` em `Students`, `Schedulings`, `AvailableSlots`, `TimeBlocks` e `Payments`
    - Trocar `"Admin"` por `"Client"` nas regras de exceção de `SchedulingService` e `AvailableSlotService`
    - Ler a lotação padrão de `Client.DefaultSlotCapacity` em `SlotCapacity` e no endpoint de lotação padrão
    - Atualizar os testes atuais que usam o perfil `Admin`
    - _Requirements: 1.5, 1.6, 1.7_

  - [x] 3.2 Aplicar limite de alunos, senha provisória e redefinição no `StudentService`
    - Recusar cadastro e reativação quando Alunos_Ativos ≥ Limite_de_Alunos, com a mensagem do requisito
    - Validar a senha provisória e marcar a troca obrigatória no cadastro
    - Criar `ResetPasswordAsync` e `PUT /api/students/{id}/password`, com auditoria
    - Criar `GET /api/client/me` com situação financeira, faturas em aberto e atrasadas, Alunos_Ativos e limite, sem expor esses dados aos Alunos
    - _Requirements: 4.1, 4.2, 6.1, 6.4, 6.5, 9.1, 9.2, 9.3, 10.1, 10.2, 16.3_

  - [x] 3.3 Escrever o teste de propriedade do limite de alunos
    - **Property 2: O Cliente nunca passa do limite de alunos**
    - Gerar limite, situação inicial e sequências de cadastrar, desativar e reativar
    - **Validates: Requirements 4.1, 4.2**

  - [x] 3.4 Escrever os testes de integração dos perfis por rota
    - ADM recebe 403 nas rotas do estúdio, Cliente recebe 403 nas rotas `/api/admin`, Aluno não acessa nenhuma das duas
    - _Requirements: 1.6, 1.7, 1.8_

- [x] 4. Clientes, mensalidade da plataforma e painel do ADM
  - [x] 4.1 Implementar o `BillingRules`
    - Funções puras `DueDate`, `InvoiceStatus`, `ClientSituation` e `DaysOverdue`, com a Data_Atual em America/Sao_Paulo pelo `TimeProvider`
    - _Requirements: 5.3, 5.4, 5.9_

  - [x] 4.2 Escrever o teste de propriedade da situação da mensalidade
    - **Property 4: Situação da mensalidade igual ao modelo de referência**
    - **Validates: Requirements 5.4**

  - [x] 4.3 Escrever o teste de propriedade da situação financeira
    - **Property 6: Situação financeira igual ao modelo de referência**
    - **Validates: Requirements 5.9**

  - [x] 4.4 Implementar o `ClientInvoiceService` e os endpoints de faturas
    - `EnsureMonthAsync` idempotente, só para Clientes ativos, tratando a violação do índice único como fatura já existente
    - `POST /api/admin/invoices/ensure-current-month`, `POST /api/admin/invoices/{id}/payment` e `DELETE /api/admin/invoices/{id}/payment`, com validação de valor e data e auditoria
    - _Requirements: 3.6, 5.1, 5.2, 5.3, 5.5, 5.6, 5.7, 5.8, 16.2_

  - [x] 4.5 Escrever o teste de propriedade da geração de mensalidades
    - **Property 3: Geração de mensalidades idempotente e completa**
    - **Validates: Requirements 3.6, 5.1, 5.2, 5.3**

  - [x] 4.6 Escrever o teste de propriedade de desfazer pagamento
    - **Property 5: Desfazer pagamento volta ao estado anterior**
    - **Validates: Requirements 5.8**

  - [x] 4.7 Implementar o `DashboardCalculator` e o endpoint do painel
    - Função pura que monta `AdminDashboardDto` com todos os meses do período, totais, situações, uso ordenado e atrasados ordenados por dias
    - `AdminDashboardService` e `GET /api/admin/dashboard?months=6|12`, recusando outros valores com 400
    - _Requirements: 7.1, 7.5, 7.6, 7.8, 7.9_

  - [x] 4.8 Escrever o teste de propriedade do painel do ADM
    - **Property 7: Painel do ADM igual às somas de referência**
    - **Validates: Requirements 7.5, 7.6, 7.8, 7.9**

  - [x] 4.9 Implementar o `ClientService` e o `AdminClientsController`
    - Cadastro com Usuário `Client`, troca obrigatória e geração da fatura do mês; edição sem mexer no Usuário; valores novos do plano só nas faturas futuras
    - Validação de campos obrigatórios, intervalos e nome de usuário único
    - Desativar, reativar e redefinir senha; reduzir o limite abaixo dos alunos ativos sem desativar alunos
    - Lista com busca e filtros no servidor e detalhe com faturas
    - Auditoria de cadastro, edição, desativação, reativação e redefinição
    - _Requirements: 2.1, 2.2, 2.3, 2.4, 2.5, 2.6, 2.7, 2.8, 3.1, 3.5, 4.3, 8.2, 8.3, 11.1, 11.2, 16.1, 16.3_

  - [x] 4.10 Escrever os testes de exemplo do `ClientService`
    - Campos faltantes e fora do intervalo com `[Theory]`, usuário duplicado, edição sem troca de senha, plano novo só nas faturas futuras, limite reduzido mantendo alunos e entradas de auditoria
    - _Requirements: 2.3, 2.4, 2.5, 2.6, 2.8, 4.3, 16.1_

- [x] 5. Checkpoint — backend
  - Compilar a solução sem avisos, rodar todos os testes e subir a API no Postgres local com o seed. Entrar com `usuarioadm`, `clientedemo` e `usuarioteste` e conferir os principais endpoints novos. Se surgir dúvida sobre alguma regra, perguntar ao usuário antes de seguir.

- [x] 6. Portal — base por perfil e telas do Cliente
  - [x] 6.1 Ajustar a sessão e as rotas por perfil
    - `AuthContext` com perfis `Admin`, `Client` e `Student`, `mustChangePassword`, `clientId` e `updateSession`
    - `RoleRoute` no lugar do `AdminRoute`, rotas do ADM em `/admin`, do Cliente em `/students` e `/slots`, e `/change-password` obrigatória durante a troca
    - Menus do `Layout` por perfil e interceptador tratando `CLIENTE_INATIVO` e `TROCA_DE_SENHA_OBRIGATORIA`
    - _Requirements: 12.7, 14.1, 14.2, 14.3, 14.6_

  - [x] 6.2 Criar a troca de senha no Portal
    - `ChangePasswordForm` com senha atual, nova e confirmação, validação local e mensagens da API
    - Página `/change-password` com botão Sair e ida para a tela inicial do perfil ao concluir
    - Modal "Alterar senha" no Perfil usando o mesmo formulário
    - _Requirements: 12.7, 12.9, 12.11, 12.13, 13.1_

  - [x] 6.3 Ajustar as telas do Cliente
    - `ClientBillingBanner` no `Layout` quando a situação é `Atrasado`
    - Tela de Alunos com "N de M alunos", botão Novo aluno desativado no limite, campo "Senha provisória" com explicação e ação "Redefinir senha" com o nome do aluno e mensagem de conclusão
    - Trocar `'Admin'` por `'Client'` nas telas e no Perfil
    - _Requirements: 4.5, 4.6, 6.2, 9.4, 10.4, 10.5_

  - [x] 6.4 Atualizar as credenciais de demonstração na tela de login
    - Listar ADM, Cliente e Aluno de demonstração
    - _Requirements: 15.4_

- [x] 7. Portal — telas do ADM
  - [x] 7.1 Criar o Painel do ADM
    - Instalar Recharts 3.11
    - Cartões de indicadores, gráfico de receita com seletor de 6 ou 12 meses sem recarregar a página, rosca de situações, lista de uso e tabela de atrasados com link para o detalhe
    - Chamar `ensure-current-month` ao abrir as telas do ADM
    - Rótulos acessíveis e tabela equivalente para leitores de tela
    - _Requirements: 5.2, 7.1, 7.2, 7.3, 7.4, 7.5, 7.6, 7.7_

  - [x] 7.2 Criar a lista de Clientes com cadastro e edição
    - `lib/clients.ts` com busca sem diferenciar maiúsculas e filtros de situação e de ativo
    - Tabela no desktop e lista no celular com as colunas do requisito
    - Modal de novo Cliente e edição, com aviso e segundo clique ao reduzir o limite abaixo dos alunos ativos
    - _Requirements: 2.1, 2.3, 2.4, 2.5, 4.4, 8.1, 8.2, 8.3_

  - [x] 7.3 Criar o detalhe do Cliente
    - Dados, usuário, uso, situação e histórico de faturas do mais recente para o mais antigo
    - Ações de editar, desativar ou reativar com confirmação, redefinir senha, registrar pagamento com o valor da fatura preenchido e desfazer pagamento com confirmação
    - _Requirements: 3.1, 3.5, 5.5, 5.8, 8.4, 8.5, 8.6, 8.7, 11.1_

  - [x] 7.4 Testar o Portal no navegador
    - Roteiros Playwright com Edge para menus e redirecionamentos por perfil, Painel com troca de período, busca e filtros, cadastro, edição com aviso de limite, pagamento e desfazer, desativação com confirmação e login recusado do Cliente inativo
    - Cobrir também o limite de alunos, a redefinição de senha do aluno, a troca obrigatória com confirmação e Sair, e o aviso de atraso
    - Capturas em 390, 768 e 1440 px, sem erros no console
    - _Requirements: 3.2, 4.4, 4.5, 4.6, 6.2, 7.1, 7.2, 7.3, 7.4, 7.5, 7.6, 7.7, 8.1, 8.2, 8.3, 8.4, 8.5, 8.6, 8.7, 9.4, 10.4, 10.5, 12.7, 12.9, 12.11, 12.13, 13.1, 14.1, 14.2, 14.3, 14.6_

- [x] 8. App — perfis, troca de senha e aviso
  - [x] 8.1 Ajustar a sessão e a navegação do App
    - `AuthContext` com os perfis novos e recusa do ADM com a mensagem "O ADM usa o portal do VittaNexo"
    - Três grupos com `Stack.Protected`: sem sessão, troca obrigatória e sessão normal
    - Tela de criação de senha com confirmação, botão Sair e ida para o Início ao concluir
    - Interceptador tratando `CLIENTE_INATIVO` e `TROCA_DE_SENHA_OBRIGATORIA`
    - _Requirements: 12.8, 12.10, 12.12, 12.14, 14.5_

  - [x] 8.2 Ajustar as telas do Cliente no App
    - Trocar `isAdmin` por `isClient` nas abas, na agenda e no perfil, mantendo a aba Horários para o Cliente
    - `ClientBillingBanner` no Início do Cliente
    - "Alterar senha" no Perfil abrindo a folha com o formulário de troca
    - Atualizar as credenciais de demonstração do login
    - _Requirements: 6.3, 13.2, 14.4, 15.4_

  - [x] 8.3 Testar o App no Expo web
    - Roteiros Playwright para as abas do Cliente e do Aluno, ADM recusado, troca obrigatória com confirmação e Sair, aviso de atraso e troca voluntária de senha
    - _Requirements: 6.3, 12.8, 12.10, 12.12, 12.14, 13.2, 14.4, 14.5_

- [x] 9. Atualizar a documentação
  - Registrar em `docs/requirements/BUSINESS-RULES.md` as regras aprovadas D-1 a D-8
  - Em `docs/quality/KNOWN-ISSUES.md`, remover o item do "Alterar senha" sem função e anotar que o token do Portal continua em `localStorage`
  - Anotar no topo da especificação `integrated-authentication` que os Requisitos 1, 13 e 14 foram substituídos por esta especificação
  - _Requirements: 13.1, 13.2_

- [x] 10. Checkpoint final
  - Rodar build, lint e typecheck do Portal e do App, todos os testes do backend e os roteiros de navegador. Confirmar com o usuário antes de aplicar a migração no Supabase e antes do commit e do push.

## Notes

- Tarefas marcadas com `*` são opcionais (testes) e podem ser puladas para um MVP mais rápido.
- Cada teste de propriedade corresponde a uma propriedade do design e roda com no mínimo 100 iterações (`MaxTest = 200`).
- A migração mexe em dados reais do Supabase. O backup por `pg_dump` (tarefa 1.6) vem antes de qualquer aplicação em produção.
- A gestão de Alunos e a redefinição de senha de Aluno ficam só no Portal, como a gestão de Alunos de hoje.

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1.1"] },
    { "id": 1, "tasks": ["1.2", "4.1"] },
    { "id": 2, "tasks": ["1.3", "1.4", "2.1", "4.2", "4.3"] },
    { "id": 3, "tasks": ["1.5", "1.6", "2.2", "3.1"] },
    { "id": 4, "tasks": ["2.3", "3.2", "4.4", "4.7"] },
    { "id": 5, "tasks": ["2.4", "2.5", "3.3", "3.4", "4.5", "4.6", "4.8", "4.9"] },
    { "id": 6, "tasks": ["4.10"] },
    { "id": 7, "tasks": ["5"] },
    { "id": 8, "tasks": ["6.1", "8.1"] },
    { "id": 9, "tasks": ["6.2", "6.3", "6.4", "7.1", "8.2"] },
    { "id": 10, "tasks": ["7.2"] },
    { "id": 11, "tasks": ["7.3"] },
    { "id": 12, "tasks": ["7.4", "8.3", "9"] },
    { "id": 13, "tasks": ["10"] }
  ]
}
```
