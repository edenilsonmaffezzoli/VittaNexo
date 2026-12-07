# Requirements Document

## Introduction

Hoje o VittaNexo tem dois perfis: o Administrador, que é dono de um único estúdio, e o Aluno. Esta especificação transforma o sistema em uma plataforma com três perfis:

- **ADM**: dono da plataforma. Cadastra e gerencia os Clientes e acompanha a situação financeira de cada um com o VittaNexo, em um painel com gráficos no Portal.
- **Cliente**: estúdio ou profissional que assina o VittaNexo. Faz tudo o que o Administrador faz hoje (alunos, agenda, horários liberados, mensalidades dos alunos), vendo somente os próprios dados.
- **Aluno**: pertence a um único Cliente. Continua agendando aulas e consultando mensalidades.

O Cliente cadastra os Alunos com uma senha provisória e pode redefinir a senha de um Aluno. Em ambos os casos, o Aluno é obrigado a criar uma senha nova no primeiro login. A mesma regra vale para o Cliente quando o ADM cria ou redefine a senha dele.

Decisões aprovadas pelo usuário nesta especificação:

| ID | Decisão |
|---|---|
| D-1 | Os dados de cada Cliente ficam separados dos dados dos demais Clientes. O ADM cuida só dos Clientes e não opera alunos, agenda ou mensalidades de alunos. |
| D-2 | O ADM usa somente o Portal. O Cliente e o Aluno usam o Portal e o App. |
| D-3 | Cada Cliente tem valor do plano e dia de vencimento. O ADM registra os pagamentos manualmente, sem cobrança automática. |
| D-4 | Mensalidade da plataforma atrasada apenas sinaliza no Portal do ADM e avisa o Cliente. Não bloqueia o Cliente nem os Alunos. |
| D-5 | O Limite_de_Alunos conta os Alunos ativos. No limite, o Cliente não cadastra nem reativa Alunos. |
| D-6 | O Cliente digita a Senha_Provisória no cadastro e na redefinição do Aluno. O ADM faz o mesmo com o Cliente. Toda Senha_Provisória exige Troca_Obrigatória_de_Senha no primeiro login. |
| D-7 | Um login por Cliente no MVP. |
| D-8 | O usuário `usuarioadm` existente passa a ser o ADM. Os alunos, horários, bloqueios e agendamentos existentes passam a pertencer a um Cliente de demonstração ("Studio Demo"). |

Esta especificação substitui, para a criação de conta, a redefinição de senha e a troca obrigatória, os Requisitos 1, 13 e 14 da especificação `integrated-authentication`, que ainda não foi implementada. Os demais requisitos daquela especificação (refresh token, sessões, bloqueio por tentativas) continuam fora deste escopo.

## Glossary

