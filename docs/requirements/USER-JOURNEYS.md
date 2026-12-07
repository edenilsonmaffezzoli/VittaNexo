# VittaNexo MVP: Jornadas de Usuário

**Fase:** Requisitos (aguardando aprovação do usuário)
**Documentos relacionados:** `.kiro/specs/vittanexo-mvp/requirements.md`, `docs/requirements/MVP-SCOPE.md`, `docs/requirements/BUSINESS-RULES.md`

## 1. Como ler este documento

Cada jornada descreve o que a pessoa quer fazer, o que o sistema precisa fazer e o que acontece quando algo dá errado. As jornadas são funcionais: não definem layout, aparência, tecnologia nem textos finais de interface.

- Todas as jornadas descrevem funcionalidades **OBRIGATÓRIAS** (decididas no PROMPT 01 e no contexto do roadmap).
- Passos que dependem de regra ainda não definida trazem a marca `[PEND-nn]`. Passos que dependem de interpretação trazem `[RD-nn]`. Os detalhes estão em `BUSINESS-RULES.md`.
- Nenhuma jornada inclui funcionalidade sugerida (`SUG-nn`).
- Datas e nomes nos exemplos são fictícios e servem somente para ilustrar.

## 2. Jornadas do Aluno

### JA-01: Entrar no sistema

- **Objetivo:** acessar as funções do perfil Aluno.
- **Pré-condição:** o Administrador já criou a conta do Aluno (não existe cadastro público). No ambiente de desenvolvimento e demonstração, existe a conta `usuarioteste`.
- **Fluxo principal:**
  1. O Aluno informa usuário e senha.
  2. O sistema valida as credenciais.
  3. O sistema apresenta as funções do Aluno: Minha agenda, Agendamento, Transferência, Cancelamento, Recorrência, Minha mensalidade, Histórico financeiro e Perfil.
- **Alternativas e exceções:**
  - Credenciais inválidas: o sistema recusa o acesso e informa que as credenciais são inválidas, sem dizer qual campo está errado `[RD-08]`.
  - Senha esquecida, expiração de sessão: `[PEND-12]`.
- **Requisitos:** 1, 2, 21.

### JA-02: Consultar minha agenda

- **Objetivo:** saber quais aulas estão agendadas.
- **Fluxo principal:**
  1. O Aluno abre Minha agenda.
  2. O sistema exibe somente os agendamentos do próprio Aluno, com data, horário e situação `[PEND-10]`.
- **Alternativas e exceções:**
  - O Aluno em "Acesso com pendência" também consulta a agenda normalmente.
  - Tentativa de ver agendamento de outro Aluno: o sistema recusa.
- **Requisitos:** 2, 3, 18.

### JA-03: Agendar uma aula única

- **Objetivo:** reservar uma aula em uma data e horário.
- **Pré-condição:** o Aluno está em acesso normal.
- **Fluxo principal:**
  1. O Aluno escolhe a modalidade "agendamento único" e informa data e horário `[PEND-01]`.
  2. O sistema valida: conflito `[PEND-02]`, horário bloqueado `[PEND-03]`, frequência semanal `[PEND-05]` e janela de antecedência `[PEND-04]`.
  3. Todas as regras atendidas: o sistema cria o agendamento com situação "Agendado" e o registra na auditoria.
- **Alternativas e exceções:**
  - Conflito: recusa com o motivo "conflito de agendamento".
  - Horário bloqueado: recusa com o motivo "horário bloqueado".
  - Frequência excedida: recusa com o motivo "limite de frequência semanal excedido".
  - "Acesso com pendência": recusa com o motivo "Acesso com pendência" (ver JA-10).
  - Dois solicitantes disputam o mesmo horário ao mesmo tempo: no máximo um é aceito `[RD-09]`.
- **Exemplo (fictício):** o Aluno Carlos tem frequência semanal 2 e já possui 2 aulas agendadas na semana. Ao pedir uma terceira aula nessa mesma semana, o sistema recusa pelo motivo "limite de frequência semanal excedido".
- **Requisitos:** 5, 6, 7, 17, 18.

