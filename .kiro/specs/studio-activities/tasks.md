# Implementation Plan: Atividades, Profissionais e Matrículas

## Overview

A ordem é: domínio e migração, regras puras com as propriedades, serviços e endpoints, checkpoint do backend, Portal, App e, por fim, publicação. A migração só vai para o Supabase depois de testada numa cópia local feita com um `pg_dump` novo.

Linguagens: C# (.NET 10) no backend e TypeScript (React 19 e Expo SDK 58) no Portal e no App.

## Tasks

- [x] 1. Domínio e migração
  - [x] 1.1 Criar as entidades e colunas novas
    - Criar `Activity`, `Professional` e `StudentActivity` (todas `ITenantOwned`) com os campos e limites do design
    - Adicionar `ActivityId` e `ProfessionalId` em `AvailableSlot` e `Scheduling`, `ActivityId` em `SchedulingSeries` e `ActivityId` opcional em `TimeBlock`
    - Remover `Student.WeeklyFrequency` e `Client.DefaultSlotCapacity` do modelo
    - Configurar no `VittaNexoDbContext` os tamanhos, check constraints, FKs Restrict e índices do design, com o filtro global nas entidades novas
    - _Requirements: 1.1, 2.1, 3.1, 4.1, 6.1, 10.1_

  - [x] 1.2 Criar a migração `AddActivities` com a transferência dos dados
    - Gerar a migração e reordenar os passos 1 a 6 do design: "Pilates" por Cliente com a lotação padrão atual, preenchimento de `ActivityId`, Matrículas a partir da frequência atual, colunas obrigatórias, índices e remoção das colunas antigas
    - Fazer o `Down` recriar as colunas removidas com os valores do "Pilates" e das Matrículas
    - Conferir que `has-pending-model-changes` não aponta mudanças
    - _Requirements: 12.1, 12.2, 12.3, 12.4, 12.5_

  - [x] 1.3 Atualizar o seed e testar a migração numa cópia local
    - No `DemoDataSeeder`, garantir o "Pilates" do Studio Demo e a Matrícula do `usuarioteste` com 2 aulas por semana
    - Fazer um `pg_dump` novo do Supabase (somente leitura) e guardar fora do repositório, restaurar num banco local descartável, aplicar a migração e comparar as contagens antes e depois
    - Aplicar também num banco vazio e subir a API com o seed, só em banco local
    - _Requirements: 12.1, 12.2, 12.3, 12.4, 12.5, 12.6_

- [x] 2. Regras puras e propriedades
  - [x] 2.1 Implementar `ActivityRules`
    - `EffectiveCapacity`, `EffectiveProfessional`, `FindGridConflict` (mesma Atividade ou mesmo Responsável efetivo, ignorando o próprio Horário na edição), `IsBlocked` (Bloqueio global ou da Atividade), `AffectedFutureBookings` e `WeeklyUsage`
    - _Requirements: 4.4, 4.5, 4.6, 4.7, 4.8, 4.9, 5.1, 5.2, 5.3, 6.4, 7.5_

  - [x] 2.2 Escrever o teste de propriedade da grade
    - **Property 1: Grade sem sobreposição na mesma Atividade nem Profissional em dois lugares**
    - Gerar Atividades e sequências de criar, editar e trocar Responsável próprio ou padrão, comparando com um modelo de referência independente
    - **Validates: Requirements 4.5, 4.6, 4.7, 4.8, 4.9**

  - [x] 2.3 Escrever o teste de propriedade do escopo dos Bloqueios
    - **Property 4: Escopo dos Bloqueios**
    - **Validates: Requirements 6.1, 6.2, 6.4**