- **API**: backend do VittaNexo (ASP.NET Core .NET 10, EF Core, PostgreSQL).
- **Portal**: website do VittaNexo (React, Vite), publicado no GitHub Pages.
- **App**: aplicativo mobile do VittaNexo (Expo, React Native).
- **ADM**: Usuário com perfil de dono da plataforma. Corresponde ao perfil `Admin` da API.
- **Cliente**: estúdio ou profissional que assina o VittaNexo. Tem um único Usuário com perfil `Client`.
- **Aluno**: pessoa atendida por um Cliente. Tem um Usuário com perfil `Student` e pertence a exatamente um Cliente.
- **Usuário**: credencial de acesso (nome de usuário e hash de senha) com um perfil: `Admin`, `Client` ou `Student`.
- **Dados_do_Cliente**: nome fantasia, razão social (opcional), CPF ou CNPJ (opcional), nome do responsável, e-mail, telefone, cidade e UF (opcionais), observações (opcional), Limite_de_Alunos, Valor_do_Plano e Dia_de_Vencimento.
- **Limite_de_Alunos**: número máximo de Alunos ativos de um Cliente, inteiro de 1 a 10000.
- **Alunos_Ativos**: quantidade de Alunos de um Cliente com situação ativa.
- **Valor_do_Plano**: valor mensal, em reais, que o Cliente paga ao VittaNexo. Maior ou igual a zero.
- **Dia_de_Vencimento**: dia do mês (1 a 28) em que vence a Mensalidade_da_Plataforma.
- **Mensalidade_da_Plataforma**: cobrança mensal de um Cliente pelo uso do VittaNexo, identificada por Cliente, ano e mês, com valor e data de vencimento.
- **Data_Atual**: data de hoje no fuso America/Sao_Paulo.
- **Situação_da_Mensalidade**: `Paga` quando a Mensalidade_da_Plataforma tem pagamento registrado; `Atrasada` quando não tem pagamento e a data de vencimento é anterior à Data_Atual; `Em_Aberto` nos demais casos.
- **Situação_Financeira**: situação de um Cliente com o VittaNexo. `Atrasado` quando há ao menos uma Mensalidade_da_Plataforma Atrasada; `Em_Aberto` quando não há Atrasada e há ao menos uma Em_Aberto com vencimento no mês da Data_Atual ou antes; `Em_Dia` nos demais casos.
- **Cliente_Inativo**: Cliente desativado pelo ADM.
- **Senha_Provisória**: senha definida pelo ADM para um Cliente, ou pelo Cliente para um Aluno, no cadastro ou na redefinição. Tem de 6 a 100 caracteres.
- **Troca_Obrigatória_de_Senha**: estado de um Usuário que precisa criar uma senha nova antes de usar o sistema.
- **Senha_Nova**: senha criada pelo próprio Usuário. Tem de 8 a 100 caracteres e é diferente da senha atual.
- **Painel_do_ADM**: tela inicial do ADM no Portal, com indicadores e gráficos.
- **Período_do_Painel**: quantidade de meses mostrada nos gráficos do Painel_do_ADM: 6 ou 12 meses, terminando no mês da Data_Atual.

## Requirements

### Requirement 1: Perfis e separação dos dados por Cliente

**User Story:** Como Cliente, quero que só eu veja os meus alunos, agendas e mensalidades, para que os dados do meu estúdio fiquem protegidos dos outros Clientes.

#### Acceptance Criteria

1. THE API SHALL associar cada Aluno, horário liberado, bloqueio de horário, agendamento, série de agendamentos e mensalidade de Aluno a exatamente um Cliente.
2. WHEN um Cliente consulta ou altera Alunos, agendamentos, horários liberados, bloqueios de horário ou mensalidades de Alunos, THE API SHALL considerar somente os registros do próprio Cliente.
3. WHEN um Aluno consulta agendamentos, horários do dia ou mensalidades, THE API SHALL considerar somente os registros do Cliente ao qual o Aluno pertence.
4. IF um Cliente ou Aluno informa o identificador de um registro de outro Cliente, THEN THE API SHALL responder com status 404, sem revelar que o registro existe.
5. WHEN a API calcula a lotação de um horário liberado, THE API SHALL contar somente os agendamentos de Alunos do mesmo Cliente.
6. THE API SHALL permitir as operações de Alunos, agendamentos, horários liberados, bloqueios de horário e mensalidades de Alunos somente ao perfil `Client`, além das operações do próprio Aluno já existentes.
7. IF o ADM chama uma operação de Alunos, agendamentos, horários liberados, bloqueios de horário ou mensalidades de Alunos, THEN THE API SHALL responder com status 403.
8. THE API SHALL permitir as operações de gestão de Clientes e de Mensalidade_da_Plataforma somente ao perfil `Admin`.

### Requirement 2: Cadastro e edição de Clientes pelo ADM

**User Story:** Como ADM, quero cadastrar Clientes com os dados básicos, o limite de alunos e o plano, para liberar o VittaNexo para um novo estúdio.

#### Acceptance Criteria

