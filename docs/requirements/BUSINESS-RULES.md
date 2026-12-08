# VittaNexo MVP: Regras de Negócio

**Fase:** Requisitos (aguardando aprovação do usuário)
**Documentos relacionados:** `.kiro/specs/vittanexo-mvp/requirements.md`, `docs/requirements/MVP-SCOPE.md`, `docs/requirements/USER-JOURNEYS.md`

## 1. Como ler este documento

Este documento separa o que já foi decidido do que ainda precisa de resposta. Nenhuma regra da seção 4 ou sugestão da seção 5 será implementada antes de aprovação explícita.

| Categoria | Prefixo | Significado | Entra no MVP? |
|---|---|---|---|
| Regra aprovada | `RN-nn` | Decisão já aprovada pelo usuário (PROMPT 01 e contexto do roadmap). | Sim, obrigatória |
| Regra derivada | `RD-nn` | Interpretação necessária para tornar uma regra aprovada testável. Precisa de confirmação. | Sim, se confirmada |
| Regra não definida | `PEND-nn` | Lacuna de negócio sem decisão. Contém perguntas objetivas. | Depende da resposta |
| Sugestão | `SUG-nn` | Ideia opcional que não foi solicitada. | Não, até aprovação |

Cada pergunta traz uma **sugestão provisória**. Ela só indica um caminho possível e não vale como decisão. Se a sugestão servir, a resposta pode ser "aceito PEND-nn". Se não servir, a resposta vale o que o usuário escrever.

## 2. Regras aprovadas (OBRIGATÓRIAS)

### 2.1 Perfis e acesso

| ID | Regra | Origem |
|---|---|---|
| RN-01 | O sistema possui dois perfis: Aluno e Administrador. | PROMPT 01 |
| RN-02 | Credenciais iniciais: Aluno `usuarioteste` / `senhateste`; Administrador `usuarioadm` / `senhaadm`. Valem exclusivamente em desenvolvimento e demonstração. | PROMPT 01 |
| RN-03 | Não existe cadastro público. Contas de Aluno são criadas pelo Administrador. | Contexto do roadmap |
| RN-04 | O Aluno consulta apenas os próprios dados e agendamentos. O Administrador consulta e modifica os de todos. | PROMPT 01 |

### 2.2 Agendamento

| ID | Regra | Origem |
|---|---|---|
| RN-05 | O Aluno só pode visualizar e modificar os próprios agendamentos. | PROMPT 01 |
| RN-06 | O Administrador pode visualizar e modificar todos os agendamentos. | PROMPT 01 |
| RN-07 | O Administrador não possui limite semanal. | PROMPT 01 |
| RN-08 | O Aluno possui frequência semanal configurada individualmente. | PROMPT 01 |
| RN-09 | O sistema impede o Aluno de ultrapassar a frequência semanal. | PROMPT 01 |
| RN-10 | Cancelamentos e transferências respeitam as regras de frequência. | PROMPT 01 |
| RN-11 | O sistema não permite agendamentos conflitantes. | PROMPT 01 |
| RN-12 | O sistema não permite agendamentos em horários bloqueados. | PROMPT 01 |
| RN-13 | O sistema registra todas as operações relevantes. | PROMPT 01 |
| RN-14 | O Aluno pode consultar a própria frequência semanal contratada. | PROMPT 01 |

### 2.3 Recorrência

| ID | Regra | Origem |
|---|---|---|
| RN-15 | O agendamento pode ser único ou recorrente. | PROMPT 01 |
| RN-16 | A repetição da recorrência é semanal. | PROMPT 01 |
| RN-17 | O período da recorrência vai de 1 a 12 meses. | PROMPT 01 |
| RN-18 | O limite máximo de 12 meses será configurável futuramente pelo Administrador. | PROMPT 01 |
| RN-19 | Cada ocorrência é verificada individualmente. | PROMPT 01 |
| RN-20 | O sistema não cria ocorrências com conflito ou com limite excedido. | PROMPT 01 |
| RN-21 | O sistema informa quais datas não foram criadas e os respectivos motivos. | PROMPT 01 |
| RN-22 | É possível cancelar uma ocorrência individual sem cancelar a série. | PROMPT 01 |

### 2.4 Mensalidades e situação financeira

| ID | Regra | Origem |
|---|---|---|
| RN-23 | Cada Aluno possui um dia de vencimento. O padrão inicial é o dia 10. | PROMPT 01 |
| RN-24 | O Administrador define, por Aluno, a frequência semanal, o vencimento mensal e o valor da mensalidade. | PROMPT 01 |
| RN-25 | Cada mês possui seu próprio registro financeiro. | PROMPT 01 |
| RN-26 | O Administrador registra o pagamento manualmente. | PROMPT 01 |
| RN-27 | O sistema mantém o histórico de pagamentos. | PROMPT 01 |
| RN-28 | O sistema identifica automaticamente pagamentos atrasados. | PROMPT 01 |
| RN-29 | A situação financeira usa a expressão "Acesso com pendência". | PROMPT 01 |
| RN-30 | Antes do vencimento e no dia do vencimento, o acesso é normal. | PROMPT 01 |
| RN-31 | A partir do dia seguinte ao vencimento, se não estiver pago, o Aluno fica em "Acesso com pendência". | PROMPT 01 |
| RN-32 | Com pendência, o Aluno continua consultando agenda e pagamentos. | PROMPT 01 |
| RN-33 | Com pendência, o Aluno não pode agendar, cancelar nem transferir. | PROMPT 01 |
| RN-34 | O Administrador pode realizar todas as operações, inclusive para Aluno com pendência. | PROMPT 01 |
| RN-35 | O registro de pagamento libera automaticamente as ações do Aluno. | PROMPT 01 |

### 2.5 Regras transversais

| ID | Regra | Origem |
|---|---|---|
| RN-36 | Fuso horário do negócio: America/Sao_Paulo. | Contexto do roadmap |
| RN-37 | A semana vai de segunda-feira a domingo. | Contexto do roadmap |
| RN-38 | Não há exclusão física de históricos financeiros nem de agendamentos. | Contexto do roadmap |
| RN-39 | Módulos funcionais previstos: Identity, Students, Scheduling, Payments, Audit e Settings. | Contexto do roadmap |
| RN-40 | O MVP não reproduz aplicativo anterior e usa identidade visual própria. | PROMPT 01 |
| RN-41 | A fase de requisitos não decide stack tecnológica nem design visual. | Instrução desta fase |

### 2.6 Perfis: ADM, Cliente e Aluno (aprovado)