### JA-04: Cancelar uma aula

- **Objetivo:** desfazer uma reserva própria.
- **Pré-condição:** o Aluno está em acesso normal e o agendamento é próprio, com situação "Agendado".
- **Fluxo principal:**
  1. O Aluno seleciona o agendamento e solicita o cancelamento `[PEND-04]`.
  2. O sistema verifica as regras de frequência aplicáveis ao cancelamento `[PEND-05]`.
  3. O sistema altera a situação para "Cancelado", mantém o registro e registra a operação na auditoria.
- **Alternativas e exceções:**
  - Agendamento já cancelado: recusa e informa a situação atual `[RD-06]`.
  - "Acesso com pendência": recusa (ver JA-10).
- **Requisitos:** 8, 18, 24, 25.

### JA-05: Transferir uma aula

- **Objetivo:** mudar a data e o horário de uma aula já agendada.
- **Pré-condição:** o Aluno está em acesso normal e o agendamento é próprio, com situação "Agendado".
- **Fluxo principal:**
  1. O Aluno seleciona o agendamento e informa a nova data e o novo horário `[PEND-07]`.
  2. O sistema valida conflito, horário bloqueado e frequência semanal para o destino `[RD-02, PEND-04, PEND-05]`.
  3. Todas as validações atendidas: o sistema move o agendamento, preserva a data e o horário originais no histórico e registra a operação na auditoria.
- **Alternativas e exceções:**
  - Qualquer validação falha: o agendamento original permanece inalterado e o sistema informa o motivo.
  - "Acesso com pendência": recusa (ver JA-10).
- **Requisitos:** 9, 18, 24.

### JA-06: Criar agendamento recorrente

- **Objetivo:** reservar aulas semanais por vários meses em uma única solicitação.
- **Pré-condição:** o Aluno está em acesso normal.
- **Fluxo principal:**
  1. O Aluno escolhe a modalidade "recorrente" e informa data de início, horário e período em meses (de 1 a 12) `[PEND-08]`.
  2. O sistema gera uma ocorrência para cada semana do período.
  3. O sistema verifica cada ocorrência individualmente: conflito, horário bloqueado e frequência semanal.
  4. O sistema cria as ocorrências válidas, omite as inválidas `[RD-03, PEND-09]` e registra a operação na auditoria.
  5. O sistema informa as datas criadas, as datas não criadas e o motivo de cada data não criada.
- **Alternativas e exceções:**
  - Período menor que 1 mês ou maior que o limite máximo vigente (inicialmente 12 meses): recusa e informa o limite.
  - Nenhuma ocorrência válida: o sistema informa que a recorrência não foi criada e lista todas as datas com motivos.
  - "Acesso com pendência": recusa (ver JA-10).
- **Exemplo (fictício):** a Aluna Marina pede uma recorrência semanal de 3 meses. Em uma das datas o horário está bloqueado. O sistema cria as demais ocorrências e informa: "Não criada: data X, motivo: horário bloqueado".
- **Requisitos:** 10, 11, 18, 23, 24.

### JA-07: Cancelar uma ocorrência individual

- **Objetivo:** abrir mão de uma aula de uma série sem perder as demais.
- **Pré-condição:** o Aluno está em acesso normal e a ocorrência é própria, com situação "Agendado".
- **Fluxo principal:**
  1. O Aluno seleciona a ocorrência e solicita o cancelamento.
  2. O sistema cancela somente essa ocorrência e mantém as demais ocorrências da série inalteradas.
  3. O sistema registra a operação na auditoria.
- **Alternativas e exceções:** cancelar a série inteira de uma só vez não está nas decisões aprovadas (ver SUG-12 e PEND-08).
- **Requisitos:** 12, 18, 24.

### JA-08: Consultar minha mensalidade e histórico financeiro

- **Objetivo:** saber o valor, o vencimento e a situação das mensalidades.
- **Fluxo principal:**
  1. O Aluno abre Minha mensalidade.
  2. O sistema exibe a mensalidade do mês corrente com valor, data de vencimento e situação (Em aberto, Atrasada ou Paga) `[RD-11, PEND-16]`.
  3. O Aluno abre Histórico financeiro.
  4. O sistema exibe as mensalidades e os pagamentos do próprio Aluno.
