# Requirements Document

> Documento de Requisitos do VittaNexo MVP, escrito em português do Brasil. Os títulos estruturais em inglês seguem o formato exigido pela ferramenta de especificação.

## Introduction

O VittaNexo é um sistema de gestão de alunos, agendamentos de aulas e mensalidades. O produto será desenvolvido do zero, com identidade visual própria, e não reproduz nenhum aplicativo anterior.

O objetivo do MVP é validar o sistema com o apoio de uma pessoa que conhece o funcionamento operacional do negócio. O MVP atende dois perfis: **Aluno** (consulta e opera a própria agenda e consulta a própria situação financeira) e **Administrador** (opera a agenda de todos os alunos, cadastra alunos e gerencia mensalidades).

Este documento cobre somente a **fase de requisitos**. Ele não define design visual, arquitetura técnica nem stack tecnológica. Essas decisões pertencem às etapas posteriores do roadmap (arquitetura, fundação, backend, mobile, web, integração e testes finais).

### Convenções deste documento

- Os requisitos seguem os padrões EARS. As palavras-chave EARS (WHEN, WHILE, IF, THEN, WHERE, THE, SHALL) permanecem em inglês por convenção do formato; o restante do texto está em português do Brasil.
- Todo requisito listado abaixo é **OBRIGATÓRIO**, pois decorre de decisão já aprovada pelo usuário (PROMPT 01 e contexto do roadmap) ou de consequência necessária dessas decisões.
- A marcação `[RD-nn]` indica uma **regra derivada**: interpretação necessária para tornar uma regra aprovada testável. Ela aguarda confirmação do usuário.
- A marcação `[PEND-nn]` indica uma **regra de negócio ainda não definida**. O critério marcado vale somente no que está escrito; o detalhe faltante depende da resposta do usuário.
- **Sugestões** (`SUG-nn`) não são requisitos. Elas ficam em `docs/requirements/BUSINESS-RULES.md` e só entram no escopo após aprovação explícita.

### Documentos de apoio

- `docs/requirements/MVP-SCOPE.md`: escopo funcional consolidado do MVP.
- `docs/requirements/BUSINESS-RULES.md`: regras aprovadas, regras derivadas, regras não definidas com perguntas objetivas e sugestões.
- `docs/requirements/USER-JOURNEYS.md`: jornadas de Aluno e de Administrador.

## Glossary

- **Sistema**: o VittaNexo como um todo, incluindo as regras de negócio, os dados e as interfaces.
- **Aplicação**: conjunto de interfaces de usuário do Sistema. Os canais (mobile e web) fazem parte do roadmap; a tecnologia não é decidida nesta fase.
- **Módulo_de_Identidade**: parte do Sistema responsável por autenticação, contas e perfis (Identity).
- **Módulo_de_Alunos**: parte do Sistema responsável pelo cadastro de Alunos e por seus parâmetros individuais (Students).
- **Módulo_de_Agendamento**: parte do Sistema responsável por Agendamentos, Ocorrências e suas regras (Scheduling).
- **Módulo_Financeiro**: parte do Sistema responsável por Mensalidades, Pagamentos e situação financeira (Payments).
- **Módulo_de_Auditoria**: parte do Sistema responsável pelo registro de operações relevantes (Audit).
- **Módulo_de_Configurações**: parte do Sistema responsável por parâmetros administrativos (Settings).
- **Usuário**: pessoa autenticada no Sistema, com Perfil de Aluno ou de Administrador.
- **Perfil**: papel do Usuário no Sistema. Os valores possíveis são Aluno e Administrador.
- **Aluno**: Usuário com Perfil de Aluno, cadastrado pelo Administrador. Também designa a pessoa cadastrada como aluno.
- **Administrador**: Usuário com Perfil de Administrador.
- **Credenciais_Iniciais**: contas de uso exclusivo em desenvolvimento e demonstração. Aluno: usuário `usuarioteste`, senha `senhateste`. Administrador: usuário `usuarioadm`, senha `senhaadm`.
- **Agendamento**: reserva de uma aula para um Aluno em uma data e horário. Possui situação Agendado ou Cancelado.
- **Agendamento_Único**: Agendamento criado para uma única data e horário.
- **Agendamento_Recorrente**: conjunto de Ocorrências com repetição semanal, criado a partir de uma única solicitação.
- **Ocorrência**: Agendamento individual que pertence a um Agendamento_Recorrente.
- **Período_de_Recorrência**: duração do Agendamento_Recorrente, em meses, contada a partir da data de início informada.
- **Limite_Máximo_de_Recorrência**: maior Período_de_Recorrência aceito. Valor inicial: 12 meses. A alteração por Administrador está prevista para o futuro.
- **Frequência_Semanal**: quantidade de aulas por Semana contratada individualmente para cada Aluno. Define o limite de Agendamentos do Aluno por Semana.
- **Semana**: período de segunda-feira 00:00 a domingo 23:59:59, no fuso America/Sao_Paulo.
- **Horário_Bloqueado**: data e horário nos quais o Sistema não aceita Agendamentos. A forma de definição está em [PEND-03].
- **Conflito_de_Agendamento**: situação em que a data e o horário solicitados não podem ser ocupados por causa de outro Agendamento com situação Agendado. A regra exata de capacidade está em [PEND-02].
- **Mensalidade**: registro financeiro de um mês de um Aluno, com mês de referência, valor, data de vencimento e situação.
- **Dia_de_Vencimento**: dia do mês definido individualmente para cada Aluno. Valor padrão inicial: 10.
- **Pagamento**: registro manual, feito pelo Administrador, que quita uma Mensalidade.
- **Situação_da_Mensalidade**: Em_Aberto (não paga e Data_Atual menor ou igual à data de vencimento), Atrasada (não paga e Data_Atual posterior à data de vencimento) ou Paga.
- **Data_Atual**: data corrente no fuso America/Sao_Paulo.
- **Acesso_Normal**: situação do Aluno que não possui Mensalidade Atrasada.
- **Acesso_com_Pendência**: situação do Aluno que possui ao menos uma Mensalidade Atrasada. A interface usa a expressão "Acesso com pendência".
- **Registro_de_Auditoria**: registro imutável de uma operação relevante, com autor, perfil do autor, data e hora, tipo da operação e registro afetado.