- [x] 3. Serviços e endpoints
  - [x] 3.1 Implementar Profissionais
    - `ProfessionalService` e `ProfessionalsController` (`/api/professionals`, perfil Client) com cadastro, edição, ativação e desativação, nome único normalizado, e-mail válido, recusa de desativação listando os vínculos e auditoria
    - _Requirements: 2.1, 2.2, 2.3, 2.4, 2.5, 2.6, 2.7, 2.8, 10.3, 13.1_

  - [x] 3.2 Implementar Atividades
    - `ActivityService` e `ActivitiesController` (`/api/activities`, perfil Client) com lista e contagens, cadastro, edição, ativação e desativação, validações e auditoria
    - Na troca do Responsável padrão: validar a grade com `FindGridConflict`, atualizar as Aulas_Futuras dos Horários sem Responsável próprio, auditar a quantidade e expor a prévia
    - `GET /api/activities/mine` para o Aluno, com as aulas usadas e restantes na Semana
    - _Requirements: 1.1, 1.2, 1.3, 1.4, 1.5, 1.6, 1.7, 1.8, 1.10, 1.11, 4.9, 5.2, 5.3, 7.1, 10.3, 10.4, 13.1, 13.3_

  - [x] 3.3 Implementar as Matrículas no `StudentService`
    - `Enrollments` nos requests de cadastro e edição, com substituição da lista, validação de frequência, duplicadas e Atividade ativa, e as existentes em Atividades inativas mantidas
    - `StudentDto.Enrollments` com uso na Semana e os totais antigos calculados pela soma
    - Auditoria das Matrículas anteriores e novas
    - _Requirements: 3.1, 3.2, 3.3, 3.4, 3.5, 3.6, 3.7, 13.2_

  - [x] 3.4 Adaptar a grade, o dia e os Bloqueios
    - `AvailableSlotService`: grade por Atividade, `activityId` e `professionalId` na criação e edição, validação com `FindGridConflict`, atualização das Aulas_Futuras na troca do Responsável próprio, prévia da troca e remoção do endpoint de lotação padrão do Cliente
    - `GetDayAsync` por Atividade, com ocupação só da Atividade e `IsBlocked` com o escopo da Atividade
    - `CountActiveInWindowAsync` com `activityId`
    - `TimeBlocksController` com `activityId` opcional validado no Cliente
    - _Requirements: 1.9, 4.1, 4.4, 4.5, 4.6, 4.7, 4.8, 4.10, 4.14, 5.1, 5.3, 6.1, 6.2, 6.3, 6.4, 7.2, 7.3, 13.3_

  - [x] 3.5 Adaptar o `SchedulingService`
    - `activityId` na criação e na recorrência, com as validações na ordem do design, Matrícula e limite semanal por Matrícula só para o Aluno e sobreposição do Aluno em qualquer Atividade
    - Gravar `ActivityId` e `ProfessionalId` na reserva; na transferência, manter a Atividade e gravar o Responsável do novo Horário
    - `SchedulingDto` com `activityId`, `activityName`, `professionalId` e `professionalName`; filtros `activityId` e `professionalId` na agenda geral
    - Ajustar os testes existentes de agendamento, grade e aluno
    - _Requirements: 1.9, 7.4, 7.5, 7.6, 7.7, 7.8, 7.9, 8.1, 8.2, 8.3, 8.4, 9.1, 9.4_

  - [x] 3.6 Escrever o teste de propriedade das vagas por Atividade
    - **Property 2: Lotação e vagas contadas só dentro da Atividade**
    - **Validates: Requirements 4.4, 7.2, 7.3**

  - [x] 3.7 Escrever o teste de propriedade do limite semanal por Matrícula
    - **Property 3: Limite semanal por Matrícula**
    - **Validates: Requirements 7.4, 7.5**

  - [x] 3.8 Escrever o teste de propriedade da troca de Responsável
    - **Property 5: Troca de Responsável altera exatamente as Aulas_Futuras do Horário**
    - **Validates: Requirements 5.1, 5.2, 5.3**

  - [x] 3.9 Escrever os testes de exemplo dos serviços novos
    - Limites e mensagens de Atividade, Profissional e Matrícula com `[Theory]`, desativação recusada com vínculos, Atividade inativa recusando reservas e Horários, dispensas do Cliente, recorrência e transferência, campos novos dos DTOs e entradas de auditoria
    - _Requirements: 1.2, 1.3, 1.4, 1.5, 1.6, 1.8, 1.9, 2.2, 2.3, 2.4, 2.5, 3.2, 3.3, 3.4, 3.5, 3.7, 7.6, 7.7, 7.8, 7.9, 8.1, 8.2, 8.3, 8.4, 9.1, 13.1, 13.2, 13.3_

  - [x] 3.10 Escrever os testes de integração de perfis e isolamento
    - Estender o `RoleAccessTests` com as rotas novas e confirmar que não existe rota de exclusão de Atividade ou Profissional
    - Estender o teste de isolamento entre Clientes com Atividades, Profissionais e Matrículas
    - _Requirements: 1.11, 2.8, 10.1, 10.2, 10.3, 10.4, 10.5_

- [x] 4. Checkpoint — backend
  - Compilar sem avisos e rodar todos os testes. Subir a API num banco local (cópia migrada) com o seed e testar os endpoints novos com `clientedemo` e `usuarioteste`. Perguntar ao usuário se surgir dúvida sobre alguma regra.

