# VittaNexo MVP: Escopo Funcional Consolidado

**Fase:** Requisitos (aguardando aprovação do usuário)
**Documentos relacionados:** `.kiro/specs/vittanexo-mvp/requirements.md`, `docs/requirements/BUSINESS-RULES.md`, `docs/requirements/USER-JOURNEYS.md`

## 1. Objetivo do MVP

O VittaNexo é um sistema de gestão de alunos, agendamentos de aulas e mensalidades. O MVP deve ser funcional o bastante para ser validado por uma pessoa que conhece a operação do negócio.

O produto é desenvolvido do zero, com identidade visual própria. Não há aplicativo anterior a reproduzir. A identidade visual está em `Identidade Visual/VittaNexo-brand-kit` e serve apenas de referência: esta fase não define design visual, arquitetura técnica nem stack.

## 2. Convenções

| Marca | Significado |
|---|---|
| **OBRIGATÓRIO** | Decisão já aprovada (PROMPT 01 e contexto do roadmap). Faz parte do MVP. |
| **DERIVADO** (`RD-nn`) | Consequência necessária de uma decisão aprovada. Precisa de confirmação. |
| **PENDENTE** (`PEND-nn`) | Regra de negócio ainda não definida. Há perguntas em `BUSINESS-RULES.md`. |
| **SUGESTÃO** (`SUG-nn`) | Ideia opcional não solicitada. Fora do escopo até aprovação. |

## 3. Perfis

| Perfil | O que faz no MVP |
|---|---|
| **Aluno** | Consulta e opera a própria agenda (agendar, cancelar, transferir, recorrência), consulta a própria mensalidade, o histórico de pagamentos e a frequência semanal contratada. |
| **Administrador** | Opera a agenda de todos os Alunos, cadastra e edita Alunos, define frequência semanal, vencimento e valor, registra pagamentos e consulta o histórico financeiro e os Alunos com pagamento pendente. |

Credenciais iniciais (exclusivas de desenvolvimento e demonstração):

| Perfil | Usuário | Senha |
|---|---|---|
| Aluno | `usuarioteste` | `senhateste` |
| Administrador | `usuarioadm` | `senhaadm` |

## 4. Escopo funcional OBRIGATÓRIO

A coluna "Req." aponta o requisito correspondente em `requirements.md`. A coluna "Em aberto" lista as pendências que alteram o detalhe da funcionalidade, sem remover a funcionalidade do escopo.

### 4.1 Identidade (Identity)

| ID | Funcionalidade | Perfil | Req. | Em aberto |
|---|---|---|---|---|
| RF-01 | Login por usuário e senha | Ambos | 1 | PEND-12 |
| RF-02 | Contas iniciais disponíveis apenas em desenvolvimento e demonstração | Ambos | 1 | PEND-30 |
| RF-03 | Autorização por perfil e isolamento de dados do Aluno | Ambos | 2 | RD-08 |
| RF-04 | Criação de contas de Aluno somente pelo Administrador (sem cadastro público) | Administrador | 1, 13 | PEND-12 |

### 4.2 Alunos (Students)

| ID | Funcionalidade | Perfil | Req. | Em aberto |
|---|---|---|---|---|
| RF-05 | Cadastrar e editar Alunos | Administrador | 13 | PEND-11, PEND-14 |
| RF-06 | Listar Alunos (Gestão de alunos) | Administrador | 13 | PEND-14 |
| RF-07 | Definir frequência semanal por Aluno | Administrador | 14 | PEND-13 |
| RF-08 | Definir vencimento mensal por Aluno (padrão: dia 10) | Administrador | 14 | PEND-17, PEND-18 |
| RF-09 | Definir valor da mensalidade por Aluno | Administrador | 14 | PEND-18, PEND-21 |
| RF-10 | Consultar a própria frequência semanal contratada | Aluno | 19 | |

### 4.3 Agendamento (Scheduling)

| ID | Funcionalidade | Perfil | Req. | Em aberto |
|---|---|---|---|---|
| RF-11 | Minha agenda (somente agendamentos do próprio Aluno) | Aluno | 3 | PEND-10 |
| RF-12 | Agenda geral unificada de todos os Alunos | Administrador | 4 | PEND-10 |
| RF-13 | Agendar aula única (Aluno para si; Administrador para qualquer Aluno) | Ambos | 5 | PEND-01, PEND-04 |
| RF-14 | Impedir conflito e horário bloqueado | Ambos | 6 | PEND-02, PEND-03, PEND-06 |
| RF-15 | Impedir que o Aluno ultrapasse a frequência semanal; Administrador sem limite semanal | Ambos | 7 | PEND-05, PEND-06 |
| RF-16 | Cancelar agendamento | Ambos | 8 | PEND-04, PEND-05 |
| RF-17 | Transferir agendamento | Ambos | 9 | PEND-04, PEND-05, PEND-07 |
| RF-18 | Criar agendamento recorrente semanal de 1 a 12 meses, com verificação individual de cada ocorrência | Ambos | 10 | PEND-08, PEND-09 |
| RF-19 | Informar datas não criadas na recorrência e seus motivos | Ambos | 11 | PEND-09 |
| RF-20 | Cancelar uma ocorrência individual sem cancelar a série | Ambos | 12 | PEND-05 |