## Requirements

### Requirement 1: Autenticação por usuário e senha

**User Story:** Como Aluno ou Administrador, quero entrar no Sistema com usuário e senha, para acessar as funções do meu Perfil.

#### Acceptance Criteria

1. WHEN um Usuário informa usuário e senha válidos, THE Módulo_de_Identidade SHALL autenticar o Usuário e disponibilizar as funções do Perfil correspondente.
2. IF um Usuário informa usuário ou senha inválidos, THEN THE Módulo_de_Identidade SHALL recusar o acesso e informar que as credenciais são inválidas, sem indicar qual dos dois campos está incorreto. [RD-08]
3. THE Módulo_de_Identidade SHALL armazenar as senhas de forma que o valor original não possa ser recuperado. [RD-08]
4. THE Sistema SHALL permitir a criação de contas de Aluno exclusivamente pelo Administrador.
5. WHERE o ambiente é de desenvolvimento ou de demonstração, THE Sistema SHALL disponibilizar as Credenciais_Iniciais de Aluno e de Administrador.
6. WHERE o ambiente não é de desenvolvimento nem de demonstração, THE Sistema SHALL operar sem as Credenciais_Iniciais.
7. THE Módulo_de_Identidade SHALL aplicar a política de senha, de sessão e de recuperação de acesso aprovada pelo usuário. [PEND-12]

### Requirement 2: Autorização por Perfil e isolamento de dados

**User Story:** Como proprietário do negócio, quero que cada Perfil acesse somente os dados e as funções que lhe cabem, para proteger as informações dos Alunos.

#### Acceptance Criteria

1. WHILE um Aluno está autenticado, THE Sistema SHALL restringir a consulta e a modificação de Agendamentos, Mensalidades e Pagamentos aos registros do próprio Aluno.
2. IF um Aluno solicita a consulta ou a modificação de um registro pertencente a outro Aluno, THEN THE Sistema SHALL recusar a operação.
3. IF um Aluno solicita uma função exclusiva do Administrador, THEN THE Sistema SHALL recusar a operação.
4. WHILE um Administrador está autenticado, THE Sistema SHALL permitir a consulta e a modificação de Agendamentos de todos os Alunos.
5. THE Sistema SHALL verificar a autorização do Perfil em cada operação, independentemente da interface de origem da solicitação. [RD-08]

### Requirement 3: Consulta da agenda pelo Aluno

**User Story:** Como Aluno, quero consultar a minha agenda, para saber quais aulas tenho agendadas.

#### Acceptance Criteria

1. WHEN o Aluno acessa Minha agenda, THE Módulo_de_Agendamento SHALL exibir os Agendamentos do próprio Aluno com data, horário e situação. [PEND-10]
2. THE Módulo_de_Agendamento SHALL excluir da Minha agenda os Agendamentos de outros Alunos.
3. WHILE o Aluno está em Acesso_com_Pendência, THE Módulo_de_Agendamento SHALL permitir ao Aluno consultar a própria agenda.