1. WHEN o ADM cadastra um Cliente com Dados_do_Cliente válidos, nome de usuário e Senha_Provisória, THE API SHALL criar o Cliente e um Usuário com perfil `Client` vinculado a ele, armazenando somente o hash da senha.
2. WHEN a API cria o Usuário de um Cliente, THE API SHALL marcar esse Usuário com Troca_Obrigatória_de_Senha.
3. IF o cadastro de um Cliente não informa nome fantasia, nome do responsável, e-mail, Limite_de_Alunos, Valor_do_Plano ou Dia_de_Vencimento, THEN THE API SHALL recusar o cadastro com status 400 e a mensagem do campo faltante.
4. IF o cadastro ou a edição de um Cliente informa Limite_de_Alunos, Valor_do_Plano ou Dia_de_Vencimento fora dos intervalos do Glossário, THEN THE API SHALL recusar a operação com status 400 e a mensagem do campo inválido.
5. IF o nome de usuário informado já pertence a outro Usuário, THEN THE API SHALL recusar a operação com status 400 e a mensagem "Nome de usuário já está em uso".
6. WHEN o ADM edita os Dados_do_Cliente, THE API SHALL salvar os novos valores sem alterar o Usuário nem a senha do Cliente.
7. WHEN o ADM cadastra um Cliente, THE API SHALL gerar a Mensalidade_da_Plataforma do mês da Data_Atual para esse Cliente.
8. WHEN o ADM altera o Valor_do_Plano ou o Dia_de_Vencimento, THE API SHALL aplicar os novos valores somente às Mensalidades_da_Plataforma geradas depois da alteração.

### Requirement 3: Ativação e desativação de Clientes

**User Story:** Como ADM, quero desativar um Cliente que encerrou o contrato, para impedir o acesso sem apagar o histórico.

#### Acceptance Criteria

1. WHEN o ADM desativa um Cliente, THE API SHALL marcar o Cliente como Cliente_Inativo e manter todos os registros dele.
2. IF o Usuário de um Cliente_Inativo tenta entrar, THEN THE API SHALL recusar o login com status 403 e a mensagem "Acesso do cliente desativado. Fale com o suporte do VittaNexo".
3. IF um Aluno de um Cliente_Inativo tenta entrar, THEN THE API SHALL recusar o login com status 403 e a mensagem "Acesso desativado. Fale com o seu estúdio".
4. IF uma requisição autenticada vem de um Cliente_Inativo ou de um Aluno de um Cliente_Inativo, THEN THE API SHALL recusar a requisição com status 403.
5. WHEN o ADM reativa um Cliente_Inativo, THE API SHALL restaurar o acesso do Cliente e dos Alunos ativos dele.
6. THE API SHALL manter a geração de Mensalidades_da_Plataforma somente para Clientes ativos.

### Requirement 4: Limite de alunos por Cliente

**User Story:** Como ADM, quero definir quantos alunos cada Cliente pode ter, para vender planos de tamanhos diferentes.

#### Acceptance Criteria

1. IF o Cliente tenta cadastrar um Aluno quando Alunos_Ativos é igual ou maior que o Limite_de_Alunos, THEN THE API SHALL recusar o cadastro com status 400 e a mensagem "Limite de alunos do plano atingido".
2. IF o Cliente tenta reativar um Aluno quando Alunos_Ativos é igual ou maior que o Limite_de_Alunos, THEN THE API SHALL recusar a reativação com status 400 e a mensagem "Limite de alunos do plano atingido".
3. WHEN o ADM reduz o Limite_de_Alunos para um valor menor que Alunos_Ativos, THE API SHALL salvar o novo limite e manter todos os Alunos ativos.
4. WHEN o ADM tenta salvar um Limite_de_Alunos menor que Alunos_Ativos, THE Portal SHALL avisar quantos Alunos estão ativos e pedir confirmação antes de salvar.
5. WHILE o Cliente está na tela de Alunos, THE Portal SHALL mostrar Alunos_Ativos e o Limite_de_Alunos.
6. WHILE Alunos_Ativos é igual ou maior que o Limite_de_Alunos, THE Portal SHALL desativar o botão de novo Aluno e informar que o limite do plano foi atingido.