### 4.4 Financeiro (Payments)

| ID | Funcionalidade | Perfil | Req. | Em aberto |
|---|---|---|---|---|
| RF-21 | Registro financeiro mensal por Aluno (um registro por mês) | Sistema | 15 | PEND-16, PEND-17 |
| RF-22 | Registrar pagamento manualmente | Administrador | 16 | PEND-19, PEND-20 |
| RF-23 | Identificar automaticamente pagamentos atrasados e definir "Acesso com pendência" | Sistema | 17 | PEND-22 |
| RF-24 | Restringir agendar, cancelar e transferir durante a pendência; liberar automaticamente após pagamento | Aluno | 18 | PEND-22, PEND-24 |
| RF-25 | Minha mensalidade e Histórico financeiro | Aluno | 19 | PEND-16 |
| RF-26 | Financeiro, Histórico de pagamentos e lista de Alunos com pagamentos pendentes | Administrador | 20 | PEND-19, PEND-23 |

### 4.5 Auditoria (Audit)

| ID | Funcionalidade | Perfil | Req. | Em aberto |
|---|---|---|---|---|
| RF-27 | Registrar operações relevantes (autor, perfil, data e hora, tipo e registro afetado) | Sistema | 24 | PEND-27, RD-10 |

### 4.6 Configurações (Settings)

| ID | Funcionalidade | Perfil | Req. | Em aberto |
|---|---|---|---|---|
| RF-28 | Limite máximo de recorrência mantido como parâmetro (valor inicial: 12 meses) | Sistema | 23 | PEND-26 |
| RF-29 | Área Configurações do Administrador | Administrador | 23 | PEND-26, PEND-03 |

### 4.7 Telas

| ID | Funcionalidade | Perfil | Req. | Em aberto |
|---|---|---|---|---|
| RF-30 | Telas do Aluno (ver 5.1) | Aluno | 21 | PEND-28 |
| RF-31 | Telas do Administrador (ver 5.2) | Administrador | 22 | PEND-25, PEND-28 |

### 4.8 Regras transversais

| ID | Funcionalidade | Req. | Em aberto |
|---|---|---|---|
| RF-32 | Nenhuma exclusão física de agendamentos, mensalidades ou pagamentos | 25 | PEND-14 |
| RF-33 | Fuso America/Sao_Paulo e semanas de segunda-feira a domingo | 26 | PEND-29 |

## 5. Telas por perfil

A lista de telas vem do PROMPT 01. A coluna "Conteúdo" indica se o conteúdo funcional da tela está definido. Layout e aparência não são tratados nesta fase.

### 5.1 Aluno

| Tela | Finalidade (decidida) | Conteúdo | Em aberto |
|---|---|---|---|
| Login | Entrar com usuário e senha | Definido | PEND-12 |
| Minha agenda | Consultar os próprios agendamentos | Definido | PEND-10 |
| Agendamento | Criar agendamento único | Definido | PEND-01, PEND-02, PEND-04 |
| Transferência | Transferir agendamento | Definido | PEND-05, PEND-07 |
| Cancelamento | Cancelar agendamento ou ocorrência | Definido | PEND-04, PEND-05 |
| Recorrência | Criar agendamento recorrente e ver o resultado | Definido | PEND-08, PEND-09 |
| Minha mensalidade | Consultar a mensalidade do mês e a situação | Definido | PEND-16 |
| Histórico financeiro | Consultar mensalidades e pagamentos | Definido | PEND-19 |
| Perfil | Consultar os próprios dados | Parcial | PEND-11, PEND-12 |

### 5.2 Administrador

| Tela | Finalidade (decidida) | Conteúdo | Em aberto |
|---|---|---|---|
| Login | Entrar com usuário e senha (RD-07) | Definido | PEND-12 |
| Dashboard | Visão geral | **Indefinido** | PEND-25 |
| Agenda geral | Ver e operar a agenda de todos | Definido | PEND-10 |
| Gestão de alunos | Listar Alunos | Definido | PEND-14 |
| Cadastro e edição de alunos | Criar e editar Alunos | Parcial | PEND-11, PEND-12 |
| Frequência semanal | Definir a frequência de cada Aluno | Definido | PEND-13 |
| Financeiro | Consultar mensalidades, registrar pagamentos, ver pendentes | Definido | PEND-19, PEND-23 |
| Histórico de pagamentos | Consultar pagamentos registrados | Parcial | PEND-19 |
| Configurações | Parâmetros administrativos | **Indefinido** | PEND-26 |