Aprovado na especificação `.kiro/specs/client-management`. O sistema passa a ter três perfis. Onde houver conflito, esta seção substitui RN-01, RN-03 e RN-04: o papel que era do Administrador passa ao Cliente, e o ADM cuida somente dos Clientes.

- **ADM** (perfil `Admin` na API): dono da plataforma. Cadastra e gerencia os Clientes e acompanha a mensalidade que cada um paga ao VittaNexo.
- **Cliente** (perfil `Client`): estúdio ou profissional que assina o VittaNexo. Faz o que o Administrador fazia (alunos, agenda, horários, mensalidades dos alunos), vendo somente os próprios dados.
- **Aluno** (perfil `Student`): pertence a um único Cliente. Agenda aulas e consulta mensalidades.

**Resposta do usuário (aprovada):**

| ID | Decisão |
|---|---|
| D-1 | Os dados de cada Cliente ficam separados dos dados dos demais Clientes. O ADM cuida só dos Clientes e não opera alunos, agenda ou mensalidades de alunos. |
| D-2 | O ADM usa somente o Portal. O Cliente e o Aluno usam o Portal e o App. |
| D-3 | Cada Cliente tem valor do plano e dia de vencimento. O ADM registra os pagamentos manualmente, sem cobrança automática. |
| D-4 | Mensalidade da plataforma atrasada apenas sinaliza no Portal do ADM e avisa o Cliente. Não bloqueia o Cliente nem os Alunos. |
| D-5 | O limite de alunos conta os Alunos ativos. No limite, o Cliente não cadastra nem reativa Alunos. |
| D-6 | O Cliente digita a senha provisória no cadastro e na redefinição do Aluno. O ADM faz o mesmo com o Cliente. Toda senha provisória exige troca obrigatória de senha no primeiro login. |
| D-7 | Um login por Cliente no MVP. |
| D-8 | O usuário `usuarioadm` existente passa a ser o ADM. Os alunos, horários, bloqueios e agendamentos existentes passam a pertencer a um Cliente de demonstração ("Studio Demo"). |

**Regras que decorrem das decisões:**

| Tema | Regra |
|---|---|
| Separação dos dados | Cada Aluno, horário liberado, bloqueio, agendamento, série e mensalidade de Aluno pertence a um único Cliente. Pedir um registro de outro Cliente responde "não encontrado" (404). A lotação de um horário conta só os agendamentos do mesmo Cliente. |
| Acesso por perfil | Só o Cliente opera alunos, agenda, horários, bloqueios e mensalidades de alunos (o Aluno mantém as operações dele). Só o ADM opera Clientes e a mensalidade da plataforma. Fora do próprio perfil, a API responde 403. |
| Dados do Cliente | Obrigatórios: nome fantasia, responsável, e-mail, limite de alunos (1 a 10000), valor do plano (zero ou mais) e dia de vencimento (1 a 28). Opcionais: razão social, CPF ou CNPJ, telefone, cidade, UF e observações. O nome de usuário é único no sistema. |
| Plano alterado | Valor do plano e dia de vencimento novos valem só para as mensalidades geradas depois da alteração. |
| Limite de alunos | Com Alunos ativos iguais ou acima do limite, o cadastro e a reativação de Aluno são recusados com "Limite de alunos do plano atingido". O ADM pode reduzir o limite abaixo dos Alunos ativos: o Portal avisa e pede confirmação, e nenhum Aluno é desativado. |
| Senha provisória | Definida pelo ADM para o Cliente ou pelo Cliente para o Aluno, no cadastro ou na redefinição. Tem de 6 a 100 caracteres. A redefinição invalida os logins abertos daquele usuário. |
| Troca obrigatória | Quem entra com senha provisória só consegue trocar a senha. As demais operações respondem 403 `TROCA_DE_SENHA_OBRIGATORIA` até a troca. A tela de troca pede confirmação da senha nova e oferece Sair. |
| Senha nova | Criada pelo próprio usuário, na troca obrigatória ou em "Alterar senha" no Perfil. Tem de 8 a 100 caracteres, é diferente da atual e exige a senha atual correta. |
| Mensalidade da plataforma | No máximo uma por Cliente, ano e mês. É gerada para os Clientes ativos no cadastro do Cliente e quando o ADM abre o Portal, vencendo no dia de vencimento do mês. O ADM registra data, valor pago (maior que zero, data até hoje) e forma de pagamento, e pode desfazer o pagamento. |
| Situação da mensalidade | `Paga` com pagamento registrado. `Atrasada` sem pagamento e com vencimento antes de hoje (America/Sao_Paulo). `Em_Aberto` nos demais casos. Calculada a cada consulta. |
| Situação financeira do Cliente | `Atrasado` com ao menos uma mensalidade atrasada. `Em_Aberto` sem atraso e com mensalidade em aberto que vence até o fim do mês atual. `Em_Dia` nos demais casos. O Cliente atrasado vê um aviso com mês e valor; os Alunos não veem nada da situação do Cliente. |
| Cliente inativo | O ADM desativa e reativa o Cliente sem apagar dados. Inativo, o Cliente não entra ("Acesso do cliente desativado. Fale com o suporte do VittaNexo"), os Alunos dele também não ("Acesso desativado. Fale com o seu estúdio") e as requisições já autenticadas respondem 403. A reativação devolve o acesso ao Cliente e aos Alunos ativos. |
| Auditoria | Ficam registrados cadastro, edição, desativação e reativação de Cliente, registro e desfazer de pagamento da plataforma, e redefinição e troca de senha. Senha e hash nunca entram no registro. |
| Demonstração | Contas de demonstração: ADM `usuarioadm` / `senhaadm`, Cliente `clientedemo` / `senhacliente` (Studio Demo) e Aluno `usuarioteste` / `senhateste`. Valem só em desenvolvimento e demonstração. Usuários que já existiam antes da mudança não precisam trocar a senha. |

**Substituído pela seção 2.7:** a lotação padrão do Cliente (`Clients.DefaultSlotCapacity`) deu lugar à lotação padrão de cada Atividade, e a frequência semanal única do Aluno (`Students.WeeklyFrequency`, RN-08, RN-09, RN-14 e a parte de frequência de RN-24) deu lugar à frequência semanal de cada Matrícula. A lotação de um horário passa a contar só os agendamentos da mesma Atividade.

### 2.7 Atividades, Profissionais e Matrículas (aprovado)