### Requirement 4: Agenda geral do Administrador

**User Story:** Como Administrador, quero visualizar a agenda unificada de todos os Alunos, para acompanhar a operação em um único lugar.

#### Acceptance Criteria

1. WHEN o Administrador acessa a Agenda geral, THE Módulo_de_Agendamento SHALL exibir os Agendamentos de todos os Alunos de forma unificada. [PEND-10]
2. THE Módulo_de_Agendamento SHALL identificar, em cada Agendamento exibido na Agenda geral, o Aluno ao qual o Agendamento pertence.

### Requirement 5: Criação de Agendamento_Único

**User Story:** Como Aluno ou Administrador, quero agendar uma aula em uma data e horário, para reservar o atendimento.

#### Acceptance Criteria

1. WHEN um Aluno solicita um Agendamento_Único informando data e horário, THE Módulo_de_Agendamento SHALL criar o Agendamento para o próprio Aluno com situação Agendado, desde que todas as regras de agendamento sejam atendidas. [PEND-04]
2. WHEN um Administrador solicita um Agendamento_Único informando Aluno, data e horário, THE Módulo_de_Agendamento SHALL criar o Agendamento para o Aluno informado com situação Agendado, desde que as regras de agendamento aplicáveis sejam atendidas. [PEND-04, PEND-06]
3. IF qualquer regra de agendamento aplicável não é atendida, THEN THE Módulo_de_Agendamento SHALL recusar o Agendamento e informar ao solicitante o motivo da recusa.

### Requirement 6: Conflitos e Horários_Bloqueados

**User Story:** Como Administrador, quero que o Sistema impeça agendamentos conflitantes e em horários bloqueados, para manter a agenda consistente.

#### Acceptance Criteria

1. IF a data e o horário solicitados geram Conflito_de_Agendamento, THEN THE Módulo_de_Agendamento SHALL recusar o Agendamento com o motivo "conflito de agendamento". [PEND-02]
2. IF a data e o horário solicitados coincidem com um Horário_Bloqueado, THEN THE Módulo_de_Agendamento SHALL recusar o Agendamento com o motivo "horário bloqueado". [PEND-03]
3. THE Módulo_de_Agendamento SHALL aplicar as validações de Conflito_de_Agendamento e de Horário_Bloqueado a todo Agendamento, independentemente do Perfil do solicitante. [PEND-06]
4. WHEN duas solicitações simultâneas disputam a mesma data e horário e a aceitação das duas geraria Conflito_de_Agendamento, THE Módulo_de_Agendamento SHALL aceitar uma das solicitações e recusar a outra. [RD-09]
5. THE Sistema SHALL manter a relação de Horários_Bloqueados consultada pelas validações de agendamento. [PEND-03]

### Requirement 7: Frequência_Semanal no agendamento

**User Story:** Como Administrador, quero que o Sistema impeça o Aluno de ultrapassar a Frequência_Semanal contratada, para que o contrato de cada Aluno seja respeitado.

#### Acceptance Criteria

1. IF a criação de um Agendamento solicitada por um Aluno faz a quantidade de Agendamentos com situação Agendado do Aluno na Semana exceder a Frequência_Semanal do Aluno, THEN THE Módulo_de_Agendamento SHALL recusar o Agendamento com o motivo "limite de frequência semanal excedido". [RD-01, PEND-05]
2. THE Módulo_de_Agendamento SHALL contabilizar os Agendamentos de cada Aluno por Semana, usando a data do Agendamento. [RD-01]
3. WHEN a operação é solicitada por um Administrador, THE Módulo_de_Agendamento SHALL dispensar a verificação de Frequência_Semanal. [PEND-06]

### Requirement 8: Cancelamento de Agendamento

**User Story:** Como Aluno ou Administrador, quero cancelar um Agendamento, para liberar o horário quando a aula não puder ocorrer.

#### Acceptance Criteria

1. WHEN um Aluno solicita o cancelamento de um Agendamento próprio com situação Agendado, THE Módulo_de_Agendamento SHALL alterar a situação do Agendamento para Cancelado e manter o registro. [PEND-04]
2. WHEN um Administrador solicita o cancelamento de um Agendamento de qualquer Aluno com situação Agendado, THE Módulo_de_Agendamento SHALL alterar a situação do Agendamento para Cancelado e manter o registro.
3. WHEN um Aluno solicita um cancelamento, THE Módulo_de_Agendamento SHALL verificar as regras de Frequência_Semanal aplicáveis ao cancelamento antes de confirmá-lo. [PEND-05]
4. IF o Agendamento solicitado para cancelamento não possui situação Agendado, THEN THE Módulo_de_Agendamento SHALL recusar o cancelamento e informar a situação atual do Agendamento. [RD-06]