- [x] 5. Portal
  - [x] 5.1 Criar as telas de Atividades e Profissionais
    - Itens Atividades e Profissionais no menu do Cliente
    - Atividades: lista com as colunas do requisito, modal de cadastro e edição com Responsável padrão, prévia e confirmação da troca, e desativação com `ConfirmDialog`
    - Profissionais: lista com as Atividades em que é Responsável, modal de cadastro e edição, e desativação mostrando a recusa com os vínculos
    - _Requirements: 1.1, 1.8, 2.1, 2.5, 5.4, 11.1, 11.2, 11.3, 11.4_

  - [x] 5.2 Adicionar as Matrículas na tela de Alunos
    - Seção "Atividades" no formulário, com a frequência de cada Atividade ativa e as Matrículas em Atividades inativas só para leitura e remoção
    - Coluna de Atividades na lista no lugar da frequência única
    - _Requirements: 3.1, 3.5, 3.6, 3.8_

  - [x] 5.3 Adaptar a grade de Horários
    - Seletor de Atividade na URL, sugestão de fim pela duração padrão, campo Responsável, lotação, Responsável e aulas em cada linha, aviso com segundo clique na troca de Responsável, aviso sem Atividade ativa e escolha de Atividade nos Bloqueios
    - Remover "Lotação padrão dos horários" do detalhe do Cliente no Portal do ADM
    - _Requirements: 4.2, 4.11, 4.13, 5.4, 6.1, 6.2, 11.5_

  - [x] 5.4 Adaptar o agendamento e a agenda
    - Modal do Aluno com a Atividade antes do dia e do horário, Responsável em cada horário e mensagem sem Matrícula
    - Atividade e Responsável em cada aula, filtros de Atividade e Profissional na agenda geral e cartões por Matrícula no Início do Aluno
    - _Requirements: 7.10, 7.12, 9.2, 9.4, 9.5_

  - [x] 5.5 Testar o Portal no navegador
    - Roteiro Playwright com Edge, reexecutável com dados próprios, cobrindo os cadastros, as Matrículas, a grade por Atividade com conflito de Responsável e aviso de troca, o Bloqueio de uma Atividade, o agendamento do Aluno com limite por Atividade e sem Matrícula, e a agenda com Atividade, Responsável e filtros
    - Capturas em 390, 768 e 1440 px, sem erros no console
    - _Requirements: 3.8, 4.2, 4.11, 4.13, 5.4, 7.10, 7.12, 9.2, 9.4, 9.5, 11.1, 11.2, 11.3, 11.4, 11.5_

- [x] 6. App
  - [x] 6.1 Adaptar Horários, agendamento, agenda e Início
    - Chips de Atividade na grade do Cliente, sugestão de fim pela duração padrão, campo Responsável e aviso de troca
    - Folha de agendamento com a Atividade primeiro e mensagem sem Matrícula
    - Atividade e Responsável na agenda e cartões por Matrícula no Início do Aluno
    - _Requirements: 4.3, 4.12, 7.11, 7.13, 9.3, 9.6, 11.6_

  - [x] 6.2 Testar o App no Expo web
    - Roteiro Playwright para a grade por Atividade do Cliente, o agendamento do Aluno com a Atividade primeiro, a mensagem sem Matrícula e a agenda com Atividade e Responsável
    - Rodar `expo-doctor` e conferir os bundles de iOS e Android
    - _Requirements: 4.3, 4.12, 7.11, 7.13, 9.3, 9.6_

- [x] 7. Documentação
  - Registrar as regras E-1 a E-6 em `docs/requirements/BUSINESS-RULES.md`, atualizar `docs/quality/KNOWN-ISSUES.md` e a documentação da API
  - _Requirements: 12.1_

- [x] 8. Checkpoint final
  - Rodar build, lint e typecheck do Portal e do App, todos os testes do backend e os roteiros de navegador. Confirmar com o usuário antes de aplicar a migração no Supabase, do commit, do push e de um novo APK.

## Notes

- Tarefas marcadas com `*` são opcionais (testes) e podem ser puladas para um MVP mais rápido.
- Cada teste de propriedade corresponde a uma propriedade do design e roda com no mínimo 100 iterações (`MaxTest = 200`).
- A migração remove `Students.WeeklyFrequency` e `Clients.DefaultSlotCapacity` depois de copiar os valores. O backup com `pg_dump` vem antes da aplicação em produção.
- O APK atual do tablet não conhece as Atividades. Depois do deploy, ele precisa de um build novo.

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1.1"] },
    { "id": 1, "tasks": ["1.2", "2.1"] },
    { "id": 2, "tasks": ["1.3", "2.2", "2.3", "3.1"] },
    { "id": 3, "tasks": ["3.2", "3.3"] },
    { "id": 4, "tasks": ["3.4"] },
    { "id": 5, "tasks": ["3.5"] },
    { "id": 6, "tasks": ["3.6", "3.7", "3.8", "3.9", "3.10"] },
    { "id": 7, "tasks": ["4"] },
    { "id": 8, "tasks": ["5.1", "5.2", "6.1"] },
    { "id": 9, "tasks": ["5.3"] },
    { "id": 10, "tasks": ["5.4"] },
    { "id": 11, "tasks": ["5.5", "6.2", "7"] },
    { "id": 12, "tasks": ["8"] }
  ]
}
```
