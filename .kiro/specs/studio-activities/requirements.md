# Requirements Document

## Introduction

Hoje cada Cliente do VittaNexo tem uma única agenda: uma grade semanal de horários liberados, uma lotação padrão e um limite semanal de aulas por Aluno. Esta especificação acrescenta uma camada de **Atividades** (por exemplo Pilates, Massagem, Depilação). Cada Atividade tem a própria grade de horários, a própria lotação e duração padrão e um **Responsável**, que é o Profissional que executa o atendimento.

Decisões aprovadas pelo usuário:

| ID | Decisão |
|---|---|
| E-1 | O Responsável vem de um cadastro de Profissionais, sem login. A Atividade tem um Responsável padrão e cada horário da grade pode ter outro. O mesmo Profissional não pode ter dois horários sobrepostos. |
| E-2 | O Aluno só agenda nas Atividades em que o Cliente o matriculou. Cada Matrícula tem a sua frequência semanal. A mensalidade do Aluno continua sendo um valor único. |
| E-3 | Cada Atividade tem lotação padrão e duração padrão. O horário da grade pode ter lotação própria, que tem prioridade. |
| E-4 | Um bloqueio de horário vale para o estúdio inteiro ou para uma única Atividade. |
| E-5 | A grade e os agendamentos existentes passam para uma Atividade "Pilates" em cada Cliente existente. Os Alunos atuais ficam matriculados nela com a frequência semanal que já têm. |
| E-6 | O Cliente cadastra Atividades, Profissionais e Matrículas no Portal. A grade de Horários, no Portal e no App, tem um seletor de Atividade. O Aluno escolhe a Atividade antes do dia e do horário. A agenda mostra a Atividade e o Responsável de cada aula. |

As regras atuais de agendamento continuam valendo onde esta especificação não diz o contrário: horário precisa estar liberado na grade, bloqueio por pendência financeira, o Cliente pode passar da lotação e do limite semanal, os agendamentos existentes nunca são cancelados automaticamente e os dados de cada Cliente ficam separados dos demais.

## Glossary

- **API**: backend do VittaNexo (ASP.NET Core .NET 10, EF Core, PostgreSQL).
- **Portal**: website do VittaNexo (React).
- **App**: aplicativo mobile do VittaNexo (Expo).
- **Cliente**: estúdio que assina o VittaNexo, com perfil `Client`.
- **Aluno**: pessoa atendida por um Cliente, com perfil `Student`.
- **Atividade**: serviço oferecido por um Cliente, com nome, descrição (opcional), Duração_Padrão, Lotação_Padrão, Responsável_Padrão (opcional) e situação ativa ou inativa.
- **Duração_Padrão**: duração sugerida, em minutos, para um novo horário da Atividade. Inteiro de 5 a 480.
- **Lotação_Padrão**: máximo de pessoas por horário da Atividade quando o horário não tem lotação própria. Inteiro de 1 a 500.
- **Profissional**: pessoa que executa atendimentos de um Cliente, com nome, telefone (opcional), e-mail (opcional) e situação ativa ou inativa. Não tem login.
- **Responsável_Padrão**: Profissional indicado na Atividade para os horários que não têm Responsável próprio.
- **Responsável**: Profissional que executa um horário. É o Responsável próprio do horário ou, sem ele, o Responsável_Padrão da Atividade. Pode não existir, e então aparece como "A definir".
- **Horário**: horário liberado da grade semanal (dia da semana, início, fim), que pertence a uma Atividade e pode ter lotação e Responsável próprios.
- **Lotação_do_Horário**: lotação própria do Horário ou, sem ela, a Lotação_Padrão da Atividade.
- **Matrícula**: vínculo entre um Aluno e uma Atividade, com Frequência_Semanal.
- **Frequência_Semanal**: número máximo de aulas por semana que o Aluno pode agendar em uma Atividade. Inteiro de 1 a 14.
- **Semana**: de segunda a domingo, no fuso America/Sao_Paulo.
- **Bloqueio**: período bloqueado num dia da semana, que vale para todas as Atividades do Cliente ou para uma Atividade escolhida.
- **Data_Atual**: data de hoje no fuso America/Sao_Paulo.
- **Aula_Futura**: agendamento não cancelado com data igual ou posterior à Data_Atual.

## Requirements

### Requirement 1: Cadastro de Atividades

**User Story:** Como Cliente, quero cadastrar as atividades do meu estúdio, para que cada uma tenha a sua própria agenda.

#### Acceptance Criteria