Aprovado na especificação `.kiro/specs/studio-activities`. Cada Cliente passa a oferecer Atividades (por exemplo Pilates, Massagem, Depilação). Cada Atividade tem a própria grade de horários, a própria lotação e duração padrão e um Responsável, que é o Profissional que executa o atendimento. As regras de agendamento das seções anteriores continuam valendo onde esta seção não diz o contrário.

**Resposta do usuário (aprovada):**

| ID | Decisão |
|---|---|
| E-1 | O Responsável vem de um cadastro de Profissionais, sem login. A Atividade tem um Responsável padrão e cada horário da grade pode ter outro. O mesmo Profissional não pode ter dois horários sobrepostos. |
| E-2 | O Aluno só agenda nas Atividades em que o Cliente o matriculou. Cada Matrícula tem a sua frequência semanal. A mensalidade do Aluno continua sendo um valor único. |
| E-3 | Cada Atividade tem lotação padrão e duração padrão. O horário da grade pode ter lotação própria, que tem prioridade. |
| E-4 | Um bloqueio de horário vale para o estúdio inteiro ou para uma única Atividade. |
| E-5 | A grade e os agendamentos existentes passam para uma Atividade "Pilates" em cada Cliente existente. Os Alunos atuais ficam matriculados nela com a frequência semanal que já têm. |
| E-6 | O Cliente cadastra Atividades, Profissionais e Matrículas no Portal. A grade de Horários, no Portal e no App, tem um seletor de Atividade. O Aluno escolhe a Atividade antes do dia e do horário. A agenda mostra a Atividade e o Responsável de cada aula. |

**Regras que decorrem das decisões:**

| Tema | Regra |
|---|---|
| Limites | Atividade: nome de 1 a 100 caracteres, único no Cliente sem diferenciar maiúsculas, minúsculas e espaços nas pontas; descrição opcional de até 500 caracteres; duração padrão de 5 a 480 minutos; lotação padrão de 1 a 500 pessoas. Profissional: nome de 1 a 200 caracteres, único no Cliente com a mesma comparação; telefone e e-mail opcionais, com e-mail em formato válido. Matrícula: frequência semanal de 1 a 14 aulas. |
| Situação | Atividades e Profissionais são desativados e reativados, nunca excluídos. A Atividade inativa mantém horários, Matrículas e agendamentos, mas recusa novos agendamentos e novos horários ("Esta atividade está inativa"). O Profissional que ainda é Responsável padrão de Atividade ativa ou Responsável próprio de horário de Atividade ativa não pode ser desativado; a recusa lista esses vínculos. |
| Lotação e Responsável efetivos | A lotação do horário é a própria ou, sem ela, a lotação padrão da Atividade. O Responsável do horário é o próprio ou, sem ele, o Responsável padrão da Atividade. Sem nenhum dos dois, aparece "A definir". |
| Novo horário | Todo horário pertence a uma Atividade ativa do Cliente e não muda de Atividade. O formulário sugere o início na próxima hora cheia e o fim igual ao início mais a duração padrão da Atividade. |
| Sobreposição na grade | Dois horários da mesma Atividade não podem se sobrepor no mesmo dia da semana. Horários de Atividades diferentes podem se sobrepor. |
| Conflito de Profissional | O mesmo Profissional não pode ser Responsável efetivo de dois horários sobrepostos no mesmo dia da semana, em qualquer Atividade. A regra vale ao criar ou editar um horário e ao trocar o Responsável padrão de uma Atividade. A mensagem cita o Profissional, a Atividade e o horário em conflito. |
| Troca de Responsável | Trocar o Responsável próprio de um horário passa para o novo Responsável as aulas futuras não canceladas da mesma Atividade, no mesmo dia da semana e no mesmo intervalo. Trocar o Responsável padrão faz o mesmo nos horários da Atividade sem Responsável próprio. Aulas com data anterior a hoje e aulas canceladas mantêm o Responsável. O Portal informa quantas aulas mudam e pede confirmação. |
| Bloqueio | O Bloqueio sem Atividade vale para todas as Atividades do Cliente. O Bloqueio com Atividade vale só para ela, e a Atividade precisa ser do Cliente ("Escolha uma atividade do estúdio"). Um horário está bloqueado quando há Bloqueio ativo no mesmo dia da semana, sobreposto ao horário, sem Atividade ou com a Atividade do horário. |
| Matrículas | O Cliente envia a lista completa de Matrículas no cadastro e na edição do Aluno, e ela substitui a atual. A mesma Atividade não pode aparecer duas vezes. Matrícula nova exige Atividade ativa do Cliente; Matrícula já existente em Atividade inativa pode continuar na lista. Remover uma Matrícula mantém as aulas futuras já marcadas nela. A mensalidade do Aluno continua sendo um valor único. |
| Consulta do Aluno | O Aluno vê só as Atividades ativas em que tem Matrícula, com a frequência semanal e as aulas restantes na semana, e só consulta os horários dessas Atividades ("Você não está matriculado nesta atividade"). Sem nenhuma Matrícula em Atividade ativa, o Portal e o App mostram "Você ainda não está matriculado em nenhuma atividade. Fale com o seu estúdio." |
| Vagas | As vagas de um horário contam só os agendamentos não cancelados da mesma Atividade sobrepostos ao horário. |
| Limite semanal por Matrícula | O Aluno não agenda numa semana (segunda a domingo) em que já tem, na mesma Atividade, agendamentos não cancelados em quantidade igual ou maior que a frequência da Matrícula ("Limite semanal de {Atividade} ({N} aulas) atingido"). Cada Atividade tem o seu limite; uma não consome o da outra. |
| Sobreposição do Aluno | O Aluno não pode ter dois agendamentos não cancelados sobrepostos, mesmo em Atividades diferentes ("O aluno já tem aula neste horário"). |
| Agendamento pelo Cliente | O Cliente agenda sem exigir Matrícula, sem limite semanal e podendo passar da lotação. Continuam valendo para ele o horário liberado na grade da Atividade e a sobreposição do Aluno. |
| Recorrência e transferência | A recorrência exige a Atividade e aplica as regras acima a cada ocorrência. A transferência mantém a Atividade, exige um horário dela no novo dia e horário e grava o Responsável do novo horário. Quando o Aluno transfere para outra semana, vale o limite da Matrícula na nova semana. |
| Gravação na aula | Cada agendamento guarda a Atividade e o Responsável do horário no momento da reserva ou da transferência. |
| Acesso | Atividades, Profissionais e Matrículas pertencem a um único Cliente. Pedir um registro de outro Cliente responde "não encontrado" (404). Só o perfil Cliente cadastra e edita; o Aluno só consulta as próprias Atividades e os horários delas; o ADM recebe 403. O cadastro fica só no Portal; o App não tem essas telas. |
| Auditoria | Ficam registrados cadastro, edição, desativação e reativação de Atividade e de Profissional (valores anteriores e novos), as Matrículas anteriores e novas de cada Aluno e, em cada troca de Responsável, o horário ou a Atividade, o Responsável anterior, o novo e a quantidade de aulas futuras alteradas. |
| Migração | Cada Cliente existente ganha a Atividade "Pilates" ativa, com 60 minutos, a lotação padrão que o Cliente tinha e sem Responsável padrão. Todos os horários, agendamentos e séries do Cliente passam para ela, e os Bloqueios existentes continuam valendo para todas as Atividades. Cada Aluno ganha uma Matrícula no "Pilates" com a frequência semanal que tinha, limitada a 1 a 14. Com os dados de demonstração ligados, o Studio Demo tem o "Pilates" e o `usuarioteste` fica matriculado nele com 2 aulas por semana. |