### Requirement 9: Transferência de Agendamento

**User Story:** Como Aluno ou Administrador, quero transferir um Agendamento para outra data e horário, para reorganizar a aula sem perdê-la.

#### Acceptance Criteria

1. WHEN um Aluno solicita a transferência de um Agendamento próprio com situação Agendado para uma nova data e horário, THE Módulo_de_Agendamento SHALL validar Conflito_de_Agendamento, Horário_Bloqueado e Frequência_Semanal para a nova data e horário e, atendidas todas as validações, alterar o Agendamento para a nova data e horário. [RD-02, PEND-04, PEND-05]
2. WHEN um Administrador solicita a transferência de um Agendamento de qualquer Aluno com situação Agendado para uma nova data e horário, THE Módulo_de_Agendamento SHALL validar Conflito_de_Agendamento e Horário_Bloqueado para a nova data e horário e, atendidas as validações, alterar o Agendamento para a nova data e horário. [RD-02, PEND-06]
3. IF qualquer validação da transferência falha, THEN THE Módulo_de_Agendamento SHALL manter o Agendamento original inalterado e informar ao solicitante o motivo da recusa.
4. WHEN uma transferência é concluída, THE Módulo_de_Agendamento SHALL preservar o registro da data e do horário originais do Agendamento. [RD-02]
5. WHEN a transferência envolve uma Ocorrência de um Agendamento_Recorrente, THE Módulo_de_Agendamento SHALL aplicar a regra de transferência de Ocorrência aprovada pelo usuário. [PEND-07]

### Requirement 10: Criação de Agendamento_Recorrente

**User Story:** Como Aluno ou Administrador, quero criar um agendamento com repetição semanal por um período de meses, para não precisar agendar cada aula individualmente.

#### Acceptance Criteria

1. THE Módulo_de_Agendamento SHALL oferecer as modalidades Agendamento_Único e Agendamento_Recorrente ao Aluno e ao Administrador.
2. WHEN um Aluno solicita um Agendamento_Recorrente informando data de início, horário e Período_de_Recorrência, THE Módulo_de_Agendamento SHALL gerar uma Ocorrência para cada repetição semanal dentro do período, para o próprio Aluno. [PEND-08]
3. WHEN um Administrador solicita um Agendamento_Recorrente informando Aluno, data de início, horário e Período_de_Recorrência, THE Módulo_de_Agendamento SHALL gerar uma Ocorrência para cada repetição semanal dentro do período, para o Aluno informado. [PEND-08]
4. THE Módulo_de_Agendamento SHALL aceitar Período_de_Recorrência de, no mínimo, 1 mês e, no máximo, o Limite_Máximo_de_Recorrência.
5. IF o Período_de_Recorrência informado é menor que 1 mês ou maior que o Limite_Máximo_de_Recorrência, THEN THE Módulo_de_Agendamento SHALL recusar a solicitação e informar o Limite_Máximo_de_Recorrência vigente.
6. THE Módulo_de_Agendamento SHALL verificar individualmente cada Ocorrência quanto a Conflito_de_Agendamento, Horário_Bloqueado e Frequência_Semanal.
7. IF uma Ocorrência apresenta Conflito_de_Agendamento, coincide com Horário_Bloqueado ou excede a Frequência_Semanal, THEN THE Módulo_de_Agendamento SHALL omitir essa Ocorrência e prosseguir com a verificação das demais. [RD-03, PEND-09]

### Requirement 11: Resultado da criação de Agendamento_Recorrente

**User Story:** Como Aluno ou Administrador, quero saber quais datas de uma recorrência não foram criadas e por quê, para decidir como proceder.

#### Acceptance Criteria

1. WHEN a geração das Ocorrências de um Agendamento_Recorrente termina, THE Módulo_de_Agendamento SHALL informar ao solicitante as datas das Ocorrências criadas.
2. WHEN a geração das Ocorrências de um Agendamento_Recorrente termina, THE Módulo_de_Agendamento SHALL informar ao solicitante as datas das Ocorrências não criadas.
3. THE Módulo_de_Agendamento SHALL informar, para cada data de Ocorrência não criada, o motivo: conflito de agendamento, horário bloqueado ou limite de frequência semanal excedido.
4. IF nenhuma Ocorrência pôde ser criada, THEN THE Módulo_de_Agendamento SHALL informar que o Agendamento_Recorrente não foi criado e listar todas as datas com os respectivos motivos. [RD-03]