### Requirement 5: Mensalidade da plataforma

**User Story:** Como ADM, quero registrar os pagamentos de cada Cliente, para acompanhar quem está em dia com o VittaNexo.

#### Acceptance Criteria

1. THE API SHALL manter no máximo uma Mensalidade_da_Plataforma por Cliente, ano e mês.
2. WHEN o Portal do ADM é aberto, THE API SHALL gerar a Mensalidade_da_Plataforma do mês da Data_Atual para cada Cliente ativo que ainda não a tem, com o Valor_do_Plano e o Dia_de_Vencimento vigentes.
3. WHEN a API gera uma Mensalidade_da_Plataforma, THE API SHALL definir a data de vencimento como o Dia_de_Vencimento do ano e mês da Mensalidade_da_Plataforma.
4. THE API SHALL calcular a Situação_da_Mensalidade a cada consulta, a partir do pagamento registrado, da data de vencimento e da Data_Atual.
5. WHEN o ADM registra o pagamento de uma Mensalidade_da_Plataforma com data, valor pago e forma de pagamento, THE API SHALL salvar o pagamento e a Situação_da_Mensalidade passa a ser `Paga`.
6. IF o ADM registra pagamento em uma Mensalidade_da_Plataforma que já está `Paga`, THEN THE API SHALL recusar a operação com status 400 e a mensagem "Mensalidade já está paga".
7. IF o pagamento informa valor pago menor ou igual a zero ou data posterior à Data_Atual, THEN THE API SHALL recusar a operação com status 400 e a mensagem do campo inválido.
8. WHEN o ADM desfaz o pagamento de uma Mensalidade_da_Plataforma, THE API SHALL remover o pagamento registrado e recalcular a Situação_da_Mensalidade.
9. THE API SHALL calcular a Situação_Financeira de cada Cliente a partir das Situações_da_Mensalidade dele.

### Requirement 6: Aviso de atraso ao Cliente

**User Story:** Como Cliente, quero saber quando a minha mensalidade do VittaNexo está atrasada, para regularizar sem ser surpreendido.

#### Acceptance Criteria

1. WHEN o Cliente consulta a própria conta, THE API SHALL retornar a Situação_Financeira, as Mensalidades_da_Plataforma em aberto ou atrasadas, Alunos_Ativos e o Limite_de_Alunos.
2. WHILE a Situação_Financeira do Cliente é `Atrasado`, THE Portal SHALL mostrar ao Cliente um aviso com o mês e o valor de cada Mensalidade_da_Plataforma atrasada.
3. WHILE a Situação_Financeira do Cliente é `Atrasado`, THE App SHALL mostrar ao Cliente um aviso com o mês e o valor de cada Mensalidade_da_Plataforma atrasada.
4. WHILE a Situação_Financeira do Cliente é `Atrasado`, THE API SHALL manter liberadas todas as operações do Cliente e dos Alunos dele.
5. THE API SHALL omitir para os Alunos qualquer informação da Situação_Financeira do Cliente.

### Requirement 7: Painel do ADM com indicadores e gráficos

**User Story:** Como ADM, quero ver num painel a receita, os atrasos e o uso de cada Cliente, para decidir rapidamente quem cobrar e quem pode precisar de um plano maior.

#### Acceptance Criteria