- **Alternativas e exceções:** o Aluno em "Acesso com pendência" consulta normalmente e vê a indicação "Acesso com pendência".
- **Requisitos:** 17, 18, 19.

### JA-09: Consultar minha frequência semanal contratada

- **Objetivo:** saber quantas aulas por semana o contrato permite.
- **Fluxo principal:**
  1. O Aluno consulta a frequência semanal contratada.
  2. O sistema exibe a quantidade de aulas por semana definida pelo Administrador para esse Aluno.
- **Observação:** a tela em que essa informação aparece não está definida no prompt (ver PEND-12 sobre Perfil). Mostrar também quantas aulas já foram usadas na semana é a sugestão SUG-01 e não faz parte do escopo.
- **Requisitos:** 19.

### JA-10: Operar com "Acesso com pendência"

- **Objetivo:** entender o que continua e o que deixa de funcionar quando há mensalidade atrasada.
- **Pré-condição:** o Aluno possui ao menos uma mensalidade atrasada `[RD-04, PEND-22]`.
- **Fluxo principal:**
  1. O Aluno entra no sistema e vê a indicação "Acesso com pendência".
  2. O Aluno consulta a agenda, as mensalidades e o histórico de pagamentos normalmente.
- **Alternativas e exceções:**
  - O Aluno tenta agendar, cancelar ou transferir: o sistema recusa e informa que o motivo é "Acesso com pendência".
  - Aulas e séries já agendadas antes da pendência: `[PEND-24]`.
  - Depois que o Administrador registra o pagamento que quita a última mensalidade atrasada, as ações são liberadas automaticamente, sem nenhuma ação do Aluno.
- **Requisitos:** 17, 18.

### JA-11: Consultar o Perfil

- **Objetivo:** ver os próprios dados cadastrais.
- **Fluxo principal:**
  1. O Aluno abre Perfil.
  2. O sistema exibe os dados cadastrais do próprio Aluno `[PEND-11]`.
- **Alternativas e exceções:** edição de dados e troca de senha pelo Aluno dependem de `[PEND-12]` (SUG-02).
- **Requisitos:** 21.

## 3. Jornadas do Administrador

### JM-01: Entrar no sistema

- **Objetivo:** acessar as funções do perfil Administrador.
- **Pré-condição:** no ambiente de desenvolvimento e demonstração, existe a conta `usuarioadm`.
- **Fluxo principal:**
  1. O Administrador informa usuário e senha.
  2. O sistema valida as credenciais e apresenta as funções do Administrador: Dashboard, Agenda geral, Gestão de alunos, Cadastro e edição de alunos, Frequência semanal, Financeiro, Histórico de pagamentos e Configurações.
- **Alternativas e exceções:** credenciais inválidas seguem a mesma regra de JA-01. A tela de Login do Administrador é interpretação `[RD-07]`.
- **Requisitos:** 1, 22.

### JM-02: Ver o Dashboard

- **Objetivo:** ter uma visão geral ao abrir o sistema.
- **Estado:** o conteúdo do Dashboard **não está definido**. Nenhum item será implementado antes da resposta a `[PEND-25]`. Ver SUG-05 para ideias.
- **Requisitos:** 22.

### JM-03: Consultar a agenda geral

- **Objetivo:** acompanhar os agendamentos de todos os Alunos em um único lugar.
- **Fluxo principal:**
  1. O Administrador abre a Agenda geral.
  2. O sistema exibe os agendamentos de todos os Alunos de forma unificada, identificando o Aluno de cada agendamento `[PEND-10]`.
- **Requisitos:** 2, 4.

### JM-04: Agendar uma aula para um Aluno

- **Objetivo:** criar um agendamento único em nome de um Aluno.
- **Fluxo principal:**
  1. O Administrador seleciona o Aluno e informa data e horário.
  2. O sistema valida conflito e horário bloqueado. A verificação de frequência semanal é dispensada para o Administrador `[PEND-06]`.
  3. O sistema cria o agendamento com situação "Agendado" e registra a operação na auditoria.