1. WHEN o Cliente cadastra uma Atividade com nome, Duração_Padrão e Lotação_Padrão válidos, THE API SHALL criar a Atividade ativa e vinculada ao Cliente.
2. IF o nome da Atividade está vazio ou tem mais de 100 caracteres, THEN THE API SHALL recusar a operação com status 400 e a mensagem "Informe o nome da atividade (até 100 caracteres)".
3. IF a Duração_Padrão está fora de 5 a 480 minutos, THEN THE API SHALL recusar a operação com status 400 e a mensagem "A duração padrão deve ficar entre 5 e 480 minutos".
4. IF a Lotação_Padrão está fora de 1 a 500, THEN THE API SHALL recusar a operação com status 400 e a mensagem "A lotação padrão deve ficar entre 1 e 500 pessoas".
5. IF já existe outra Atividade do mesmo Cliente com o mesmo nome, sem diferenciar maiúsculas, minúsculas e espaços nas pontas, THEN THE API SHALL recusar a operação com status 400 e a mensagem "Já existe uma atividade com este nome".
6. IF o Responsável_Padrão informado não é um Profissional ativo do Cliente, THEN THE API SHALL recusar a operação com status 400 e a mensagem "Escolha um profissional ativo".
7. WHEN o Cliente edita uma Atividade, THE API SHALL aplicar as mesmas validações dos critérios 1.2 a 1.6.
8. WHEN o Cliente desativa uma Atividade, THE API SHALL manter a Atividade, os Horários, as Matrículas e os agendamentos dela.
9. WHILE uma Atividade está inativa, THE API SHALL recusar novos agendamentos e novos Horários nessa Atividade com status 400 e a mensagem "Esta atividade está inativa".
10. WHEN o Cliente reativa uma Atividade, THE API SHALL voltar a aceitar agendamentos e Horários nessa Atividade.
11. THE API SHALL omitir qualquer operação de exclusão de Atividade.

### Requirement 2: Cadastro de Profissionais

**User Story:** Como Cliente, quero cadastrar os profissionais do estúdio, para indicar quem executa cada atendimento.

#### Acceptance Criteria

1. WHEN o Cliente cadastra um Profissional com nome válido, THE API SHALL criar o Profissional ativo e vinculado ao Cliente.
2. IF o nome do Profissional está vazio ou tem mais de 200 caracteres, THEN THE API SHALL recusar a operação com status 400 e a mensagem "Informe o nome do profissional (até 200 caracteres)".
3. IF o e-mail informado não tem formato de e-mail, THEN THE API SHALL recusar a operação com status 400 e a mensagem "Informe um e-mail válido".
4. IF já existe outro Profissional do mesmo Cliente com o mesmo nome, sem diferenciar maiúsculas, minúsculas e espaços nas pontas, THEN THE API SHALL recusar a operação com status 400 e a mensagem "Já existe um profissional com este nome".
5. IF o Cliente tenta desativar um Profissional que é Responsável_Padrão de uma Atividade ativa ou Responsável próprio de um Horário de Atividade ativa, THEN THE API SHALL recusar a desativação com status 400 e uma mensagem que lista essas Atividades e Horários.
6. WHEN o Cliente desativa um Profissional sem as vinculações do critério 2.5, THE API SHALL manter o Profissional e o histórico de agendamentos em que ele foi Responsável.
7. WHEN o Cliente reativa um Profissional, THE API SHALL permitir escolhê-lo novamente como Responsável.
8. THE API SHALL omitir qualquer operação de exclusão de Profissional.

### Requirement 3: Matrícula do Aluno em Atividades

**User Story:** Como Cliente, quero matricular cada aluno nas atividades que ele contratou, com a frequência de cada uma, para controlar o que ele pode agendar.

#### Acceptance Criteria

1. WHEN o Cliente cadastra ou edita um Aluno com uma lista de Matrículas, THE API SHALL substituir as Matrículas do Aluno pela lista enviada.
2. IF uma Matrícula informa Frequência_Semanal fora de 1 a 14, THEN THE API SHALL recusar a operação com status 400 e a mensagem "A frequência semanal deve ficar entre 1 e 14 aulas".
3. IF a lista de Matrículas repete a mesma Atividade, THEN THE API SHALL recusar a operação com status 400 e a mensagem "A mesma atividade aparece mais de uma vez".
4. IF uma Matrícula nova aponta para uma Atividade inativa ou de outro Cliente, THEN THE API SHALL recusar a operação com status 400 e a mensagem "Escolha uma atividade ativa".
5. WHEN o Cliente edita um Aluno, THE API SHALL manter as Matrículas já existentes em Atividades inativas que vierem na lista.
6. WHEN a API retorna os dados de um Aluno, THE API SHALL incluir cada Matrícula com o nome da Atividade, a Frequência_Semanal, as aulas agendadas na Semana atual e as aulas restantes na Semana atual.
7. WHEN o Cliente remove uma Matrícula, THE API SHALL manter as Aulas_Futuras do Aluno nessa Atividade.
8. WHILE o Cliente está no formulário de Aluno, THE Portal SHALL mostrar as Atividades ativas para matrícula, cada uma com o campo de Frequência_Semanal.