1. WHEN o ADM abre o Painel_do_ADM, THE Portal SHALL mostrar a quantidade de Clientes ativos, o valor recebido no mês da Data_Atual, o valor previsto no mês da Data_Atual, o valor em atraso e a quantidade de Clientes com Situação_Financeira `Atrasado`.
2. WHEN o ADM abre o Painel_do_ADM, THE Portal SHALL mostrar um gráfico de barras com o valor previsto e o valor recebido de cada mês do Período_do_Painel.
3. WHEN o ADM troca o Período_do_Painel, THE Portal SHALL atualizar o gráfico de receita sem recarregar a página.
4. WHEN o ADM abre o Painel_do_ADM, THE Portal SHALL mostrar um gráfico com a quantidade de Clientes ativos em cada Situação_Financeira.
5. WHEN o ADM abre o Painel_do_ADM, THE Portal SHALL mostrar o uso do Limite_de_Alunos dos Clientes ativos, ordenado do maior percentual de uso para o menor.
6. WHEN o ADM abre o Painel_do_ADM, THE Portal SHALL listar os Clientes com Situação_Financeira `Atrasado`, com o valor atrasado e os dias de atraso da Mensalidade_da_Plataforma mais antiga.
7. WHEN o ADM seleciona um Cliente no Painel_do_ADM, THE Portal SHALL abrir os detalhes desse Cliente.
8. THE API SHALL calcular o valor previsto de um mês como a soma dos valores das Mensalidades_da_Plataforma desse mês, e o valor recebido como a soma dos valores pagos registrados nas Mensalidades_da_Plataforma desse mês.
9. THE API SHALL calcular o valor em atraso como a soma dos valores das Mensalidades_da_Plataforma com Situação_da_Mensalidade `Atrasada`.

### Requirement 8: Gestão de Clientes no Portal

**User Story:** Como ADM, quero listar, filtrar e abrir os Clientes, para cuidar de cada um sem procurar em planilhas.

#### Acceptance Criteria

1. WHEN o ADM abre a tela de Clientes, THE Portal SHALL listar os Clientes com nome fantasia, responsável, Alunos_Ativos e Limite_de_Alunos, Valor_do_Plano, Situação_Financeira e situação ativa ou inativa.
2. WHEN o ADM digita na busca da tela de Clientes, THE Portal SHALL mostrar somente os Clientes cujo nome fantasia, responsável, e-mail ou nome de usuário contém o texto digitado, sem diferenciar maiúsculas de minúsculas.
3. WHEN o ADM filtra por Situação_Financeira ou por situação ativa ou inativa, THE Portal SHALL mostrar somente os Clientes que atendem aos filtros escolhidos.
4. WHEN o ADM abre os detalhes de um Cliente, THE Portal SHALL mostrar os Dados_do_Cliente, o nome de usuário, Alunos_Ativos e o Limite_de_Alunos, a Situação_Financeira e o histórico de Mensalidades_da_Plataforma do mais recente para o mais antigo.
5. WHEN o ADM abre os detalhes de um Cliente, THE Portal SHALL oferecer as ações de editar, desativar ou reativar, redefinir senha, registrar pagamento e desfazer pagamento.
6. WHEN o ADM desativa um Cliente, THE Portal SHALL pedir confirmação informando que o Cliente e os Alunos dele perdem o acesso.
7. WHEN o ADM desfaz um pagamento, THE Portal SHALL pedir confirmação antes de enviar a operação.

### Requirement 9: Cadastro de Alunos pelo Cliente com senha provisória

**User Story:** Como Cliente, quero cadastrar meus alunos com uma senha provisória, para que eles criem a própria senha no primeiro acesso.

#### Acceptance Criteria

1. WHEN o Cliente cadastra um Aluno com os dados do Aluno, nome de usuário e Senha_Provisória válidos, THE API SHALL criar o Aluno vinculado ao Cliente e um Usuário com perfil `Student`, armazenando somente o hash da senha.
2. WHEN a API cria o Usuário de um Aluno, THE API SHALL marcar esse Usuário com Troca_Obrigatória_de_Senha.
3. IF a Senha_Provisória tem menos de 6 ou mais de 100 caracteres, THEN THE API SHALL recusar a operação com status 400 e a mensagem "A senha provisória deve ter de 6 a 100 caracteres".
4. WHEN o Cliente abre o cadastro de Aluno, THE Portal SHALL rotular o campo de senha como "Senha provisória" e informar que o Aluno vai criar a própria senha no primeiro acesso.