## 6. Matriz de permissões (decidida)

| Operação | Aluno com acesso normal | Aluno com "Acesso com pendência" | Administrador |
|---|---|---|---|
| Consultar a própria agenda | Sim | Sim | Não se aplica (vê a agenda geral) |
| Consultar agenda de todos | Não | Não | Sim |
| Agendar (único ou recorrente) | Sim, para si, com as regras de agendamento | **Não** | Sim, para qualquer Aluno, sem limite semanal |
| Cancelar | Sim, apenas os próprios | **Não** | Sim, qualquer um |
| Transferir | Sim, apenas os próprios | **Não** | Sim, qualquer um |
| Consultar a própria mensalidade e o histórico de pagamentos | Sim | Sim | Sim (de todos) |
| Consultar a própria frequência semanal contratada | Sim | Sim | Sim (de todos) |
| Registrar pagamento | Não | Não | Sim |
| Cadastrar e editar Alunos | Não | Não | Sim |
| Definir frequência, vencimento e valor | Não | Não | Sim |
| Acessar Configurações | Não | Não | Sim |

Todas as validações de conflito, horário bloqueado e frequência semanal continuam sujeitas às pendências PEND-02 a PEND-06.

## 7. Regras de negócio principais (resumo)

- **Frequência semanal:** limite individual de aulas por semana; o sistema impede o Aluno de ultrapassar. O Administrador não tem limite semanal.
- **Recorrência:** repetição semanal por 1 a 12 meses; cada ocorrência é verificada individualmente; ocorrências inválidas não são criadas e as datas e motivos são informados; uma ocorrência pode ser cancelada sem cancelar a série.
- **Mensalidade:** um registro por mês e por Aluno; vencimento padrão no dia 10; pagamento registrado manualmente pelo Administrador.
- **Acesso com pendência:** até o dia do vencimento, acesso normal. A partir do dia seguinte, sem pagamento, o Aluno só consulta agenda e pagamentos. O registro do pagamento libera as ações automaticamente.
- **Histórico:** nada é excluído fisicamente. Operações relevantes ficam registradas.

O texto completo e o rastreio de cada regra estão em `BUSINESS-RULES.md`.

## 8. Fora do escopo

| Item | Motivo |
|---|---|
| Cadastro público de Alunos | Decisão aprovada: contas são criadas pelo Administrador |
| Exclusão física de agendamentos, mensalidades e pagamentos | Decisão aprovada |
| Pagamento online ou conciliação automática | O pagamento é registrado manualmente pelo Administrador (decisão aprovada) |
| Edição do limite máximo de recorrência pelo Administrador | Previsto para o futuro (decisão aprovada); ver PEND-26 |
| Escolha de stack, arquitetura técnica e design visual | Pertencem às etapas seguintes do roadmap |
| Funcionalidades não listadas neste documento | Dependem de aprovação; ver sugestões `SUG-01` a `SUG-16` em `BUSINESS-RULES.md` |

## 9. Itens que dependem do usuário

Para aprovar o escopo e liberar a fase de design, o usuário precisa:

1. Confirmar o escopo obrigatório da seção 4.
2. Confirmar ou corrigir as 12 regras derivadas (`RD-01` a `RD-12`) em `BUSINESS-RULES.md`, seção 3.
3. Responder as 14 pendências de prioridade **Alta** (PEND-01, 02, 03, 04, 05, 06, 08, 11, 12, 16, 17, 18, 19 e 22). As de prioridade Média e Baixa podem seguir com a sugestão provisória, se o usuário preferir.
4. Decidir quais sugestões (`SUG-nn`) entram no MVP, se alguma.

## 10. Roadmap (contexto, sem decisão técnica)

A fase atual é a primeira. As etapas seguintes serão tratadas em prompts próprios:

1. Especificação funcional do MVP (esta fase)
2. Arquitetura
3. Fundação
4. Backend
5. Mobile
6. Web
7. Integração
8. Testes finais

Os módulos funcionais citados no contexto são Identity, Students, Scheduling, Payments, Audit e Settings.

## 11. Aprovação

| Item | Situação |
|---|---|
| Escopo obrigatório (seção 4) | Aguardando aprovação |
| Regras derivadas (RD-01 a RD-12) | Aguardando confirmação |
| Pendências de prioridade Alta | Aguardando respostas |
| Sugestões | Aguardando decisão |