### Requirement 4: Grade de Horários por Atividade

**User Story:** Como Cliente, quero montar a grade semanal de cada atividade separadamente, com a lotação e o responsável de cada horário.

#### Acceptance Criteria

1. WHEN o Cliente cria um Horário, THE API SHALL exigir uma Atividade ativa do Cliente.
2. WHEN o Cliente abre o formulário de novo Horário, THE Portal SHALL sugerir o início na próxima hora cheia e o fim igual ao início mais a Duração_Padrão da Atividade escolhida.
3. WHEN o Cliente abre o formulário de novo Horário, THE App SHALL sugerir o início na próxima hora cheia e o fim igual ao início mais a Duração_Padrão da Atividade escolhida.
4. WHERE o Horário não tem lotação própria, THE API SHALL usar a Lotação_Padrão da Atividade como Lotação_do_Horário.
5. WHERE o Horário não tem Responsável próprio, THE API SHALL usar o Responsável_Padrão da Atividade como Responsável.
6. IF o Cliente cria ou edita um Horário que se sobrepõe a outro Horário da mesma Atividade no mesmo dia da semana, THEN THE API SHALL recusar a operação com status 400 e a mensagem com o Horário existente.
7. WHEN o Cliente cria um Horário que se sobrepõe a um Horário de outra Atividade, THE API SHALL aceitar o Horário se não houver conflito de Responsável.
8. IF o Cliente cria ou edita um Horário cujo Responsável já é Responsável de outro Horário sobreposto no mesmo dia da semana, em qualquer Atividade, THEN THE API SHALL recusar a operação com status 400 e uma mensagem com o nome do Profissional, a Atividade e o Horário em conflito.
9. IF o Cliente altera o Responsável_Padrão de uma Atividade e isso cria o conflito do critério 4.8 em algum Horário, THEN THE API SHALL recusar a alteração com status 400 e a mesma mensagem.
10. IF o Responsável próprio informado não é um Profissional ativo do Cliente, THEN THE API SHALL recusar a operação com status 400 e a mensagem "Escolha um profissional ativo".
11. WHEN o Cliente abre a grade de Horários, THE Portal SHALL mostrar a grade de uma Atividade por vez, escolhida num seletor de Atividade.
12. WHEN o Cliente abre a grade de Horários, THE App SHALL mostrar a grade de uma Atividade por vez, escolhida num seletor de Atividade.
13. WHEN a grade de uma Atividade é mostrada, THE Portal SHALL exibir em cada Horário a Lotação_do_Horário, o Responsável e as Aulas_Futuras.
14. THE API SHALL manter para os Horários de cada Atividade os avisos já existentes sobre aulas marcadas e dias acima da lotação.

### Requirement 5: Troca de Responsável

**User Story:** Como Cliente, quero trocar quem executa um horário, para que as aulas já marcadas passem para o novo profissional.

#### Acceptance Criteria

1. WHEN o Cliente altera o Responsável próprio de um Horário, THE API SHALL alterar o Responsável das Aulas_Futuras da mesma Atividade, no mesmo dia da semana e no mesmo intervalo do Horário.
2. WHEN o Cliente altera o Responsável_Padrão de uma Atividade, THE API SHALL alterar o Responsável das Aulas_Futuras dos Horários dessa Atividade que não têm Responsável próprio.
3. THE API SHALL manter o Responsável dos agendamentos com data anterior à Data_Atual e dos agendamentos cancelados.
4. WHEN o Cliente vai salvar uma troca de Responsável que afeta Aulas_Futuras, THE Portal SHALL informar quantas Aulas_Futuras passam para o novo Responsável e pedir confirmação.

### Requirement 6: Bloqueios por Atividade

**User Story:** Como Cliente, quero bloquear um período para o estúdio todo ou só para uma atividade, para refletir ausências de sala ou de profissional.

#### Acceptance Criteria