- **Alternativas e exceções:**
  - Conflito ou horário bloqueado: recusa com o motivo `[PEND-06]`.
  - O Aluno está em "Acesso com pendência": a operação é permitida ao Administrador.
- **Requisitos:** 5, 6, 7, 18.

### JM-05: Criar recorrência para um Aluno

- **Objetivo:** criar agendamentos semanais de 1 a 12 meses em nome de um Aluno.
- **Fluxo principal:**
  1. O Administrador seleciona o Aluno e informa data de início, horário e período em meses `[PEND-08]`.
  2. O sistema verifica cada ocorrência individualmente quanto a conflito e horário bloqueado (sem limite semanal para o Administrador `[PEND-06]`).
  3. O sistema cria as ocorrências válidas e informa as datas não criadas com os motivos `[RD-03, PEND-09]`.
- **Requisitos:** 10, 11, 18.

### JM-06: Cancelar ou transferir agendamentos de qualquer Aluno

- **Objetivo:** ajustar a agenda de qualquer Aluno.
- **Fluxo principal:**
  1. O Administrador seleciona um agendamento ou uma ocorrência de qualquer Aluno.
  2. Para cancelar: o sistema altera a situação para "Cancelado" e mantém o registro. Para cancelar uma ocorrência, as demais da série permanecem.
  3. Para transferir: o Administrador informa nova data e horário; o sistema valida conflito e horário bloqueado e, se aprovado, move o agendamento preservando os dados originais no histórico `[RD-02, PEND-07]`.
  4. O sistema registra a operação na auditoria.
- **Alternativas e exceções:** validação falha na transferência: o agendamento original permanece e o sistema informa o motivo.
- **Requisitos:** 8, 9, 12, 18, 24.

### JM-07: Cadastrar um novo Aluno

- **Objetivo:** incluir um Aluno e dar acesso ao sistema.
- **Fluxo principal:**
  1. O Administrador abre o cadastro de Aluno e informa os dados obrigatórios `[PEND-11]`.
  2. O Administrador define a frequência semanal, o dia de vencimento (padrão: 10) e o valor da mensalidade.
  3. O sistema cria o cadastro e a conta de acesso do Aluno `[PEND-12]`.
  4. O sistema registra a operação na auditoria.
- **Alternativas e exceções:** dado obrigatório ausente ou inválido: o sistema recusa e indica os campos com problema. Valor fora dos limites válidos: o sistema recusa e informa o limite `[PEND-13, PEND-17]`.
- **Requisitos:** 13, 14, 24.

### JM-08: Editar um Aluno e seus parâmetros

- **Objetivo:** atualizar dados cadastrais, frequência semanal, vencimento ou valor.
- **Fluxo principal:**
  1. O Administrador abre Gestão de alunos e seleciona o Aluno.
  2. O Administrador altera os dados ou os parâmetros individuais.
  3. O sistema atualiza o cadastro e registra a operação na auditoria.
- **Alternativas e exceções:** efeito de alterar valor, vencimento ou frequência sobre registros e agendamentos existentes depende de `[PEND-13, PEND-18]`. Inativação de Aluno depende de `[PEND-14]`.
- **Requisitos:** 13, 14, 24.

### JM-09: Registrar um pagamento

- **Objetivo:** refletir no sistema um pagamento recebido fora dele.
- **Fluxo principal:**
  1. O Administrador abre Financeiro e seleciona a mensalidade do Aluno `[PEND-19]`.
  2. O Administrador registra o pagamento.
  3. O sistema altera a situação da mensalidade para "Paga", mantém o registro no histórico e registra a operação na auditoria.
  4. Se for a última mensalidade atrasada do Aluno, o sistema restabelece o acesso normal e libera agendar, cancelar e transferir automaticamente `[PEND-22]`.
- **Alternativas e exceções:**
  - Mensalidade já paga: o sistema recusa `[RD-12]`.
  - Pagamento registrado por engano: `[PEND-20]`.