## 3. Regras derivadas (a confirmar)

Estas regras decorrem diretamente das aprovadas, mas exigem uma interpretação. Cada uma está escrita no `requirements.md` com a marcação `[RD-nn]`.

| ID | Regra derivada | Decorre de | Pergunta de confirmação |
|---|---|---|---|
| RD-01 | A frequência semanal é contada pela quantidade de agendamentos com situação "Agendado" cuja data cai na semana (segunda a domingo). | RN-09, RN-37 | Confirma esta forma de contar? (Ver também PEND-05.) |
| RD-02 | Na transferência, o sistema valida conflito, horário bloqueado e frequência para a nova data e horário. Se falhar, o agendamento original permanece. A data e o horário originais ficam preservados no histórico. | RN-10, RN-11, RN-12, RN-38 | Confirma? |
| RD-03 | Na recorrência, as ocorrências válidas são criadas e as inválidas são omitidas e informadas. Se nenhuma for válida, o sistema informa que a série não foi criada. | RN-19, RN-20, RN-21 | Confirma criação parcial sem pedir confirmação prévia? (Ver PEND-09.) |
| RD-04 | O Aluno está em "Acesso com pendência" enquanto possuir ao menos uma mensalidade atrasada. | RN-31 | Confirma? (Ver PEND-22.) |
| RD-05 | "Alunos com pagamentos pendentes" (visão do Administrador) é a lista de Alunos em "Acesso com pendência". | RN-28, RN-31 | Confirma? (Ver PEND-23.) |
| RD-06 | Somente agendamentos com situação "Agendado" podem ser cancelados ou transferidos. | RN-38 | Confirma? |
| RD-07 | O Administrador também possui tela de Login (o prompt lista Login apenas na interface do Aluno, mas existe credencial de Administrador). | RN-02 | Confirma? |
| RD-08 | Segurança básica: a senha não é recuperável a partir do armazenamento, a mensagem de login inválido não revela qual campo errou e toda operação verifica o perfil do solicitante. | RN-04, RN-05 | Confirma? |
| RD-09 | Se duas solicitações simultâneas disputarem o mesmo horário, no máximo uma é aceita. | RN-11 | Confirma? |
| RD-10 | A auditoria registra, no mínimo: criação, cancelamento e transferência de agendamento; criação de recorrência; cancelamento de ocorrência; cadastro e edição de Aluno; alteração de frequência, vencimento e valor; registro de pagamento. Os registros de auditoria não podem ser alterados nem excluídos. | RN-13, RN-38 | Confirma a lista mínima? (Ver PEND-27.) |
| RD-11 | A tela "Minha mensalidade" mostra a mensalidade do mês corrente do Aluno. | RN-25 | Confirma? (Ver PEND-16.) |
| RD-12 | O sistema recusa registrar pagamento de mensalidade que já está paga. | RN-26, RN-27 | Confirma? (Ver PEND-20 para correções.) |

## 4. Regras ainda NÃO definidas

Legenda de prioridade:

- **Alta:** muda o modelo de dados ou uma regra central. Precisa de resposta antes do design.
- **Média:** muda comportamento visível. Pode seguir com a sugestão provisória, se o usuário preferir.
- **Baixa:** detalhe de operação. Pode ser decidido durante o design.

### Resumo

| ID | Tema | Prioridade |
|---|---|---|
| PEND-01 | Estrutura das aulas | Alta |
| PEND-02 | Capacidade e definição de conflito | Alta |
| PEND-03 | Horários bloqueados | Alta |
| PEND-04 | Janelas de antecedência | Alta |
| PEND-05 | Contagem da frequência semanal, cancelamento e transferência | Alta |
| PEND-06 | Administrador e regras de agendamento | Alta |
| PEND-07 | Transferência de ocorrência de recorrência | Média |
| PEND-08 | Formato da recorrência | Alta |
| PEND-09 | Criação parcial de recorrência | Média |
| PEND-10 | Visões da agenda | Média |
| PEND-11 | Dados cadastrais do Aluno | Alta |
| PEND-12 | Credenciais, senha, sessão e Perfil | Alta |
| PEND-13 | Frequência semanal: valores e alteração | Média |
| PEND-14 | Inativação de Aluno | Média |
| PEND-15 | Administradores e escala de uso | Média |
| PEND-16 | Geração das mensalidades | Alta |
| PEND-17 | Dia de vencimento | Alta |
| PEND-18 | Vigência de alteração de valor e vencimento | Alta |
| PEND-19 | Registro de pagamento | Alta |
| PEND-20 | Correção ou estorno de pagamento | Média |
| PEND-21 | Multa, juros e desconto | Média |
| PEND-22 | Várias mensalidades atrasadas | Alta |
| PEND-23 | Lista de pagamentos pendentes | Média |
| PEND-24 | Efeitos do acesso com pendência sobre agenda existente | Média |
| PEND-25 | Conteúdo do Dashboard | Média |
| PEND-26 | Conteúdo de Configurações | Média |
| PEND-27 | Auditoria | Média |
| PEND-28 | Canais (mobile e web) por perfil | Média |
| PEND-29 | Moeda, idioma e formatos | Baixa |
| PEND-30 | Dados de demonstração | Baixa |

---

### Grupo A: Agenda e aulas

#### PEND-01: Estrutura das aulas

**Prioridade:** Alta. **Requisitos afetados:** 5, 6, 10.
**Por que importa:** o prompt fala em "aulas" e "horários", mas não define o que é uma aula nem como os horários são organizados.