### Requirement 12: Cancelamento de Ocorrência individual

**User Story:** Como Aluno ou Administrador, quero cancelar uma única Ocorrência de uma recorrência, para abrir mão de uma aula sem perder as demais.

#### Acceptance Criteria

1. WHEN um Aluno solicita o cancelamento de uma Ocorrência própria com situação Agendado, THE Módulo_de_Agendamento SHALL cancelar somente essa Ocorrência e manter as demais Ocorrências do Agendamento_Recorrente inalteradas. [PEND-05]
2. WHEN um Administrador solicita o cancelamento de uma Ocorrência de qualquer Aluno com situação Agendado, THE Módulo_de_Agendamento SHALL cancelar somente essa Ocorrência e manter as demais Ocorrências do Agendamento_Recorrente inalteradas.

### Requirement 13: Cadastro e edição de Alunos

**User Story:** Como Administrador, quero cadastrar e editar Alunos, para manter a base de Alunos atualizada.

#### Acceptance Criteria

1. WHEN o Administrador submete o cadastro de um novo Aluno com todos os dados obrigatórios, THE Módulo_de_Alunos SHALL criar o cadastro do Aluno. [PEND-11]
2. WHEN o Administrador cria o cadastro de um Aluno, THE Módulo_de_Identidade SHALL criar a conta de acesso do Aluno com usuário e senha. [PEND-12]
3. WHEN o Administrador submete alterações dos dados cadastrais de um Aluno, THE Módulo_de_Alunos SHALL atualizar o cadastro do Aluno. [PEND-11]
4. IF o Administrador submete um cadastro com dado obrigatório ausente ou inválido, THEN THE Módulo_de_Alunos SHALL recusar a submissão e indicar os campos com problema. [PEND-11]
5. WHEN o Administrador acessa Gestão de alunos, THE Módulo_de_Alunos SHALL exibir a lista de Alunos cadastrados.

### Requirement 14: Parâmetros individuais do Aluno

**User Story:** Como Administrador, quero definir a Frequência_Semanal, o Dia_de_Vencimento e o valor da mensalidade de cada Aluno, para refletir o contrato individual.

#### Acceptance Criteria

1. THE Módulo_de_Alunos SHALL permitir ao Administrador definir e alterar a Frequência_Semanal de cada Aluno individualmente. [PEND-13]
2. THE Módulo_de_Alunos SHALL permitir ao Administrador definir e alterar o Dia_de_Vencimento de cada Aluno individualmente. [PEND-17, PEND-18]
3. THE Módulo_de_Alunos SHALL permitir ao Administrador definir e alterar o valor da mensalidade de cada Aluno individualmente. [PEND-18]
4. WHEN o Administrador cadastra um Aluno sem informar o Dia_de_Vencimento, THE Módulo_de_Alunos SHALL atribuir o Dia_de_Vencimento 10 ao Aluno.
5. IF o Administrador informa Frequência_Semanal, Dia_de_Vencimento ou valor da mensalidade fora dos limites válidos, THEN THE Módulo_de_Alunos SHALL recusar o valor e informar o limite violado. [PEND-13, PEND-17]

### Requirement 15: Mensalidades mensais

**User Story:** Como Administrador, quero que cada mês tenha seu próprio registro financeiro por Aluno, para acompanhar a situação de cada competência.

#### Acceptance Criteria

1. THE Módulo_Financeiro SHALL manter um registro de Mensalidade distinto para cada mês de cada Aluno. [PEND-16]
2. THE Módulo_Financeiro SHALL registrar em cada Mensalidade o mês de referência, o valor, a data de vencimento e a Situação_da_Mensalidade.
3. THE Módulo_Financeiro SHALL determinar a data de vencimento de cada Mensalidade a partir do Dia_de_Vencimento do Aluno. [PEND-17]
4. THE Módulo_Financeiro SHALL manter o histórico de todas as Mensalidades de cada Aluno.

### Requirement 16: Registro manual de Pagamento

**User Story:** Como Administrador, quero registrar manualmente o pagamento de uma Mensalidade, para refletir no Sistema o recebimento feito fora dele.

#### Acceptance Criteria

1. WHEN o Administrador registra o Pagamento de uma Mensalidade, THE Módulo_Financeiro SHALL alterar a Situação_da_Mensalidade para Paga e manter o registro do Pagamento no histórico. [PEND-19]
2. THE Sistema SHALL permitir o registro de Pagamento somente ao Administrador, de forma manual.
3. IF o Administrador registra Pagamento para uma Mensalidade com situação Paga, THEN THE Módulo_Financeiro SHALL recusar o registro e informar que a Mensalidade já está paga. [RD-12]