### Requirement 10: Redefinição de senha do Aluno pelo Cliente

**User Story:** Como Cliente, quero redefinir a senha de um aluno que esqueceu a dele, para que ele volte a entrar sem depender de e-mail.

#### Acceptance Criteria

1. WHEN o Cliente redefine a senha de um Aluno com uma Senha_Provisória válida, THE API SHALL substituir o hash da senha do Usuário do Aluno.
2. WHEN a API redefine a senha de um Aluno, THE API SHALL marcar o Usuário do Aluno com Troca_Obrigatória_de_Senha.
3. WHEN a API redefine a senha de um Aluno, THE API SHALL invalidar os tokens emitidos antes da redefinição para esse Usuário.
4. WHEN o Cliente escolhe redefinir a senha de um Aluno na tela de Alunos, THE Portal SHALL pedir a Senha_Provisória e confirmar o nome do Aluno antes de enviar.
5. WHEN a redefinição é concluída, THE Portal SHALL informar que o Aluno deve entrar com a Senha_Provisória e criar uma senha nova.

### Requirement 11: Redefinição de senha do Cliente pelo ADM

**User Story:** Como ADM, quero redefinir a senha de um Cliente que perdeu o acesso, para que ele volte a usar o VittaNexo.

#### Acceptance Criteria

1. WHEN o ADM redefine a senha de um Cliente com uma Senha_Provisória válida, THE API SHALL substituir o hash da senha do Usuário do Cliente.
2. WHEN a API redefine a senha de um Cliente, THE API SHALL marcar o Usuário do Cliente com Troca_Obrigatória_de_Senha.
3. WHEN a API redefine a senha de um Cliente, THE API SHALL invalidar os tokens emitidos antes da redefinição para esse Usuário.

### Requirement 12: Troca obrigatória de senha no primeiro acesso

**User Story:** Como Aluno ou Cliente, quero criar a minha própria senha no primeiro acesso, para que só eu conheça a senha da minha conta.

#### Acceptance Criteria

1. WHEN um Usuário com Troca_Obrigatória_de_Senha entra com a senha correta, THE API SHALL retornar o token com a indicação de Troca_Obrigatória_de_Senha.
2. WHILE o Usuário está com Troca_Obrigatória_de_Senha, THE API SHALL permitir somente a troca da própria senha e recusar as demais operações autenticadas com status 403 e o código `TROCA_DE_SENHA_OBRIGATORIA`.
3. WHEN o Usuário envia a senha atual correta e uma Senha_Nova válida, THE API SHALL substituir o hash da senha, retirar a Troca_Obrigatória_de_Senha e retornar um token novo sem essa indicação.
4. IF a senha atual informada está incorreta, THEN THE API SHALL recusar a troca com status 400 e a mensagem "Senha atual incorreta".
5. IF a Senha_Nova tem menos de 8 ou mais de 100 caracteres, THEN THE API SHALL recusar a troca com status 400 e a mensagem "A nova senha deve ter de 8 a 100 caracteres".
6. IF a Senha_Nova é igual à senha atual, THEN THE API SHALL recusar a troca com status 400 e a mensagem "A nova senha deve ser diferente da atual".
7. WHEN o login indica Troca_Obrigatória_de_Senha, THE Portal SHALL abrir a tela de criação de senha nova e impedir o acesso às demais telas até a troca.
8. WHEN o login indica Troca_Obrigatória_de_Senha, THE App SHALL abrir a tela de criação de senha nova e impedir o acesso às demais telas até a troca.
9. WHEN o Usuário digita a Senha_Nova na tela de criação de senha, THE Portal SHALL exigir a confirmação da Senha_Nova igual à primeira digitação antes de enviar.
10. WHEN o Usuário digita a Senha_Nova na tela de criação de senha, THE App SHALL exigir a confirmação da Senha_Nova igual à primeira digitação antes de enviar.
11. WHEN a troca é concluída, THE Portal SHALL levar o Usuário à tela inicial do seu perfil.
12. WHEN a troca é concluída, THE App SHALL levar o Usuário à tela inicial do seu perfil.
13. WHILE a tela de criação de senha nova está aberta, THE Portal SHALL oferecer a opção de sair da conta.
14. WHILE a tela de criação de senha nova está aberta, THE App SHALL oferecer a opção de sair da conta.