**Perguntas:**
1. Que tipo de aula o negócio oferece (por exemplo, aula individual, em grupo, por modalidade)?
2. Toda aula tem a mesma duração? Qual?
3. Os horários seguem uma grade fixa (por exemplo, de hora em hora) ou o Aluno escolhe qualquer horário dentro do funcionamento?
4. Quais são os dias e horários de funcionamento? Há dias sem aula (feriados, recesso)?

**Sugestão provisória (não aprovada):** duração única, grade fixa de horários e funcionamento definido por dia da semana.
**Resposta do usuário (aprovada):** o Administrador cadastra uma grade semanal fixa de horários liberados (dia da semana, início e fim), que vale para todas as semanas até ser alterada. O Aluno só agenda em um horário liberado. Ao cadastrar, a sugestão é a próxima hora cheia, com 60 minutos; o Administrador pode mudar início e fim.

#### PEND-02: Capacidade e definição de conflito

**Prioridade:** Alta. **Requisitos afetados:** 6, 9, 10.
**Por que importa:** "conflito" pode significar coisas diferentes e define a validação central da agenda.

**Perguntas:**
1. Um mesmo horário comporta apenas um Aluno ou vários? Se vários, qual o máximo?
2. Existe recurso que limite a agenda (instrutor, sala, equipamento)? Se sim, o Aluno escolhe o recurso ou o sistema atribui?
3. O mesmo Aluno pode ter dois agendamentos sobrepostos? (Entendemos que não.)

**Sugestão provisória (não aprovada):** conflito = o mesmo Aluno com dois agendamentos sobrepostos, ou horário que já atingiu a capacidade informada em (1).
**Resposta do usuário (aprovada):** cada horário aceita até uma lotação máxima de pessoas. Existe uma lotação padrão; o horário pode ter lotação própria, que tem prioridade, e sem ela vale a padrão. O mesmo Aluno não pode ter dois agendamentos sobrepostos. O Administrador pode passar da lotação. Ao remover um horário ou reduzir a lotação, os agendamentos existentes são mantidos e só os novos ficam bloqueados; o Administrador é avisado quando há aulas marcadas no horário ou dias acima da lotação. O Aluno vê as vagas restantes de cada horário, sem os nomes dos outros alunos.

#### PEND-03: Horários bloqueados

**Prioridade:** Alta. **Requisitos afetados:** 6.
**Por que importa:** o sistema deve recusar agendamentos em horários bloqueados, mas o prompt não diz quem bloqueia, como nem por quê.

**Perguntas:**
1. Quem define os bloqueios: o Administrador pelo sistema, ou ficam fixos na configuração inicial?
2. Que tipos de bloqueio existem: data e hora específicas, faixa semanal recorrente (por exemplo, todo domingo), feriados, intervalo de almoço?
3. Ao criar um bloqueio sobre horários que já têm agendamentos, o que acontece com esses agendamentos?
4. Se o Administrador gerencia bloqueios, isso entra na tela Configurações do MVP?

**Sugestão provisória (não aprovada):** o Administrador gerencia bloqueios em Configurações; bloqueios novos não afetam agendamentos existentes, que ficam sinalizados para ação manual.
**Resposta do usuário:** _(a preencher)_

#### PEND-04: Janelas de antecedência

**Prioridade:** Alta. **Requisitos afetados:** 5, 8, 9.
**Por que importa:** sem limites de tempo, um Aluno poderia agendar no passado ou cancelar minutos antes da aula.

**Perguntas:**
1. Existe antecedência mínima para agendar? Qual?
2. Existe antecedência mínima para cancelar e para transferir? Qual (pode diferir entre as duas)?
3. Existe antecedência máxima para agendar (por exemplo, até N dias à frente)?
4. É permitido criar, cancelar ou transferir agendamento em data e hora que já passaram? A regra muda para o Administrador?

**Sugestão provisória (não aprovada):** nenhuma antecedência mínima, exceto a proibição de agendar no passado para o Aluno; Administrador sem restrição de tempo.
**Resposta do usuário:** _(a preencher)_

#### PEND-05: Contagem da frequência semanal, cancelamento e transferência

**Prioridade:** Alta. **Requisitos afetados:** 7, 8, 9, 12.
**Por que importa:** o prompt diz que "cancelamentos e transferências devem respeitar as regras de frequência", sem explicar como.

**Perguntas:**
1. Confirma que a frequência conta os agendamentos "Agendado" cuja data cai na semana (segunda a domingo)? (RD-01)
2. Aulas da semana que já aconteceram continuam contando?
3. Ao cancelar uma aula, a vaga semanal é liberada para agendar outra aula na mesma semana?
4. A vaga liberada vale também para outra semana (reposição), ou somente para a mesma semana?
5. Ao transferir para outra semana, a semana de origem libera uma vaga e a de destino consome uma?
6. Existe limite de cancelamentos ou de transferências por período?

**Sugestão provisória (não aprovada):** contagem por agendamentos ativos na semana; cancelar libera a vaga somente dentro da mesma semana; transferir consome na semana de destino e libera na de origem; sem limite de quantidade.
**Resposta do usuário:** _(a preencher)_

#### PEND-06: Administrador e regras de agendamento

**Prioridade:** Alta. **Requisitos afetados:** 5, 6, 7, 9.
**Por que importa:** "o Administrador não possui limite semanal" precisa ser traduzido em regra testável.

**Perguntas:**
1. Quando o Administrador agenda para um Aluno, a verificação da frequência semanal do Aluno é totalmente ignorada?
2. Esse agendamento conta para a frequência semanal do Aluno nas próximas tentativas dele?
3. O Administrador pode sobrepor conflito ou horário bloqueado, ou essas validações valem para todos?

**Sugestão provisória (não aprovada):** o Administrador ignora a frequência; o agendamento conta para a semana do Aluno; conflito e bloqueio valem para todos, inclusive o Administrador.
**Resposta do usuário:** _(a preencher)_

#### PEND-07: Transferência de ocorrência de recorrência

**Prioridade:** Média. **Requisitos afetados:** 9.
**Por que importa:** o prompt define cancelar uma ocorrência isolada, mas não diz o que a transferência faz com a série.

**Perguntas:**
1. Transferir uma ocorrência altera somente essa ocorrência (e a série continua com as demais)?
2. Transferir "todas as próximas" ocorrências é necessário no MVP?
3. A transferência pode mudar apenas o horário no mesmo dia, ou também a data?
4. A transferência exige informar motivo?

**Sugestão provisória (não aprovada):** transferência altera somente a ocorrência selecionada; data e horário podem mudar; sem motivo obrigatório.
**Resposta do usuário:** _(a preencher)_