### Requirement 17: Identificação automática de atraso e Acesso_com_Pendência

**User Story:** Como Administrador, quero que o Sistema identifique automaticamente os pagamentos atrasados, para não depender de controle manual.

#### Acceptance Criteria

1. WHILE a Data_Atual é anterior ou igual à data de vencimento de uma Mensalidade não paga, THE Módulo_Financeiro SHALL manter a Mensalidade com Situação_da_Mensalidade Em_Aberto.
2. WHILE a Data_Atual é posterior à data de vencimento de uma Mensalidade não paga, THE Módulo_Financeiro SHALL classificar a Mensalidade como Atrasada.
3. THE Módulo_Financeiro SHALL classificar Mensalidades como Atrasadas de forma automática, sem ação do Administrador.
4. WHILE o Aluno possui ao menos uma Mensalidade Atrasada, THE Sistema SHALL manter o Aluno em Acesso_com_Pendência. [RD-04, PEND-22]
5. WHILE o Aluno não possui Mensalidade Atrasada, THE Sistema SHALL manter o Aluno em Acesso_Normal.
6. WHILE o Aluno está em Acesso_com_Pendência, THE Aplicação SHALL exibir ao Aluno a indicação "Acesso com pendência".

### Requirement 18: Restrições e liberação durante Acesso_com_Pendência

**User Story:** Como Administrador, quero que o Aluno com mensalidade atrasada fique impedido de agendar, cancelar e transferir, e seja liberado automaticamente após o pagamento, para vincular o uso do serviço à situação financeira.

#### Acceptance Criteria

1. WHILE o Aluno está em Acesso_com_Pendência, THE Sistema SHALL permitir ao Aluno consultar a própria agenda, as próprias Mensalidades e o próprio histórico de Pagamentos.
2. IF um Aluno em Acesso_com_Pendência solicita a criação de um Agendamento_Único ou de um Agendamento_Recorrente, THEN THE Módulo_de_Agendamento SHALL recusar a solicitação e informar que o motivo é "Acesso com pendência".
3. IF um Aluno em Acesso_com_Pendência solicita o cancelamento de um Agendamento ou de uma Ocorrência, THEN THE Módulo_de_Agendamento SHALL recusar a solicitação e informar que o motivo é "Acesso com pendência". [PEND-24]
4. IF um Aluno em Acesso_com_Pendência solicita a transferência de um Agendamento ou de uma Ocorrência, THEN THE Módulo_de_Agendamento SHALL recusar a solicitação e informar que o motivo é "Acesso com pendência". [PEND-24]
5. WHILE o solicitante é um Administrador, THE Sistema SHALL permitir todas as operações, inclusive para Aluno em Acesso_com_Pendência.
6. WHEN o registro de um Pagamento elimina a última Mensalidade Atrasada do Aluno, THE Sistema SHALL restabelecer o Acesso_Normal do Aluno e liberar as ações de agendar, cancelar e transferir sem ação adicional do Administrador ou do Aluno. [PEND-22]

### Requirement 19: Consulta financeira e de frequência pelo Aluno

**User Story:** Como Aluno, quero consultar minha mensalidade, meu histórico de pagamentos e minha Frequência_Semanal contratada, para acompanhar meus compromissos com o serviço.

#### Acceptance Criteria

1. WHEN o Aluno acessa Minha mensalidade, THE Módulo_Financeiro SHALL exibir a Mensalidade do mês corrente do próprio Aluno com valor, data de vencimento e Situação_da_Mensalidade. [RD-11, PEND-16]
2. WHEN o Aluno acessa Histórico financeiro, THE Módulo_Financeiro SHALL exibir as Mensalidades e os Pagamentos do próprio Aluno.
3. WHEN o Aluno consulta a Frequência_Semanal contratada, THE Módulo_de_Alunos SHALL exibir a quantidade de aulas por Semana configurada para o próprio Aluno.

### Requirement 20: Consulta financeira pelo Administrador

**User Story:** Como Administrador, quero consultar o histórico financeiro e identificar os Alunos com pagamentos pendentes, para acompanhar a receita e agir sobre inadimplência.

#### Acceptance Criteria