1. WHEN o Cliente cria um Bloqueio sem Atividade, THE API SHALL aplicar o Bloqueio a todas as Atividades do Cliente.
2. WHEN o Cliente cria um Bloqueio com uma Atividade, THE API SHALL aplicar o Bloqueio somente a essa Atividade.
3. IF o Bloqueio informa uma Atividade de outro Cliente, THEN THE API SHALL recusar a operação com status 400 e a mensagem "Escolha uma atividade do estúdio".
4. WHEN a API verifica se um Horário está bloqueado, THE API SHALL considerar os Bloqueios ativos do mesmo dia da semana, sobrepostos ao Horário, sem Atividade ou com a Atividade do Horário.

### Requirement 7: Agendamento por Atividade

**User Story:** Como Aluno, quero escolher a atividade e depois o dia e o horário, para agendar só no que eu contratei.

#### Acceptance Criteria

1. WHEN o Aluno consulta as próprias Atividades, THE API SHALL retornar as Atividades ativas em que ele tem Matrícula, com a Frequência_Semanal e as aulas restantes na Semana atual.
2. WHEN o Aluno consulta os horários de uma data, THE API SHALL exigir a Atividade e retornar somente os Horários dessa Atividade.
3. WHEN a API calcula as vagas de um Horário, THE API SHALL contar somente os agendamentos não cancelados da mesma Atividade sobrepostos ao Horário.
4. IF o Aluno tenta agendar numa Atividade em que não tem Matrícula, THEN THE API SHALL recusar a operação com status 400 e a mensagem "Você não está matriculado nesta atividade".
5. IF o Aluno tenta agendar numa Semana em que já tem, na mesma Atividade, agendamentos não cancelados em quantidade igual ou maior que a Frequência_Semanal da Matrícula, THEN THE API SHALL recusar a operação com status 400 e a mensagem "Limite semanal de {Atividade} ({N} aulas) atingido".
6. IF o agendamento informa um horário que não é Horário da Atividade informada, THEN THE API SHALL recusar a operação com status 400 e a mensagem "Este horário não está liberado na agenda".
7. IF o Aluno já tem agendamento não cancelado sobreposto ao horário pedido, em qualquer Atividade, THEN THE API SHALL recusar a operação com status 400 e a mensagem "O aluno já tem aula neste horário".
8. WHEN um agendamento é criado, THE API SHALL gravar no agendamento a Atividade e o Responsável do Horário naquele momento.
9. WHERE o agendamento é feito pelo Cliente, THE API SHALL dispensar a Matrícula, a Frequência_Semanal e a Lotação_do_Horário, mantendo as validações dos critérios 7.6 e 7.7.
10. WHEN o Aluno abre o agendamento, THE Portal SHALL pedir a Atividade antes do dia e do horário.
11. WHEN o Aluno abre o agendamento, THE App SHALL pedir a Atividade antes do dia e do horário.
12. IF o Aluno não tem Matrícula em nenhuma Atividade ativa, THEN THE Portal SHALL informar "Você ainda não está matriculado em nenhuma atividade. Fale com o seu estúdio." no lugar do agendamento.
13. IF o Aluno não tem Matrícula em nenhuma Atividade ativa, THEN THE App SHALL informar "Você ainda não está matriculado em nenhuma atividade. Fale com o seu estúdio." no lugar do agendamento.

### Requirement 8: Recorrência e transferência

**User Story:** Como Aluno, quero que a recorrência e a transferência respeitem a atividade, para não trocar de atendimento por engano.

#### Acceptance Criteria

1. WHEN um agendamento recorrente é criado, THE API SHALL exigir a Atividade e aplicar a cada ocorrência as regras do Requisito 7.
2. WHEN um agendamento é transferido, THE API SHALL manter a mesma Atividade e exigir um Horário dessa Atividade no novo dia e horário.
3. WHEN um agendamento é transferido, THE API SHALL gravar o Responsável do novo Horário.
4. WHEN um agendamento é transferido pelo Aluno para outra Semana, THE API SHALL aplicar o limite do critério 7.5 na nova Semana.

### Requirement 9: Exibição da Atividade e do Responsável

**User Story:** Como Aluno ou Cliente, quero ver em cada aula qual é a atividade e quem atende, para me organizar.

#### Acceptance Criteria

1. THE API SHALL incluir em cada agendamento retornado o identificador e o nome da Atividade e o identificador e o nome do Responsável.
2. WHEN um agendamento é mostrado na agenda, THE Portal SHALL exibir o nome da Atividade e o nome do Responsável, ou "A definir" quando não houver Responsável.
3. WHEN um agendamento é mostrado na agenda, THE App SHALL exibir o nome da Atividade e o nome do Responsável, ou "A definir" quando não houver Responsável.
4. WHEN o Cliente filtra a agenda geral por Atividade ou por Profissional, THE Portal SHALL mostrar somente os agendamentos que atendem aos filtros.
5. WHEN o Aluno abre a tela inicial, THE Portal SHALL mostrar, para cada Matrícula em Atividade ativa, as aulas agendadas e as restantes na Semana atual.
6. WHEN o Aluno abre a tela inicial, THE App SHALL mostrar, para cada Matrícula em Atividade ativa, as aulas agendadas e as restantes na Semana atual.