#### PEND-08: Formato da recorrência

**Prioridade:** Alta. **Requisitos afetados:** 10.
**Por que importa:** "repetição semanal por 1 a 12 meses" admite mais de uma leitura.

**Perguntas:**
1. A série repete em um único dia da semana (e um horário) ou em vários dias da semana?
2. Como termina o período? Exemplo: início em 15/03 com 1 mês termina em 14/04, 15/04 ou na última repetição antes de 15/04?
3. O Administrador precisa cancelar a série inteira (todas as ocorrências futuras de uma vez)? O Aluno também?
4. É necessário editar uma série existente (mudar horário, estender período) ou basta cancelar e criar outra?
5. O limite de 12 meses conta a partir da data de início ou da data de criação?

**Sugestão provisória (não aprovada):** um dia da semana e um horário por série; termina na última repetição dentro do período calculado a partir da data de início; cancelar a série inteira fica como sugestão (SUG-12), sem edição de série no MVP.
**Resposta do usuário:** _(a preencher)_

#### PEND-09: Criação parcial de recorrência

**Prioridade:** Média. **Requisitos afetados:** 10, 11.
**Por que importa:** o prompt manda não criar ocorrências inválidas e informar as datas, mas não diz se o usuário confirma antes.

**Perguntas:**
1. O sistema cria as ocorrências válidas e depois informa as omitidas, ou mostra uma prévia e pede confirmação antes de criar?
2. Existe quantidade mínima de ocorrências válidas para a série ser criada?

**Sugestão provisória (não aprovada):** criar as válidas e informar as omitidas, sem confirmação prévia (a prévia fica como SUG-11).
**Resposta do usuário:** _(a preencher)_

#### PEND-10: Visões da agenda

**Prioridade:** Média. **Requisitos afetados:** 3, 4.
**Por que importa:** define quais dados as telas "Minha agenda" e "Agenda geral" precisam entregar.

**Perguntas:**
1. A agenda mostra aulas passadas, ou apenas as futuras?
2. Agendamentos cancelados aparecem na agenda (marcados como cancelados) ou ficam apenas no histórico?
3. A agenda geral precisa de filtros (por Aluno, por período, por situação)?
4. Qual é a unidade de navegação: dia, semana ou mês?

**Sugestão provisória (não aprovada):** mostrar passadas e futuras, cancelados marcados, navegação por semana, filtros por Aluno e período na agenda geral (SUG-04).
**Resposta do usuário:** _(a preencher)_

---

### Grupo B: Alunos e acesso

#### PEND-11: Dados cadastrais do Aluno

**Prioridade:** Alta. **Requisitos afetados:** 13.
**Por que importa:** define o cadastro, a validação e a proteção de dados pessoais.

**Perguntas:**
1. Quais campos o cadastro do Aluno tem? Quais são obrigatórios? (Nome completo, telefone, e-mail, CPF, data de nascimento, observações.)
2. Algum campo precisa ser único (por exemplo, CPF ou e-mail)?
3. O negócio guarda dados de saúde do Aluno? Se sim, quais?

**Sugestão provisória (não aprovada):** nome completo (obrigatório), telefone e e-mail; nenhum dado de saúde no MVP.
**Resposta do usuário:** _(a preencher)_

#### PEND-12: Credenciais, senha, sessão e Perfil

**Prioridade:** Alta. **Requisitos afetados:** 1, 13, 21.
**Por que importa:** sem cadastro público, o Administrador cria as contas; falta definir como.

**Perguntas:**
1. Quem define o usuário e a senha inicial de um novo Aluno: o Administrador digita, ou o sistema gera?
2. O Aluno pode alterar a própria senha? E recuperar uma senha esquecida (por qual meio)?
3. O Administrador pode redefinir a senha de um Aluno?
4. Qual o formato do usuário (livre, e-mail, CPF)?
5. A sessão expira? Após quanto tempo de inatividade?
6. A tela Perfil só exibe os dados do Aluno, ou o Aluno também edita algum campo (por exemplo, telefone)?
7. Há bloqueio após tentativas de login incorretas?

**Sugestão provisória (não aprovada):** o Administrador define usuário e senha inicial; o Administrador redefine senhas; Perfil somente leitura no MVP; sem recuperação automática.
**Resposta do usuário:** _(a preencher)_

#### PEND-13: Frequência semanal: valores e alteração

**Prioridade:** Média. **Requisitos afetados:** 14.
**Por que importa:** define limites válidos e o efeito de mudar a frequência com agendamentos já feitos.

**Perguntas:**
1. Qual o menor e o maior valor de aulas por semana? (Pode ser zero?)
2. Quando o Administrador altera a frequência, a mudança vale a partir de quando?
3. Se a nova frequência for menor que a quantidade de aulas já agendadas numa semana, o que acontece com as aulas excedentes?

**Sugestão provisória (não aprovada):** inteiro de 1 a 7; vale imediatamente para novas operações; agendamentos existentes não são alterados.
**Resposta do usuário:** _(a preencher)_

#### PEND-14: Inativação de Aluno

**Prioridade:** Média. **Requisitos afetados:** 13, 25.
**Por que importa:** não há exclusão física, mas o prompt não prevê como encerrar a relação com um Aluno.

**Perguntas:**
1. O Administrador precisa inativar um Aluno que saiu do negócio?
2. Se sim, o que acontece com os agendamentos futuros e com as mensalidades futuras?
3. Um Aluno inativo ainda consegue fazer login?

**Sugestão provisória (não aprovada):** fora do MVP; tratado como sugestão (SUG-08).
**Resposta do usuário:** _(a preencher)_

#### PEND-15: Administradores e escala de uso

**Prioridade:** Média. **Requisitos afetados:** todos.
**Por que importa:** altera permissões, auditoria e a necessidade de desempenho.

**Perguntas:**
1. Haverá um único Administrador ou vários? Eles têm as mesmas permissões?
2. Quantos Alunos ativos o negócio tem hoje, e qual a expectativa para o primeiro ano?
3. Quantas aulas por dia, em média, e quantos usuários simultâneos nos horários de pico?
4. O negócio possui uma única unidade ou várias?

**Sugestão provisória (não aprovada):** um Administrador; uma unidade; sem meta de desempenho definida até a resposta de (2) e (3).
**Resposta do usuário:** _(a preencher)_

---

### Grupo C: Financeiro

#### PEND-16: Geração das mensalidades