1. WHEN o Administrador acessa Financeiro, THE Módulo_Financeiro SHALL exibir as Mensalidades de todos os Alunos com a respectiva Situação_da_Mensalidade.
2. WHEN o Administrador acessa Histórico de pagamentos, THE Módulo_Financeiro SHALL exibir os Pagamentos registrados de todos os Alunos, identificando o Aluno e a Mensalidade quitada. [PEND-19]
3. WHEN o Administrador seleciona um Aluno no histórico financeiro, THE Módulo_Financeiro SHALL exibir o histórico de Mensalidades e Pagamentos desse Aluno.
4. WHEN o Administrador consulta os Alunos com pagamentos pendentes, THE Módulo_Financeiro SHALL exibir a lista de Alunos em Acesso_com_Pendência. [RD-05, PEND-23]

### Requirement 21: Telas do Aluno

**User Story:** Como Aluno, quero ter as telas necessárias para operar minha agenda e consultar minha situação financeira, para usar o Sistema sem apoio do Administrador.

#### Acceptance Criteria

1. THE Aplicação SHALL disponibilizar ao Aluno as telas Login, Minha agenda, Agendamento, Transferência, Cancelamento, Recorrência, Minha mensalidade, Histórico financeiro e Perfil. [PEND-28]
2. WHEN o Aluno acessa Perfil, THE Aplicação SHALL exibir os dados cadastrais do próprio Aluno. [PEND-12]

### Requirement 22: Telas do Administrador

**User Story:** Como Administrador, quero ter as telas necessárias para gerir agenda, alunos e finanças, para operar o negócio pelo Sistema.

#### Acceptance Criteria

1. THE Aplicação SHALL disponibilizar ao Administrador as telas Login, Dashboard, Agenda geral, Gestão de alunos, Cadastro e edição de alunos, Frequência semanal, Financeiro, Histórico de pagamentos e Configurações. [RD-07, PEND-28]
2. THE Aplicação SHALL exibir no Dashboard somente os itens aprovados pelo usuário. [PEND-25]

### Requirement 23: Configurações administrativas

**User Story:** Como Administrador, quero que parâmetros do Sistema fiquem em Configurações, para que regras como o limite de recorrência possam evoluir sem alterar as regras de agendamento.

#### Acceptance Criteria

1. THE Módulo_de_Configurações SHALL manter o Limite_Máximo_de_Recorrência com valor inicial de 12 meses.
2. THE Módulo_de_Agendamento SHALL obter o Limite_Máximo_de_Recorrência do Módulo_de_Configurações a cada validação de Período_de_Recorrência.
3. THE Aplicação SHALL disponibilizar ao Administrador a área Configurações com os itens aprovados pelo usuário. [PEND-26]

### Requirement 24: Registro de operações relevantes

**User Story:** Como Administrador, quero que as operações relevantes fiquem registradas, para poder rastrear quem fez o quê e quando.

#### Acceptance Criteria

1. WHEN uma operação relevante é concluída, THE Módulo_de_Auditoria SHALL criar um Registro_de_Auditoria com autor, Perfil do autor, data e hora, tipo da operação e registro afetado.
2. THE Módulo_de_Auditoria SHALL considerar operações relevantes, no mínimo: criação, cancelamento e transferência de Agendamento; criação de Agendamento_Recorrente; cancelamento de Ocorrência; cadastro e edição de Aluno; definição e alteração de Frequência_Semanal, Dia_de_Vencimento e valor da mensalidade; registro de Pagamento. [RD-10, PEND-27]
3. THE Módulo_de_Auditoria SHALL registrar as operações executadas por Alunos e por Administradores.
4. THE Módulo_de_Auditoria SHALL manter os Registros_de_Auditoria sem alteração e sem exclusão. [RD-10]

### Requirement 25: Preservação de histórico

**User Story:** Como proprietário do negócio, quero que o histórico de agendamentos e o histórico financeiro nunca sejam apagados, para garantir rastreabilidade.

#### Acceptance Criteria

1. THE Sistema SHALL preservar todos os Agendamentos, Mensalidades e Pagamentos sem exclusão física.

### Requirement 26: Fuso horário e calendário semanal

**User Story:** Como Administrador, quero que datas, semanas e vencimentos sigam o calendário local do negócio, para que as regras funcionem de forma previsível.

#### Acceptance Criteria

1. THE Sistema SHALL interpretar e exibir datas e horários no fuso America/Sao_Paulo.
2. THE Sistema SHALL considerar como Semana o período de segunda-feira 00:00 a domingo 23:59:59.
3. THE Módulo_Financeiro SHALL determinar a Data_Atual no fuso America/Sao_Paulo para avaliar vencimento e atraso.
4. WHEN a Data_Atual passa a ser o dia seguinte à data de vencimento de uma Mensalidade não paga, THE Módulo_Financeiro SHALL classificar a Mensalidade como Atrasada a partir de 00:00 desse dia.