### Requirement 10: Acesso e separação dos dados

**User Story:** Como Cliente, quero que as minhas atividades e profissionais fiquem só no meu estúdio.

#### Acceptance Criteria

1. THE API SHALL associar cada Atividade, Profissional e Matrícula a exatamente um Cliente e aplicar a elas a separação de dados por Cliente já existente.
2. IF um Cliente ou Aluno informa o identificador de uma Atividade, Profissional ou Matrícula de outro Cliente, THEN THE API SHALL responder como registro inexistente.
3. THE API SHALL permitir o cadastro e a edição de Atividades, Profissionais e Matrículas somente ao perfil `Client`.
4. THE API SHALL permitir ao perfil `Student` somente a consulta das próprias Atividades com Matrícula e dos Horários dessas Atividades.
5. THE API SHALL recusar ao perfil `Admin` as operações de Atividades, Profissionais e Matrículas com status 403.

### Requirement 11: Telas do Cliente

**User Story:** Como Cliente, quero telas simples para atividades e profissionais, para manter a agenda sem ajuda técnica.

#### Acceptance Criteria

1. WHILE o Cliente está autenticado, THE Portal SHALL mostrar no menu os itens Atividades e Profissionais.
2. WHEN o Cliente abre a tela de Atividades, THE Portal SHALL listar as Atividades com nome, Duração_Padrão, Lotação_Padrão, Responsável_Padrão, quantidade de Horários, quantidade de Alunos matriculados e situação.
3. WHEN o Cliente abre a tela de Profissionais, THE Portal SHALL listar os Profissionais com nome, contato, Atividades em que é Responsável e situação.
4. WHEN o Cliente desativa uma Atividade, THE Portal SHALL pedir confirmação informando que novos agendamentos ficam bloqueados e as Aulas_Futuras continuam valendo.
5. WHILE o Cliente não tem nenhuma Atividade ativa, THE Portal SHALL mostrar na grade de Horários um aviso com o atalho para cadastrar uma Atividade.
6. THE App SHALL manter o cadastro de Atividades, Profissionais e Matrículas somente no Portal.

### Requirement 12: Migração dos dados existentes

**User Story:** Como Cliente que já usa o VittaNexo, quero que a minha agenda atual continue funcionando depois da mudança.

#### Acceptance Criteria

1. WHEN a migração é aplicada, THE API SHALL criar para cada Cliente existente a Atividade "Pilates" ativa, com Duração_Padrão de 60 minutos, Lotação_Padrão igual à lotação padrão atual do Cliente e sem Responsável_Padrão.
2. WHEN a migração é aplicada, THE API SHALL vincular à Atividade "Pilates" do Cliente todos os Horários, agendamentos e séries de agendamento existentes desse Cliente.
3. WHEN a migração é aplicada, THE API SHALL manter todos os Bloqueios existentes valendo para todas as Atividades.
4. WHEN a migração é aplicada, THE API SHALL criar para cada Aluno existente uma Matrícula na Atividade "Pilates" do Cliente, com a Frequência_Semanal igual à frequência semanal atual do Aluno, limitada a 1 a 14.
5. WHEN a migração é aplicada, THE API SHALL manter a quantidade de Horários, agendamentos, séries, Bloqueios e Alunos de cada Cliente.
6. WHERE a criação de dados de demonstração está ligada, THE API SHALL garantir a Atividade "Pilates" do Studio Demo e a Matrícula do `usuarioteste` nela.

### Requirement 13: Auditoria

**User Story:** Como Cliente, quero o histórico das mudanças de atividades, profissionais e matrículas, para entender alterações na agenda.

#### Acceptance Criteria

1. WHEN uma Atividade ou um Profissional é cadastrado, editado, desativado ou reativado, THE API SHALL registrar no log de auditoria o autor, o registro, a operação, os valores anteriores e os novos.
2. WHEN as Matrículas de um Aluno são alteradas, THE API SHALL registrar no log de auditoria o autor, o Aluno, as Matrículas anteriores e as novas.
3. WHEN uma troca de Responsável altera Aulas_Futuras, THE API SHALL registrar no log de auditoria o autor, o Horário ou a Atividade, o Responsável anterior, o novo e a quantidade de Aulas_Futuras alteradas.