**Prioridade:** Alta. **Requisitos afetados:** 15, 19.
**Por que importa:** "cada mês possui seu próprio registro" não diz quando o registro nasce.

**Perguntas:**
1. O sistema gera as mensalidades automaticamente? Em que momento (ao cadastrar o Aluno, no início de cada mês, alguns dias antes do vencimento)?
2. Quantos meses à frente existem ao mesmo tempo?
3. Qual é o primeiro mês de um Aluno cadastrado no meio do mês? A primeira mensalidade é cheia ou proporcional?
4. O Administrador pode criar ou ajustar uma mensalidade manualmente?
5. Alunos já existentes terão histórico retroativo a ser lançado?

**Sugestão provisória (não aprovada):** geração automática no início de cada mês; mensalidade cheia no mês do cadastro; sem lançamento retroativo.
**Resposta do usuário:** _(a preencher)_

#### PEND-17: Dia de vencimento

**Prioridade:** Alta. **Requisitos afetados:** 14, 15.
**Por que importa:** define a validação do campo e o cálculo da data de vencimento.

**Perguntas:**
1. Quais dias são permitidos (1 a 28, ou 1 a 31)?
2. Se o dia escolhido não existe no mês (por exemplo, 31 em fevereiro), o vencimento vai para o último dia do mês?
3. A mensalidade do mês M vence no dia D do mês M ou do mês seguinte?

**Sugestão provisória (não aprovada):** 1 a 28; vencimento no mesmo mês de referência.
**Resposta do usuário:** _(a preencher)_

#### PEND-18: Vigência de alteração de valor e vencimento

**Prioridade:** Alta. **Requisitos afetados:** 14.
**Por que importa:** uma alteração pode mudar valores de meses já gerados e a regra de atraso.

**Perguntas:**
1. Ao alterar o valor, a mudança vale apenas para mensalidades futuras ainda não geradas, ou também para as em aberto?
2. Ao alterar o dia de vencimento, a regra é a mesma?
3. Mensalidades já pagas nunca mudam? (Entendemos que não.)

**Sugestão provisória (não aprovada):** alteração vale para mensalidades ainda não pagas e ainda não vencidas; as demais permanecem como estão.
**Resposta do usuário:** _(a preencher)_

#### PEND-19: Registro de pagamento

**Prioridade:** Alta. **Requisitos afetados:** 16, 20.
**Por que importa:** define os campos do registro e as variações aceitas.

**Perguntas:**
1. O Administrador informa a data do pagamento ou o sistema usa a data do registro?
2. O Administrador informa o valor pago? Pode ser diferente do valor da mensalidade (parcial ou a maior)?
3. Registra-se a forma de pagamento (dinheiro, Pix, cartão, outra)?
4. Existe campo de observação?
5. Pode-se registrar pagamento antecipado de mensalidade ainda não vencida? E de várias mensalidades de uma vez?

**Sugestão provisória (não aprovada):** data informada pelo Administrador (padrão: hoje); pagamento sempre integral; sem forma de pagamento nem observação no MVP; antecipação permitida mensalidade a mensalidade.
**Resposta do usuário:** _(a preencher)_

#### PEND-20: Correção ou estorno de pagamento

**Prioridade:** Média. **Requisitos afetados:** 16.
**Por que importa:** não há exclusão física; um pagamento lançado por engano precisa de caminho de correção.

**Perguntas:**
1. O Administrador precisa desfazer um pagamento registrado por engano?
2. Se sim, o desfazer mantém o registro original e cria um registro de estorno (com data e autor)?
3. O estorno de uma mensalidade que já liberou o acesso recoloca o Aluno em pendência?

**Sugestão provisória (não aprovada):** fora do MVP (SUG-10); correções feitas fora do sistema até decisão.
**Resposta do usuário:** _(a preencher)_

#### PEND-21: Multa, juros e desconto

**Prioridade:** Média. **Requisitos afetados:** 15, 16.
**Por que importa:** altera o valor devido e o cálculo do pagamento.

**Perguntas:**
1. Existe multa ou juros por atraso? Quais valores?
2. Existe desconto (pontualidade, família, promoção)?

**Sugestão provisória (não aprovada):** nenhum encargo nem desconto no MVP; o valor da mensalidade é o valor devido.
**Resposta do usuário:** _(a preencher)_

#### PEND-22: Várias mensalidades atrasadas

**Prioridade:** Alta. **Requisitos afetados:** 17, 18.
**Por que importa:** define quando o acesso volta ao normal.

**Perguntas:**
1. Se o Aluno tem duas ou mais mensalidades atrasadas, o acesso só é liberado quando todas estiverem pagas?
2. O Administrador pode pagar uma mensalidade mais recente sem quitar a mais antiga?

**Sugestão provisória (não aprovada):** o Aluno permanece em "Acesso com pendência" até que não reste nenhuma mensalidade atrasada; qualquer ordem de pagamento é aceita.
**Resposta do usuário:** _(a preencher)_

#### PEND-23: Lista de pagamentos pendentes

**Prioridade:** Média. **Requisitos afetados:** 20.
**Por que importa:** "Visualizar alunos com pagamentos pendentes" tem mais de uma leitura.

**Perguntas:**
1. A lista traz somente Alunos com mensalidade atrasada, ou também os que têm mensalidade a vencer?
2. Quais informações aparecem para cada Aluno (meses em atraso, valor total devido, dias de atraso, data do vencimento mais antigo)?
3. A lista fica no Dashboard, em Financeiro ou nos dois?

**Sugestão provisória (não aprovada):** somente atrasados, com valor total devido e dias de atraso, em Financeiro.
**Resposta do usuário:** _(a preencher)_

#### PEND-24: Efeitos do acesso com pendência sobre a agenda existente

**Prioridade:** Média. **Requisitos afetados:** 18.
**Por que importa:** o prompt define o que o Aluno não pode fazer, mas não o destino do que já foi agendado.

**Perguntas:**
1. Quando o Aluno entra em pendência, as aulas e séries já agendadas permanecem válidas?
2. Durante a pendência o Aluno pode alterar a própria senha ou os dados do Perfil?
3. A tentativa de ação bloqueada gera algum registro (auditoria)?

**Sugestão provisória (não aprovada):** agendamentos existentes permanecem; Perfil e senha permanecem acessíveis; tentativas bloqueadas não geram registro.
**Resposta do usuário:** _(a preencher)_

---

### Grupo D: Telas, auditoria e ambiente

#### PEND-25: Conteúdo do Dashboard

**Prioridade:** Média. **Requisitos afetados:** 22.
**Por que importa:** o prompt cita "Dashboard" sem detalhar o conteúdo.