- **Requisitos:** 16, 18, 24.

### JM-10: Consultar o histórico financeiro e de pagamentos

- **Objetivo:** acompanhar mensalidades e pagamentos.
- **Fluxo principal:**
  1. O Administrador abre Financeiro e vê as mensalidades de todos os Alunos com a situação de cada uma.
  2. O Administrador abre Histórico de pagamentos e vê os pagamentos registrados, identificando Aluno e mensalidade `[PEND-19]`.
  3. O Administrador seleciona um Aluno e vê o histórico de mensalidades e pagamentos dele.
- **Requisitos:** 15, 20.

### JM-11: Ver os Alunos com pagamentos pendentes

- **Objetivo:** identificar quem está em "Acesso com pendência".
- **Fluxo principal:**
  1. O Administrador abre a visão de Alunos com pagamentos pendentes.
  2. O sistema lista os Alunos em "Acesso com pendência" `[RD-05, PEND-23]`.
- **Requisitos:** 17, 20.

### JM-12: Acessar Configurações

- **Objetivo:** ajustar parâmetros administrativos.
- **Estado:** o conteúdo de Configurações **não está definido**. Sabe-se que o limite máximo de recorrência (inicialmente 12 meses) é um parâmetro, com edição pelo Administrador prevista para o futuro. Horários bloqueados dependem de `[PEND-03]`. Itens e escopo: `[PEND-26]`.
- **Requisitos:** 23.

## 4. Jornadas transversais

### JT-01: Ciclo da mensalidade e do acesso

O Aluno muda de situação conforme a data atual (America/Sao_Paulo) e o pagamento.

```mermaid
stateDiagram-v2
    [*] --> EmAberto: mensalidade do mês disponível
    EmAberto --> EmAberto: até o dia do vencimento (acesso normal)
    EmAberto --> Paga: Administrador registra pagamento
    EmAberto --> Atrasada: a partir do dia seguinte ao vencimento, sem pagamento
    Atrasada --> Paga: Administrador registra pagamento
    Paga --> [*]
```

**Exemplo (fictício), vencimento no dia 10:**

| Data | Situação da mensalidade | Acesso do Aluno |
|---|---|---|
| Dia 1 a dia 10 | Em aberto | Normal |
| Dia 11, sem pagamento | Atrasada | Acesso com pendência |
| Dia 15, Administrador registra o pagamento | Paga | Normal, ações liberadas automaticamente |

Regras envolvidas: início do atraso às 00:00 do dia seguinte ao vencimento, em America/Sao_Paulo. Pontos em aberto: geração das mensalidades `[PEND-16]`, vencimento em meses curtos `[PEND-17]`, várias mensalidades atrasadas `[PEND-22]`.

### JT-02: Ciclo de vida do agendamento

```mermaid
stateDiagram-v2
    [*] --> Agendado: agendamento criado (único ou ocorrência)
    Agendado --> Agendado: transferência (data e horário originais preservados)
    Agendado --> Cancelado: cancelamento (registro mantido)
    Cancelado --> [*]
```

- Nenhum agendamento é excluído fisicamente.
- Cancelar uma ocorrência não altera as demais ocorrências da série.
- Cada operação relevante gera um registro de auditoria.

## 5. Rastreio entre jornadas e requisitos

| Jornada | Requisitos |
|---|---|
| JA-01, JM-01 | 1, 2, 21, 22 |
| JA-02, JM-03 | 2, 3, 4 |
| JA-03, JM-04 | 5, 6, 7 |
| JA-04, JM-06 | 8, 25 |
| JA-05, JM-06 | 9 |
| JA-06, JM-05 | 10, 11, 23 |
| JA-07, JM-06 | 12 |
| JA-08, JA-09, JM-10 | 15, 19, 20 |
| JA-10, JT-01 | 17, 18 |
| JA-11 | 21 |
| JM-02 | 22 |
| JM-07, JM-08 | 13, 14 |
| JM-09, JM-11 | 16, 17, 18, 20 |
| JM-12 | 23 |
| Todas as operações relevantes | 24, 25, 26 |