### Requirement 13: Troca voluntária de senha

**User Story:** Como Usuário, quero trocar a minha senha quando quiser, para manter a conta segura.

#### Acceptance Criteria

1. WHEN o Usuário escolhe "Alterar senha" no Perfil, THE Portal SHALL abrir o formulário com senha atual, Senha_Nova e confirmação.
2. WHEN o Usuário escolhe "Alterar senha" no Perfil, THE App SHALL abrir o formulário com senha atual, Senha_Nova e confirmação.
3. WHEN a troca voluntária é enviada, THE API SHALL aplicar as mesmas validações dos critérios 12.3 a 12.6.

### Requirement 14: Acesso por perfil no Portal e no App

**User Story:** Como usuário de qualquer perfil, quero ver só as telas do meu perfil, para não me perder em funções que não são minhas.

#### Acceptance Criteria

1. WHILE o ADM está autenticado, THE Portal SHALL mostrar no menu somente Painel, Clientes e Perfil.
2. WHILE o Cliente está autenticado, THE Portal SHALL mostrar no menu Painel, Agenda geral, Horários, Alunos, Financeiro e Perfil.
3. WHILE o Aluno está autenticado, THE Portal SHALL mostrar no menu Início, Minha agenda, Mensalidades e Perfil.
4. WHILE o Cliente está autenticado, THE App SHALL mostrar as abas Início, Agenda, Horários, Mensalidades e Perfil.
5. IF o ADM entra no App, THEN THE App SHALL informar que o ADM usa o Portal e encerrar a sessão.
6. IF um usuário abre o endereço de uma tela de outro perfil no Portal, THEN THE Portal SHALL levá-lo à tela inicial do próprio perfil.

### Requirement 15: Migração dos dados existentes

**User Story:** Como ADM, quero que os dados atuais continuem funcionando depois da mudança, para não perder alunos, horários nem agendamentos.

#### Acceptance Criteria

1. WHEN a migração é aplicada a um banco que já tem Alunos, horários liberados ou bloqueios de horário, THE API SHALL criar o Cliente "Studio Demo" e vincular a ele todos esses registros.
2. WHEN a migração é aplicada, THE API SHALL copiar a lotação padrão de horários existente para o Cliente "Studio Demo".
3. WHEN a migração é aplicada, THE API SHALL manter o perfil `Admin` do Usuário `usuarioadm`, que passa a ser o ADM.
4. WHERE a criação de dados de demonstração está ligada, THE API SHALL garantir o Usuário `clientedemo` com perfil `Client`, vinculado ao Cliente "Studio Demo".
5. WHEN a migração é aplicada, THE API SHALL manter sem Troca_Obrigatória_de_Senha os Usuários que já existiam.

### Requirement 16: Auditoria das ações do ADM e do Cliente

**User Story:** Como ADM, quero o histórico das mudanças em Clientes, pagamentos e senhas, para esclarecer dúvidas e corrigir erros.

#### Acceptance Criteria

1. WHEN o ADM cadastra, edita, desativa ou reativa um Cliente, THE API SHALL registrar no log de auditoria o autor, o Cliente, a operação, os valores anteriores e os novos.
2. WHEN o ADM registra ou desfaz o pagamento de uma Mensalidade_da_Plataforma, THE API SHALL registrar no log de auditoria o autor, a Mensalidade_da_Plataforma e os valores anteriores e novos.
3. WHEN uma senha é redefinida ou trocada, THE API SHALL registrar no log de auditoria o autor, o Usuário afetado e a data e hora, sem registrar a senha nem o hash.