**Perguntas:**
1. Que informações o Administrador precisa ver ao abrir o Dashboard?
2. Alguma delas é indispensável para validar o MVP?

**Sugestão provisória (não aprovada):** ver SUG-05. Sem resposta, o Dashboard terá somente os itens já exigidos em outras funções (por exemplo, acesso à lista de Alunos com pendência).
**Resposta do usuário:** _(a preencher)_

#### PEND-26: Conteúdo de Configurações

**Prioridade:** Média. **Requisitos afetados:** 23.
**Por que importa:** o prompt cita "Configurações" e "limite configurável futuramente", mas não lista itens do MVP.

**Perguntas:**
1. Que itens o Administrador altera em Configurações no MVP (horários bloqueados, funcionamento, limite máximo de recorrência, outros)?
2. O limite máximo de recorrência é editável no MVP, ou fica fixo em 12 meses e editável em versão futura (como o prompt indica)?

**Sugestão provisória (não aprovada):** o limite fica armazenado como parâmetro, com valor 12 e sem edição na interface do MVP; os demais itens dependem de PEND-01 e PEND-03.
**Resposta do usuário:** _(a preencher)_

#### PEND-27: Auditoria

**Prioridade:** Média. **Requisitos afetados:** 24.
**Por que importa:** "registrar todas as operações relevantes" exige definir "relevante", quem consulta e por quanto tempo.

**Perguntas:**
1. Confirma a lista mínima da regra RD-10?
2. Login bem-sucedido, login recusado e tentativas bloqueadas devem ser registrados?
3. O Administrador precisa consultar o registro de auditoria em alguma tela (não há tela de auditoria na lista do prompt)?
4. Por quanto tempo os registros são mantidos?
5. Em alterações, o registro guarda o valor anterior e o novo?

**Sugestão provisória (não aprovada):** lista mínima de RD-10; login não registrado; sem tela de consulta no MVP (SUG-03); retenção indefinida; valores anterior e novo guardados.
**Resposta do usuário:** _(a preencher)_

#### PEND-28: Canais (mobile e web) por perfil

**Prioridade:** Média. **Requisitos afetados:** 21, 22.
**Por que importa:** o roadmap prevê etapas mobile e web, mas não diz qual perfil usa qual canal.

**Perguntas:**
1. O Aluno usa aplicativo mobile, web ou ambos?
2. O Administrador usa aplicativo mobile, web ou ambos?
3. Todas as funções de cada perfil precisam existir em cada canal?

**Sugestão provisória (não aprovada):** sem definição até a resposta; a decisão técnica fica para a etapa de arquitetura.
**Resposta do usuário:** _(a preencher)_

#### PEND-29: Moeda, idioma e formatos

**Prioridade:** Baixa. **Requisitos afetados:** todos.

**Perguntas:**
1. A moeda é Real (BRL) e o idioma da interface é português do Brasil, sem outros idiomas no MVP?
2. Formato de data e hora: dd/mm/aaaa e 24 horas?

**Sugestão provisória (não aprovada):** BRL, pt-BR, dd/mm/aaaa, 24 horas.
**Resposta do usuário:** _(a preencher)_

#### PEND-30: Dados de demonstração

**Prioridade:** Baixa. **Requisitos afetados:** 1.

**Perguntas:**
1. Além das duas contas iniciais, o ambiente de demonstração deve ter Alunos, agendamentos e mensalidades de exemplo? Quantos e com quais situações (por exemplo, um Aluno com pendência)?
2. Os dados de exemplo podem ser fictícios?

**Sugestão provisória (não aprovada):** poucos Alunos fictícios cobrindo os cenários principais (acesso normal, acesso com pendência, recorrência).
**Resposta do usuário:** _(a preencher)_

## 5. Sugestões (NÃO fazem parte do escopo)

Estas ideias não foram solicitadas. Nenhuma será incluída sem aprovação explícita.

| ID | Sugestão | Relacionada a |
|---|---|---|
| SUG-01 | Exibir, além da frequência contratada, quantas aulas o Aluno já usou e quantas restam na semana. | RN-14 |
| SUG-02 | Permitir que o Aluno altere a própria senha em Perfil. | PEND-12 |
| SUG-03 | Tela para o Administrador consultar o registro de auditoria. | PEND-27 |
| SUG-04 | Filtros na agenda geral por Aluno, período e situação. | PEND-10 |
| SUG-05 | Indicadores no Dashboard: Alunos com pendência, aulas do dia, vencimentos dos próximos dias. | PEND-25 |
| SUG-06 | Campo de motivo (opcional ou obrigatório) em cancelamento e transferência. | PEND-07 |
| SUG-07 | Antecedência mínima configurável pelo Administrador para cancelar e transferir. | PEND-04 |
| SUG-08 | Inativação de Aluno, com regras sobre agendamentos e mensalidades futuras. | PEND-14 |
| SUG-09 | Forma de pagamento e observação no registro de pagamento. | PEND-19 |
| SUG-10 | Estorno de pagamento preservando o registro original. | PEND-20 |
| SUG-11 | Prévia das datas válidas e inválidas antes de confirmar uma recorrência. | PEND-09 |
| SUG-12 | Cancelar a série inteira (todas as ocorrências futuras) em uma única ação. | PEND-08 |
| SUG-13 | Lembretes e notificações de aula e de vencimento. | Não mencionado |
| SUG-14 | Exportação de relatórios financeiros e de agenda. | Não mencionado |
| SUG-15 | Bloqueio temporário de login após tentativas incorretas e expiração de sessão. | PEND-12 |
| SUG-16 | Dados de demonstração além das duas contas iniciais. | PEND-30 |

## 6. Glossário resumido

| Termo | Definição |
|---|---|
| Agendamento | Reserva de uma aula para um Aluno em data e horário. Situação: Agendado ou Cancelado. |
| Ocorrência | Agendamento individual de uma série recorrente. |
| Frequência semanal | Quantidade de aulas por semana contratada individualmente para o Aluno. |
| Semana | Segunda-feira 00:00 a domingo 23:59:59, em America/Sao_Paulo. |
| Mensalidade | Registro financeiro de um mês de um Aluno. Situação: Em aberto, Atrasada ou Paga. |
| Acesso com pendência | Situação do Aluno com ao menos uma mensalidade atrasada. |
| Horário bloqueado | Data e horário que o sistema não aceita para agendamento. |

O glossário completo está em `.kiro/specs/vittanexo-mvp/requirements.md`.