## Rastreabilidade e Itens Abertos

### Origem dos requisitos

| Requisitos | Origem |
|---|---|
| 1, 2, 3, 4 | PROMPT 01: Perfis, Credenciais iniciais, Regras de agendamento; contexto: sem cadastro público |
| 5, 6, 7, 8, 9 | PROMPT 01: Regras de agendamento |
| 10, 11, 12 | PROMPT 01: Recorrência |
| 13, 14 | PROMPT 01: Perfil Administrador (cadastrar e editar alunos, frequência, vencimento, valor) |
| 15, 16, 17, 18, 19, 20 | PROMPT 01: Mensalidades e Situação financeira |
| 21, 22 | PROMPT 01: Requisitos de interface |
| 23 | PROMPT 01: Recorrência (limite configurável futuramente); contexto: módulo Settings |
| 24 | PROMPT 01: Registrar todas as operações relevantes; contexto: módulo Audit |
| 25, 26 | Contexto do roadmap: sem exclusão física, America/Sao_Paulo, semanas de segunda a domingo |

### Regras não definidas que afetam os requisitos

O detalhamento, as perguntas objetivas e as sugestões de resposta estão em `docs/requirements/BUSINESS-RULES.md`.

| ID | Tema | Requisitos afetados |
|---|---|---|
| PEND-01 | Estrutura das aulas (duração, grade, funcionamento) | 5, 6, 10 |
| PEND-02 | Capacidade e definição de conflito | 6, 9, 10 |
| PEND-03 | Definição e manutenção de horários bloqueados | 6 |
| PEND-04 | Janelas de antecedência para agendar, cancelar e transferir | 5, 8, 9 |
| PEND-05 | Contagem da frequência semanal e efeito de cancelamento e transferência | 7, 8, 9, 12 |
| PEND-06 | Administrador: limite semanal, contagem e sobreposição de bloqueios | 5, 6, 7, 9 |
| PEND-07 | Transferência de Ocorrência de recorrência | 9 |
| PEND-08 | Formato da recorrência (dias da semana, fim do período, cancelar série) | 10 |
| PEND-09 | Criação parcial de recorrência | 10, 11 |
| PEND-10 | Visões da agenda (período, filtros, cancelados) | 3, 4 |
| PEND-11 | Dados cadastrais do Aluno | 13 |
| PEND-12 | Credenciais, senha, sessão e Perfil do Aluno | 1, 13, 21 |
| PEND-13 | Frequência_Semanal: valores válidos e efeito de alteração | 14 |
| PEND-14 | Inativação ou desligamento de Aluno | 13, 25 |
| PEND-15 | Quantidade de Administradores e escala de uso | todos |
| PEND-16 | Geração dos registros de Mensalidade | 15, 19 |
| PEND-17 | Dia_de_Vencimento: intervalo e meses curtos | 14, 15 |
| PEND-18 | Vigência de alteração de valor e vencimento | 14 |
| PEND-19 | Campos e variações do registro de Pagamento | 16, 20 |
| PEND-20 | Correção ou estorno de Pagamento | 16 |
| PEND-21 | Multa, juros ou desconto | 15, 16 |
| PEND-22 | Várias Mensalidades atrasadas e regra de liberação | 17, 18 |
| PEND-23 | Abrangência da lista de pagamentos pendentes | 20 |
| PEND-24 | Efeitos do Acesso_com_Pendência sobre agenda existente | 18 |
| PEND-25 | Conteúdo do Dashboard | 22 |
| PEND-26 | Conteúdo de Configurações no MVP | 23 |
| PEND-27 | Auditoria: operações, consulta e retenção | 24 |
| PEND-28 | Canais (mobile e web) por Perfil | 21, 22 |
| PEND-29 | Moeda, idioma e formatos | todos |
| PEND-30 | Dados de demonstração | 1 |

### Fora do escopo desta fase e do MVP

- Decisões de design visual (a identidade visual em `Identidade Visual/VittaNexo-brand-kit` é apenas referência).
- Decisões de arquitetura técnica e de stack tecnológica.
- Cadastro público de Alunos.
- Exclusão física de Agendamentos, Mensalidades e Pagamentos.
- Alteração do Limite_Máximo_de_Recorrência pelo Administrador (previsto para o futuro; ver PEND-26).
- Qualquer funcionalidade não listada neste documento. Funcionalidades adicionais estão catalogadas como sugestões em `docs/requirements/BUSINESS-RULES.md` e dependem de aprovação.
