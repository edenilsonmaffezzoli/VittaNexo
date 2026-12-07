# Requirements Document

> **Substituição parcial (07/12/2026):** os Requisitos 1, 13 e 14 desta especificação foram substituídos pela especificação `.kiro/specs/client-management`. Lá ficam o cadastro de contas (o ADM cadastra o Cliente e o Cliente cadastra o Aluno, sempre com senha provisória), a redefinição de senha (o ADM redefine a do Cliente e o Cliente redefine a do Aluno) e a troca obrigatória de senha no primeiro acesso. Os perfis passaram a ser ADM (`Admin`), Cliente (`Client`) e Aluno (`Student`). Os demais requisitos daqui (refresh token, sessões, bloqueio por tentativas, token fora do `localStorage`) continuam valendo e ainda não foram implementados.

> Documento de Requisitos da Autenticação Integrada do VittaNexo, escrito em português do Brasil. Os títulos estruturais em inglês seguem o formato exigido pela ferramenta de especificação. As palavras-chave EARS (WHEN, WHILE, IF, THEN, WHERE, THE, SHALL) permanecem em inglês por convenção do formato.

## Introduction

Esta especificação detalha a autenticação integrada do VittaNexo para os três componentes aprovados: website (React, TypeScript, Vite), aplicativo mobile (React Native, Expo, Expo Router) e backend (ASP.NET Core .NET 10, C#, EF Core, PostgreSQL). Ela **estende** a especificação aprovada `vittanexo-mvp` (requisitos 1 e 2, ADR-02, ADR-03, ADR-08 e ADR-09) e **não cria funcionalidades além de autenticação**: login, validação de credenciais, emissão e renovação de tokens, sessões, logout, revogação, identificação do usuário autenticado, proteção de rotas, tratamento de sessão expirada, proteção contra força bruta, bloqueio temporário, redefinição de senha assistida pelo Administrador e auditoria desses eventos.

Esta é a fase de **requisitos**. Design técnico (endpoints detalhados, DTOs, modelo de dados, fluxos) e tarefas pertencem às fases seguintes. Nenhum código é implementado nesta fase.

### Decisões aprovadas pelo usuário na clarificação

| # | Decisão | Efeito nesta especificação |
|---|---|---|
| D-1 | Cadastro somente pelo Administrador. Não há tela pública de cadastro nem auto-cadastro. | "Cadastro" é a criação de conta pelo Administrador em `POST /api/students`, sem endpoint público. Mantém RN-03 e MVP 1.4 e 13.2. Requisito 1. |
| D-2 | Recuperação de senha assistida pelo Administrador. Sem provedor de e-mail e sem link enviado ao Aluno. | O Administrador redefine a senha por `PUT /api/students/{id}/credentials`. Mantém a premissa de PEND-12. Requisito 13. |
| D-3 | Manter a entidade `User` própria com hash de senha (ADR-03). Bloqueio, refresh token, sessões e redefinição ficam em tabelas próprias, sem o ASP.NET Core Identity completo. | Justificativa na seção "Relação com decisões do vittanexo-mvp". |
| D-4 | Access token de 5 minutos, refresh token de 24 horas, uma sessão por canal (no máximo uma web e uma mobile por usuário). Novo login no mesmo canal revoga a sessão anterior. Valores configuráveis em Settings (ADR-09). | Requisitos 4, 5, 6 e 22. |

### Convenções deste documento

- `[RN-nn]`, `[RD-nn]` e `[PEND-nn]` referenciam `docs/requirements/BUSINESS-RULES.md`. `[MVP-n.m]` referencia o critério de aceite `n.m` de `.kiro/specs/vittanexo-mvp/requirements.md`.
- `[AUTH-PREM-nn]` marca uma **premissa a validar**: valor ou comportamento proposto por esta especificação que o usuário **não aprovou**. A premissa vale como provisória e a resposta do usuário prevalece. A lista está na seção "Premissas a validar".
- `[AUTH-PEND-nn]` marca uma **pendência aberta** (pergunta ao usuário), com sugestão provisória. A lista está na seção "Pendências abertas".
- Perfis nos contratos: `Aluno` e `Administrador` (ver Requisito 23).
- Os valores numéricos entre parênteses que vêm de decisão D-4 são os valores iniciais dos parâmetros de Settings.

### Estado atual do código (lacunas a fechar)

O usuário informou, na clarificação, que o código existente de autenticação nunca foi compilado nem testado. Esta fase não inspecionou o código; as lacunas abaixo vêm dessa informação.

| Lacuna informada | Requisitos que a fecham |
|---|---|
| JWT com validade de 8 horas e sem refresh token | 4, 5, 22 |
| Segredo de assinatura do JWT com valor padrão no código ou na configuração | 19 |
| Ausência de bloqueio por tentativas incorretas | 12 |
| Usuários de demonstração sem vínculo com `Student` | 20 |
| Website armazenando tokens em `localStorage` | 17 |
| `AuthService` sem identificador de sessão (`sessionId`) nem identificador de token (`jti`) | 4, 6, 8 |
| Perfis `Student` e `Admin` no código, divergentes de `Aluno` e `Administrador` do design aprovado | 23 |

## Glossary

- **Sistema**: o VittaNexo como um todo, incluindo API, Cliente_Web e Cliente_Mobile.
- **API**: o backend ASP.NET Core do VittaNexo, processo único e modular.
- **Módulo_de_Identidade**: parte da API responsável por contas, autenticação, sessões e tokens (Identity).
- **Módulo_de_Alunos**: parte da API responsável pelo cadastro de Alunos (Students).
- **Módulo_de_Auditoria**: parte da API responsável pelos Registros_de_Auditoria (Audit).
- **Módulo_de_Configurações**: parte da API responsável pelos parâmetros de domínio (Settings).
- **Cliente_Web**: o website React do VittaNexo, executado em navegador.
- **Cliente_Mobile**: o aplicativo React Native com Expo do VittaNexo.
- **Cliente**: Cliente_Web ou Cliente_Mobile.
- **Canal**: meio de acesso de uma Sessão. Os valores possíveis são `Web` e `Mobile`.
- **Perfil**: papel do Usuário. Os valores possíveis nos contratos são `Aluno` e `Administrador`.
- **Aluno**: Usuário com Perfil `Aluno`, vinculado a um registro de Aluno cadastrado pelo Administrador. Equivale a `Student` no código existente.
- **Administrador**: Usuário com Perfil `Administrador`. Equivale a `Admin` no código existente.
- **Usuário**: pessoa que possui uma Conta.
- **Conta**: registro de acesso de um Usuário, com nome de usuário, hash de senha e Perfil.
- **Nome_de_Usuário_Normalizado**: nome de usuário após remoção de espaços nas extremidades e conversão para minúsculas, usado em toda comparação.
- **Credenciais**: par formado por nome de usuário e senha.
- **Credenciais_Iniciais**: contas de demonstração do MVP. Aluno: `usuarioteste` / `senhateste`. Administrador: `usuarioadm` / `senhaadm`.
- **Conta_Semente**: Conta criada pela rotina de dados de demonstração e marcada como tal (`IsSeedAccount`).
- **Sessão**: vínculo entre um Usuário e um Canal, criado por um login bem-sucedido. Possui identificador, Canal, data de criação, data do último uso e situação (Ativa, Encerrada, Revogada ou Expirada).
- **Access_Token**: JWT de curta duração que autoriza chamadas à API e identifica o Usuário, o Perfil, a Sessão e o próprio token.
- **Refresh_Token**: valor opaco, aleatório e de uso único que permite obter um novo par de tokens enquanto a Sessão estiver Ativa.
- **Rotação**: emissão de um novo Refresh_Token a cada renovação, com invalidação do Refresh_Token apresentado.
- **Reuso_de_Refresh_Token**: apresentação de um Refresh_Token que já foi usado em uma Rotação.
- **Segredo_de_Assinatura**: chave secreta com que a API assina e valida o Access_Token.
- **Tentativa_Falha**: tentativa de login recusada por Credenciais inválidas.
- **Bloqueio_Temporário**: período em que a API recusa tentativas de login para um Nome_de_Usuário_Normalizado.
- **Senha_Temporária**: senha gerada pelo Módulo_de_Identidade em uma redefinição feita pelo Administrador.
- **Troca_Obrigatória_de_Senha**: estado de uma Conta que só pode alterar a senha, encerrar a Sessão e consultar a própria identidade. Depende de [AUTH-PREM-01].
- **Cookie_de_Sessão**: cookie que transporta Access_Token ou Refresh_Token no Canal `Web`.
- **Token_Anti_CSRF**: valor emitido pela API e enviado pelo Cliente_Web em cabeçalho para provar a origem de requisições que usam Cookie_de_Sessão.
- **Armazenamento_Seguro_Mobile**: o Expo SecureStore.
- **Ambiente_de_Produção**: ambiente que não é de desenvolvimento nem de demonstração.
- **Parâmetros_de_Autenticação**: parâmetros de Settings listados na seção "Parâmetros de autenticação em Settings".
- **Resposta_Genérica_de_Credenciais**: resposta 401 com motivo `CREDENCIAIS_INVALIDAS`, mesmo status, mesmo título e mesma mensagem para qualquer causa de recusa de Credenciais.
- **Registro_de_Auditoria**: registro imutável de uma operação, conforme [MVP-24].

## Requirements

### Requirement 1: Criação de conta exclusivamente pelo Administrador (cadastro)

**User Story:** Como Administrador, quero criar as contas de acesso dos Alunos, para que ninguém se cadastre sozinho no Sistema.

#### Acceptance Criteria

1. THE API SHALL aceitar a criação de uma Conta de Aluno exclusivamente por `POST /api/students`, executado por Administrador autenticado. [RN-03, MVP-1.4, MVP-13.2]
2. IF uma requisição sem autenticação solicita a criação de uma Conta, THEN THE API SHALL recusar a requisição com status 401.
3. IF um Aluno autenticado solicita a criação de uma Conta, THEN THE API SHALL recusar a requisição com status 403 e motivo `PERFIL_NAO_AUTORIZADO`.
4. WHEN o Administrador submete o cadastro de um Aluno com nome de usuário e senha inicial válidos, THE Módulo_de_Identidade SHALL criar uma Conta com Perfil `Aluno`, vinculada ao Aluno criado, armazenando somente o hash da senha. [PEND-12]
5. IF o Nome_de_Usuário_Normalizado informado já existe, THEN THE Módulo_de_Identidade SHALL recusar a criação com status 409 e motivo `USUARIO_JA_EXISTE`.
6. IF a senha inicial não atende à política de senha do Requisito 15, THEN THE Módulo_de_Identidade SHALL recusar a criação com status 422 e motivo `SENHA_FORA_DA_POLITICA`.
7. THE Cliente_Web SHALL omitir qualquer tela ou link de cadastro público.
8. THE Cliente_Mobile SHALL omitir qualquer tela ou link de cadastro público.

### Requirement 2: Login por usuário e senha e validação de credenciais

**User Story:** Como Aluno ou Administrador, quero entrar com usuário e senha, para acessar as funções do meu Perfil.

#### Acceptance Criteria

1. WHEN um Cliente envia Credenciais válidas de uma Conta sem Bloqueio_Temporário e um Canal válido, THE API SHALL criar uma Sessão e emitir um Access_Token e um Refresh_Token. [MVP-1.1]
2. THE API SHALL incluir na resposta de login bem-sucedido o Perfil, o identificador do Aluno quando o Perfil é `Aluno`, a data de expiração do Access_Token e o indicador de Troca_Obrigatória_de_Senha.
3. IF o nome de usuário não existe ou a senha não confere com o hash da Conta, THEN THE API SHALL responder com a Resposta_Genérica_de_Credenciais. [MVP-1.2, RD-08]
4. THE API SHALL comparar nomes de usuário pelo Nome_de_Usuário_Normalizado.
5. IF o nome de usuário ou a senha está ausente, vazio ou excede 256 caracteres, THEN THE API SHALL recusar a requisição com status 422 e motivo `DADO_OBRIGATORIO_INVALIDO`, sem verificar hash de senha.
6. THE API SHALL determinar o Perfil exclusivamente a partir da Conta, ignorando qualquer Perfil informado pelo Cliente.
7. IF uma Conta de Perfil `Aluno` não possui Aluno vinculado, THEN THE API SHALL recusar o login com a Resposta_Genérica_de_Credenciais e registrar o problema de integridade no log do servidor, sem dados sensíveis.
8. WHEN o mesmo endpoint de login recebe Credenciais de um Administrador, THE API SHALL autenticá-lo pelo mesmo fluxo aplicado ao Aluno. [RD-07]

### Requirement 3: Identificação do Canal no login

**User Story:** Como Administrador do Sistema, quero que cada sessão pertença a um Canal conhecido, para aplicar a regra de uma sessão por canal sem confiar no cliente para autorização.

#### Acceptance Criteria

1. THE API SHALL exigir o campo `channel` no corpo da requisição de login, com valor `Web` ou `Mobile`.
2. IF o campo `channel` está ausente ou possui valor diferente de `Web` e `Mobile`, THEN THE API SHALL recusar a requisição com status 400 e motivo `CANAL_INVALIDO`.
3. THE API SHALL usar o valor de `channel` somente para escolher a vaga de Sessão do Usuário e a forma de entrega dos tokens.
4. THE API SHALL ignorar o valor de `channel` em toda decisão de autorização, inclusive Perfil, isolamento de dados e acesso a rotas.
5. WHEN uma Sessão é criada, THE Módulo_de_Identidade SHALL gravar o Canal na Sessão e incluí-lo no Access_Token.
6. WHILE uma Sessão está Ativa, THE API SHALL usar o Canal gravado na Sessão em renovações e verificações, ignorando qualquer novo valor enviado pelo Cliente.
7. WHEN o Canal da Sessão é `Web`, THE API SHALL entregar os tokens por Cookie_de_Sessão e omitir os tokens do corpo da resposta.
8. WHEN o Canal da Sessão é `Mobile`, THE API SHALL entregar os tokens no corpo da resposta e omitir Cookie_de_Sessão.

### Requirement 4: Emissão e validação do Access_Token e do Refresh_Token

**User Story:** Como Cliente, quero tokens de curta duração com identificação da sessão, para limitar o dano de um token vazado.

#### Acceptance Criteria

1. THE API SHALL emitir Access_Token com validade igual ao parâmetro `Auth.AccessTokenMinutes` (valor inicial: 5 minutos). [D-4]
2. THE API SHALL incluir no Access_Token o identificador do Usuário, o Perfil, o identificador do Aluno quando o Perfil é `Aluno`, o Canal, o identificador da Sessão (`sid`), o identificador único do token (`jti`), a emissão e a expiração.
3. THE API SHALL excluir do Access_Token senha, hash de senha e dados cadastrais além dos listados no critério 2.
4. THE API SHALL emitir Refresh_Token com valor aleatório de, no mínimo, 256 bits de entropia e validade igual ao parâmetro `Auth.RefreshTokenHours` (valor inicial: 24 horas). [D-4, AUTH-PREM-07]
5. THE Módulo_de_Identidade SHALL armazenar o Refresh_Token somente na forma de hash irreversível.
6. THE API SHALL validar em cada requisição autenticada a assinatura, o emissor, o público, a expiração e o algoritmo configurado do Access_Token, com tolerância de relógio de, no máximo, 30 segundos.
7. IF o Access_Token está expirado, THEN THE API SHALL responder 401 com motivo `SESSAO_EXPIRADA`.
8. IF o Access_Token é malformado, possui assinatura inválida ou usa algoritmo diferente do configurado, THEN THE API SHALL responder 401 com motivo `SESSAO_ENCERRADA`.
9. IF a Sessão identificada pelo `sid` do Access_Token não está Ativa, THEN THE API SHALL responder 401 com motivo `SESSAO_ENCERRADA` na própria requisição, sem aguardar a expiração do Access_Token.
10. THE API SHALL incluir o cabeçalho `Cache-Control: no-store` em toda resposta que entrega ou renova tokens.

### Requirement 5: Renovação por Refresh_Token com Rotação

**User Story:** Como Cliente, quero renovar a sessão sem pedir a senha novamente, para manter o uso contínuo com tokens de curta duração.

#### Acceptance Criteria

1. WHEN um Cliente apresenta um Refresh_Token válido de uma Sessão Ativa, THE API SHALL emitir um novo Access_Token e um novo Refresh_Token e marcar o Refresh_Token apresentado como usado.
2. THE API SHALL contar a validade do novo Refresh_Token a partir da sua emissão.
3. IF um Reuso_de_Refresh_Token ocorre, THEN THE Módulo_de_Identidade SHALL revogar a Sessão correspondente, inclusive o Refresh_Token mais recente, e THE API SHALL responder 401 com motivo `SESSAO_ENCERRADA`.
4. IF o Refresh_Token apresentado está expirado, é desconhecido ou pertence a Sessão revogada, THEN THE API SHALL responder 401 com motivo `SESSAO_ENCERRADA`, sem distinguir a causa na resposta.
5. WHEN duas requisições simultâneas apresentam o mesmo Refresh_Token válido, THE API SHALL aceitar no máximo uma delas. [AUTH-PREM-06]
6. WHEN uma renovação é concluída, THE API SHALL reler da Conta o Perfil e o vínculo com o Aluno e emitir o novo Access_Token com esses valores.
7. WHEN uma renovação é concluída, THE Módulo_de_Identidade SHALL atualizar a data do último uso da Sessão.
8. WHEN o Canal da Sessão é `Web`, THE API SHALL receber o Refresh_Token pelo Cookie_de_Sessão.
9. WHEN o Canal da Sessão é `Mobile`, THE API SHALL receber o Refresh_Token no corpo da requisição.

### Requirement 6: Uma Sessão por Canal

**User Story:** Como Administrador do Sistema, quero no máximo uma sessão ativa por canal para cada usuário, para limitar o uso simultâneo de uma conta.

#### Acceptance Criteria

1. THE Módulo_de_Identidade SHALL manter, por Usuário e por Canal, no máximo o número de Sessões Ativas definido por `Auth.MaxSessionsPerChannel` (valor inicial: 1). [D-4]
2. WHEN um login é concluído em um Canal no qual o Usuário já possui Sessão Ativa, THE Módulo_de_Identidade SHALL revogar a Sessão anterior antes de ativar a nova.
3. WHEN a Sessão anterior é revogada por novo login, THE API SHALL recusar o Access_Token e o Refresh_Token dessa Sessão com 401 e motivo `SESSAO_ENCERRADA`.
4. WHILE um Usuário possui Sessão Ativa no Canal `Web`, THE Módulo_de_Identidade SHALL permitir uma Sessão Ativa simultânea no Canal `Mobile`, sem que uma afete a outra.
5. WHEN dois logins simultâneos do mesmo Usuário ocorrem no mesmo Canal, THE Módulo_de_Identidade SHALL manter exatamente uma Sessão Ativa nesse Canal ao final das duas operações.

### Requirement 7: Logout

**User Story:** Como Usuário, quero encerrar minha sessão, para que ninguém reutilize o acesso do meu dispositivo.

#### Acceptance Criteria

1. WHEN um Cliente solicita logout com Access_Token ou Refresh_Token válido, THE API SHALL revogar a Sessão correspondente e responder com sucesso.
2. WHEN o logout é solicitado no Canal `Web`, THE API SHALL instruir o navegador a remover os Cookies_de_Sessão da Sessão.
3. WHEN o Access_Token está expirado e o Refresh_Token da Sessão ainda é válido, THE API SHALL aceitar o logout e revogar a Sessão.
4. WHEN o logout é solicitado para uma Sessão que já não está Ativa, THE API SHALL responder com sucesso, sem alterar outra Sessão.
5. WHEN o Usuário aciona logout no Cliente_Mobile, THE Cliente_Mobile SHALL remover os tokens do Armazenamento_Seguro_Mobile, mesmo que a API esteja inacessível.
6. WHEN o Usuário aciona logout no Cliente_Web, THE Cliente_Web SHALL descartar o estado de autenticação em memória e navegar para a tela de login.

### Requirement 8: Controle e revogação de sessões

**User Story:** Como Usuário ou Administrador, quero ver e revogar sessões, para encerrar acessos que não reconheço ou que não devem continuar.

#### Acceptance Criteria

1. WHEN um Usuário autenticado consulta as próprias Sessões, THE API SHALL listar as Sessões Ativas com identificador, Canal, data de criação e data do último uso, sem expor tokens nem hashes.
2. WHEN um Usuário autenticado solicita a revogação de uma Sessão própria, THE API SHALL revogar a Sessão indicada.
3. IF um Aluno solicita a revogação de Sessão pertencente a outro Usuário, THEN THE API SHALL recusar a requisição com status 403 e motivo `REGISTRO_DE_OUTRO_ALUNO`.
4. WHEN um Administrador solicita a revogação de todas as Sessões de um Aluno, THE API SHALL revogar todas as Sessões Ativas desse Aluno.
5. WHEN uma Sessão é revogada, THE API SHALL recusar o Access_Token e o Refresh_Token dessa Sessão na requisição seguinte.
6. WHEN o Administrador redefine a senha de um Aluno, THE Módulo_de_Identidade SHALL revogar todas as Sessões Ativas desse Aluno.
7. WHEN um Usuário altera a própria senha, THE Módulo_de_Identidade SHALL revogar todas as Sessões Ativas desse Usuário, exceto a Sessão que executou a alteração.

### Requirement 9: Identificação do usuário autenticado

**User Story:** Como Cliente, quero consultar quem está autenticado, para montar a interface do Perfil correto sem confiar em dados locais.

#### Acceptance Criteria

1. WHEN um Cliente autenticado consulta `GET /api/me`, THE API SHALL retornar o identificador do Usuário, o nome de usuário, o Perfil, o identificador do Aluno quando o Perfil é `Aluno`, o Canal da Sessão e o indicador de Troca_Obrigatória_de_Senha.
2. THE API SHALL excluir da resposta de `GET /api/me` hash de senha, tokens e identificadores de outras Sessões.
3. IF `GET /api/me` é chamado sem Access_Token válido, THEN THE API SHALL responder 401.
4. WHEN o Cliente_Web é carregado, THE Cliente_Web SHALL consultar `GET /api/me` para determinar se há Sessão Ativa, sem usar dados de Perfil guardados no navegador.
5. WHEN o Cliente_Mobile é iniciado com tokens no Armazenamento_Seguro_Mobile, THE Cliente_Mobile SHALL consultar `GET /api/me`, executando antes a renovação do Requisito 11 se a API responder `SESSAO_EXPIRADA`.

### Requirement 10: Proteção de rotas e autorização

**User Story:** Como proprietário do negócio, quero que rotas e funções fiquem protegidas por autenticação e Perfil, para impedir acesso indevido.

#### Acceptance Criteria

1. THE API SHALL exigir autenticação em todos os endpoints, exceto login, renovação e logout. [MVP-2.5]
2. IF um Usuário autenticado chama um endpoint exclusivo de outro Perfil, THEN THE API SHALL responder 403 com motivo `PERFIL_NAO_AUTORIZADO`. [MVP-2.3]
3. THE API SHALL decidir autorização pelo Perfil do Access_Token validado e pela situação da Sessão, aplicada no caso de uso conforme ADR-08, e não apenas em atributos do controlador.
4. WHILE a situação de autenticação do Cliente_Web ainda não foi determinada, THE Cliente_Web SHALL exibir um indicador de carregamento e omitir o conteúdo de rotas protegidas.
5. IF um visitante sem Sessão Ativa abre uma rota protegida no Cliente_Web, THEN THE Cliente_Web SHALL navegar para a tela de login.
6. IF um visitante sem Sessão Ativa abre uma rota protegida no Cliente_Mobile, THEN THE Cliente_Mobile SHALL navegar para a tela de login.
7. IF um Aluno abre uma rota exclusiva do Administrador em um Cliente, THEN THE Cliente SHALL navegar para a página inicial do Aluno.
8. THE Cliente SHALL tratar o controle de rotas apenas como apresentação e SHALL basear toda decisão de acesso nas respostas da API.

### Requirement 11: Tratamento de sessão expirada nos Clientes

**User Story:** Como Usuário, quero que a sessão seja renovada sem interrupção e que, quando não for possível, eu volte ao login de forma clara, para não perder o contexto nem ver erros confusos.

#### Acceptance Criteria

1. WHEN a API responde 401 com motivo `SESSAO_EXPIRADA` a uma requisição, THE Cliente SHALL solicitar uma renovação por Refresh_Token e repetir a requisição original uma única vez com o novo Access_Token.
2. WHILE uma renovação está em andamento, THE Cliente SHALL aguardar essa renovação nas demais requisições e SHALL usar seu resultado, sem enviar uma segunda renovação com o mesmo Refresh_Token.
3. IF a renovação responde 401, THEN THE Cliente SHALL descartar os dados de sessão locais e navegar para a tela de login com a mensagem "Sua sessão expirou. Entre novamente."
4. IF a requisição repetida após a renovação responde 401, THEN THE Cliente SHALL descartar os dados de sessão locais e navegar para a tela de login, sem iniciar nova renovação.
5. IF a API responde 401 com motivo `SESSAO_ENCERRADA`, THEN THE Cliente SHALL omitir a tentativa de renovação, descartar os dados de sessão locais e navegar para a tela de login com a mensagem "Sua sessão foi encerrada. Entre novamente."
6. IF a renovação falha por erro de rede ou por resposta 5xx, THEN THE Cliente SHALL manter os dados de sessão locais e informar o erro ao Usuário, com opção de tentar novamente.
7. WHEN o Cliente_Mobile descarta os dados de sessão locais, THE Cliente_Mobile SHALL remover os tokens do Armazenamento_Seguro_Mobile.
8. WHEN o Cliente_Web descarta os dados de sessão locais, THE Cliente_Web SHALL solicitar à API a remoção dos Cookies_de_Sessão.

### Requirement 12: Proteção contra força bruta e Bloqueio_Temporário

**User Story:** Como proprietário do negócio, quero limitar tentativas de login incorretas, para dificultar a descoberta de senhas.

#### Acceptance Criteria

1. WHEN um login é recusado por Credenciais inválidas, THE Módulo_de_Identidade SHALL incrementar o contador de Tentativas_Falhas do Nome_de_Usuário_Normalizado, mesmo que a Conta não exista.
2. WHEN o contador de Tentativas_Falhas de um Nome_de_Usuário_Normalizado atinge `Auth.Lockout.MaxFailedAttempts` dentro de `Auth.Lockout.WindowMinutes`, THE Módulo_de_Identidade SHALL aplicar Bloqueio_Temporário de `Auth.Lockout.DurationMinutes`. [AUTH-PREM-02]
3. WHILE um Bloqueio_Temporário está em vigor para um Nome_de_Usuário_Normalizado, THE API SHALL recusar todo login desse nome, inclusive com senha correta, com status 429, motivo `AUTENTICACAO_TEMPORARIAMENTE_BLOQUEADA` e cabeçalho `Retry-After`, sem verificar o hash de senha.
4. THE API SHALL aplicar a mesma resposta de Bloqueio_Temporário a nomes de usuário existentes e inexistentes.
5. WHEN um login é concluído com sucesso, THE Módulo_de_Identidade SHALL zerar o contador de Tentativas_Falhas do Nome_de_Usuário_Normalizado.
6. WHILE um Bloqueio_Temporário está em vigor, THE Módulo_de_Identidade SHALL manter a data de término original, sem prorrogá-la por novas tentativas.
7. WHEN o Administrador redefine a senha de um Aluno, THE Módulo_de_Identidade SHALL encerrar o Bloqueio_Temporário e zerar o contador de Tentativas_Falhas desse Aluno.
8. THE API SHALL limitar as tentativas de login por endereço de origem a `Auth.RateLimit.LoginAttemptsPerWindow` dentro de `Auth.Lockout.WindowMinutes`, recusando o excedente com status 429 e motivo `AUTENTICACAO_TEMPORARIAMENTE_BLOQUEADA`. [AUTH-PREM-05]
9. THE Módulo_de_Identidade SHALL persistir contadores e Bloqueios_Temporários no banco de dados, de modo que sobrevivam à reinicialização da API.
10. WHILE um Bloqueio_Temporário está em vigor, THE Módulo_de_Identidade SHALL manter ativas as Sessões já existentes da Conta.

### Requirement 13: Recuperação de senha assistida pelo Administrador

**User Story:** Como Aluno que esqueceu a senha, quero que o Administrador redefina meu acesso, para voltar a usar o Sistema sem depender de e-mail.

#### Acceptance Criteria

1. THE API SHALL omitir qualquer endpoint público de recuperação ou redefinição de senha. [D-2]
2. THE Cliente SHALL exibir na tela de login a orientação "Esqueceu a senha? Procure o Administrador.", sem solicitar nem verificar nome de usuário.
3. WHEN o Administrador solicita a redefinição da senha de um Aluno por `PUT /api/students/{id}/credentials`, THE Módulo_de_Identidade SHALL gerar uma Senha_Temporária, substituir o hash da senha e retornar a Senha_Temporária ao Administrador somente nessa resposta. [AUTH-PREM-04]
4. THE Módulo_de_Identidade SHALL omitir a Senha_Temporária de logs, de Registros_de_Auditoria e de qualquer consulta posterior.
5. IF um Aluno solicita a redefinição de senha, THEN THE API SHALL recusar a requisição com status 403 e motivo `PERFIL_NAO_AUTORIZADO`.
6. IF o Aluno indicado não existe, THEN THE API SHALL recusar a requisição com status 404 ao Administrador.
7. WHEN a Senha_Temporária expira sem uso, THE API SHALL recusar login com ela por meio da Resposta_Genérica_de_Credenciais. [AUTH-PREM-04]
8. WHEN uma redefinição é concluída, THE Módulo_de_Identidade SHALL aplicar também os Requisitos 8.6 e 12.7.
9. THE Módulo_de_Auditoria SHALL registrar o Administrador autor, o Aluno afetado e a data e hora de cada redefinição. [AUTH-PEND-01]

### Requirement 14: Troca obrigatória da senha temporária no primeiro acesso [AUTH-PREM-01]

**User Story:** Como Aluno, quero trocar a senha que o Administrador me informou, para que somente eu conheça a minha senha.

> Este requisito depende da premissa [AUTH-PREM-01], que o usuário **não** pediu explicitamente e **não** aprovou. Ele permanece provisório até a validação. Se a premissa for rejeitada, o Requisito 14 é removido e a Senha_Temporária permanece válida até nova redefinição.

#### Acceptance Criteria

1. WHEN uma Conta é criada com senha inicial definida pelo Administrador ou redefinida com Senha_Temporária, THE Módulo_de_Identidade SHALL marcar a Conta com Troca_Obrigatória_de_Senha. [AUTH-PREM-01]
2. WHILE uma Conta está com Troca_Obrigatória_de_Senha, THE API SHALL permitir somente a alteração da própria senha, a consulta `GET /api/me`, a renovação e o logout, e SHALL recusar as demais operações com status 403 e motivo `TROCA_DE_SENHA_OBRIGATORIA`. [AUTH-PREM-01]
3. WHEN o Usuário submete a senha atual correta e uma nova senha válida, THE Módulo_de_Identidade SHALL substituir o hash, remover a Troca_Obrigatória_de_Senha e aplicar o Requisito 8.7. [AUTH-PREM-01]
4. IF a senha atual informada está incorreta, THEN THE API SHALL recusar a alteração com status 422 e motivo `SENHA_ATUAL_INCORRETA` e contar a recusa como Tentativa_Falha da Conta.
5. IF a nova senha é igual à senha atual ou não atende à política do Requisito 15, THEN THE API SHALL recusar a alteração com status 422 e motivo `SENHA_FORA_DA_POLITICA`.
6. WHEN a resposta de login ou `GET /api/me` indica Troca_Obrigatória_de_Senha, THE Cliente SHALL navegar para a tela de troca de senha e omitir as demais telas até a conclusão da troca.

### Requirement 15: Armazenamento e política de senha

**User Story:** Como proprietário do negócio, quero que as senhas fiquem protegidas e tenham um mínimo de qualidade, para reduzir o risco em caso de vazamento do banco de dados.

#### Acceptance Criteria

1. THE Módulo_de_Identidade SHALL armazenar a senha como hash lento com sal único por senha, produzido pelo componente de hash definido em ADR-03, de modo que o valor original não possa ser recuperado. [MVP-1.3, RD-08]
2. WHEN duas Contas recebem a mesma senha, THE Módulo_de_Identidade SHALL gerar valores de hash armazenados diferentes para cada Conta.
3. THE Módulo_de_Identidade SHALL aceitar senhas de 8 a 128 caracteres, na criação de Conta, na alteração e na redefinição. [AUTH-PREM-03]
4. THE Sistema SHALL omitir senhas e hashes de senha de respostas da API, de logs e de Registros_de_Auditoria.
5. THE Cliente SHALL omitir a senha digitada de logs e SHALL descartá-la da memória após o envio do login.
6. THE Cliente_Mobile SHALL omitir a persistência da senha digitada em qualquer armazenamento.

### Requirement 16: Proteção contra enumeração de usuários

**User Story:** Como proprietário do negócio, quero que um atacante não descubra quais usuários existem, para dificultar ataques direcionados.

#### Acceptance Criteria

1. IF o nome de usuário não existe ou a senha está incorreta, THEN THE API SHALL responder ao login com a Resposta_Genérica_de_Credenciais, com mesmo status, mesmo título, mesma mensagem e mesmo conjunto de cabeçalhos.
2. WHEN o nome de usuário não existe, THE API SHALL executar uma verificação de hash de senha de custo equivalente à de uma Conta existente.
3. THE API SHALL manter, em teste automatizado com 100 amostras por caso, diferença menor que 50 milissegundos entre os tempos medianos de resposta de login para usuário inexistente e para usuário existente com senha incorreta.
4. THE API SHALL omitir qualquer endpoint público que informe a existência de um nome de usuário.
5. THE API SHALL responder aos Bloqueios_Temporários conforme o Requisito 12.4.
6. THE API SHALL responder a toda falha de renovação com o mesmo motivo `SESSAO_ENCERRADA`, conforme o Requisito 5.4.
7. THE Cliente SHALL exibir ao Usuário a mensagem retornada pela API para falhas de login, sem mensagens específicas por campo.

### Requirement 17: Armazenamento de tokens e proteção CSRF no Cliente_Web

**User Story:** Como proprietário do negócio, quero que o website não exponha tokens a scripts, para reduzir o impacto de falhas de XSS.

#### Acceptance Criteria

1. WHEN o login do Canal `Web` é concluído, THE API SHALL definir o Access_Token e o Refresh_Token em Cookies_de_Sessão com atributos `HttpOnly`, `Secure` e `SameSite=Strict`. [AUTH-PREM-08]
2. THE API SHALL restringir o `Path` do Cookie_de_Sessão que contém o Refresh_Token aos endpoints de renovação e logout.
3. THE API SHALL definir o `Max-Age` de cada Cookie_de_Sessão igual à validade do respectivo token.
4. THE Cliente_Web SHALL omitir o armazenamento de tokens em `localStorage`, `sessionStorage`, IndexedDB, cookies legíveis por JavaScript e URLs.
5. WHEN o Cliente_Web é iniciado, THE Cliente_Web SHALL remover do `localStorage` qualquer token deixado por versões anteriores.
6. THE Cliente_Web SHALL enviar as requisições à API com envio de credenciais de cookie habilitado.
7. WHEN uma requisição autenticada por Cookie_de_Sessão usa o método POST, PUT, PATCH ou DELETE, THE API SHALL exigir um Token_Anti_CSRF válido em cabeçalho da requisição.
8. IF o Token_Anti_CSRF está ausente ou inválido, THEN THE API SHALL recusar a requisição com status 403 e motivo `CSRF_INVALIDO`.
9. IF o cabeçalho `Origin` está presente e não pertence às origens permitidas, THEN THE API SHALL recusar a requisição com status 403 e motivo `CSRF_INVALIDO`.
10. THE API SHALL configurar o CORS apenas com origens explícitas e credenciais habilitadas, sem uso de curinga.
11. WHEN uma requisição é autenticada por cabeçalho `Authorization` e não por Cookie_de_Sessão, THE API SHALL dispensar o Token_Anti_CSRF.

### Requirement 18: Armazenamento de tokens no Cliente_Mobile

**User Story:** Como proprietário do negócio, quero que o aplicativo guarde tokens em armazenamento protegido do dispositivo, para que outros aplicativos não os leiam.

#### Acceptance Criteria

1. THE Cliente_Mobile SHALL armazenar o Access_Token e o Refresh_Token exclusivamente no Armazenamento_Seguro_Mobile.
2. THE Cliente_Mobile SHALL omitir o uso de AsyncStorage, arquivos e logs para tokens e senhas.
3. WHEN uma renovação é concluída, THE Cliente_Mobile SHALL gravar o novo par de tokens no Armazenamento_Seguro_Mobile antes de usá-lo em outra requisição.
4. THE Cliente_Mobile SHALL enviar o Access_Token no cabeçalho `Authorization: Bearer`.
5. IF a leitura do Armazenamento_Seguro_Mobile falha, THEN THE Cliente_Mobile SHALL tratar o Usuário como não autenticado e navegar para a tela de login.

### Requirement 19: Segredos, algoritmo de assinatura e HTTPS

**User Story:** Como proprietário do negócio, quero que segredos nunca fiquem no código e que o tráfego em produção seja sempre cifrado, para proteger as sessões.

#### Acceptance Criteria

1. THE API SHALL obter o Segredo_de_Assinatura somente de variável de ambiente ou de cofre de segredos, sem valor padrão no código-fonte, em `appsettings` versionado ou em qualquer arquivo versionado.
2. IF o Segredo_de_Assinatura está ausente, tem menos de 32 bytes ou coincide com um valor de exemplo conhecido, THEN THE API SHALL recusar a inicialização em qualquer ambiente e registrar o motivo sem imprimir o valor.
3. THE API SHALL aceitar somente o algoritmo de assinatura configurado e recusar tokens com algoritmo `none`.
4. WHERE o ambiente é Ambiente_de_Produção, THE API SHALL redirecionar requisições HTTP para HTTPS e enviar o cabeçalho `Strict-Transport-Security` em todas as respostas HTTPS.
5. WHERE o ambiente é Ambiente_de_Produção, THE Cliente_Mobile SHALL recusar uma URL base da API que não use HTTPS.
6. THE API SHALL omitir de logs o Access_Token, o Refresh_Token, Cookies_de_Sessão, o cabeçalho `Authorization`, senhas e o Segredo_de_Assinatura.
7. THE API SHALL tratar todo Cookie_de_Sessão do Canal `Web` com atributo `Secure`, inclusive no ambiente de desenvolvimento.

### Requirement 20: Credenciais de demonstração

**User Story:** Como desenvolvedor, quero contas de demonstração no desenvolvimento, para validar o Sistema sem expor credenciais conhecidas em produção.

#### Acceptance Criteria

1. WHERE o ambiente é de desenvolvimento ou de demonstração, THE Sistema SHALL disponibilizar as Credenciais_Iniciais como Contas_Semente de Aluno e de Administrador. [RN-02, MVP-1.5]
2. WHEN a rotina de dados de demonstração cria a Conta_Semente de Aluno, THE Sistema SHALL vinculá-la a um Aluno existente, criado na mesma rotina.
3. WHERE o ambiente é Ambiente_de_Produção, THE Sistema SHALL operar sem criar Contas_Semente. [MVP-1.6]
4. IF existe uma Conta_Semente em Ambiente_de_Produção, THEN THE API SHALL recusar o login dessa Conta com a Resposta_Genérica_de_Credenciais e registrar um alerta no log do servidor.
5. THE Sistema SHALL omitir as Credenciais_Iniciais do código de produção dos Clientes.

### Requirement 21: Auditoria de eventos de autenticação

**User Story:** Como Administrador, quero que os eventos de autenticação fiquem registrados sem dados secretos, para investigar acessos suspeitos.

#### Acceptance Criteria

1. WHEN um dos eventos a seguir ocorre, THE Módulo_de_Auditoria SHALL criar um Registro_de_Auditoria: login bem-sucedido, login recusado, aplicação de Bloqueio_Temporário, logout, renovação concluída, Reuso_de_Refresh_Token, revogação de Sessão, substituição de Sessão por novo login no mesmo Canal, redefinição de senha pelo Administrador e alteração de senha pelo Usuário.
2. THE Módulo_de_Auditoria SHALL gravar em cada registro de autenticação o tipo do evento, a data e hora em UTC, o resultado, o Canal quando conhecido, o endereço de origem, o identificador do Usuário quando a Conta foi identificada e o identificador da Sessão quando existir.
3. THE Módulo_de_Auditoria SHALL omitir dos registros senhas, hashes, Access_Token, Refresh_Token, Senha_Temporária, cookies e, para nomes de usuário que não correspondem a Conta, o nome informado.
4. WHEN um login é recusado para nome de usuário inexistente, THE Módulo_de_Auditoria SHALL criar o registro sem identificador de Usuário.
5. THE Módulo_de_Auditoria SHALL manter os registros de autenticação sem alteração e sem exclusão. [MVP-24.4]
6. IF a gravação do Registro_de_Auditoria falha em uma operação que altera o estado de Sessão ou de senha, THEN THE API SHALL desfazer a operação e responder com status 500 genérico.
7. THE Módulo_de_Auditoria SHALL registrar eventos de login, de acordo com esta especificação, em substituição à premissa de PEND-27 de que o login não é registrado.

### Requirement 22: Parâmetros de autenticação configuráveis

**User Story:** Como proprietário do negócio, quero que prazos e limites de autenticação possam mudar sem nova implantação, para ajustar a política de segurança.

#### Acceptance Criteria

1. THE Módulo_de_Configurações SHALL manter os Parâmetros_de_Autenticação com os valores iniciais listados na seção "Parâmetros de autenticação em Settings". [ADR-09]
2. THE API SHALL ler os Parâmetros_de_Autenticação do Módulo_de_Configurações a cada emissão de token, criação de Sessão e verificação de bloqueio, sem constantes de código para esses valores.
3. WHEN um Parâmetro_de_Autenticação é alterado, THE API SHALL aplicar o novo valor somente a tokens e Sessões emitidos após a alteração.
4. IF um Parâmetro_de_Autenticação está ausente ou possui valor inválido na inicialização, THEN THE API SHALL recusar a inicialização e registrar o nome do parâmetro.

### Requirement 23: Nomenclatura única de Perfis nos contratos

**User Story:** Como desenvolvedor, quero um único nome para cada Perfil em API, web e mobile, para evitar divergências entre os três componentes.

#### Acceptance Criteria

1. THE API SHALL usar os valores `Aluno` e `Administrador` para Perfil em claims de token, respostas e contratos.
2. THE API SHALL omitir os valores `Student` e `Admin` de claims de token, respostas e contratos, convertendo no limite da aplicação os nomes usados no código existente (`Student` para `Aluno`, `Admin` para `Administrador`).
3. THE Cliente_Web SHALL usar os valores `Aluno` e `Administrador` em todo código que decide navegação por Perfil.
4. THE Cliente_Mobile SHALL usar os valores `Aluno` e `Administrador` em todo código que decide navegação por Perfil.
5. IF um Access_Token contém um valor de Perfil diferente de `Aluno` e `Administrador`, THEN THE API SHALL responder 401 com motivo `SESSAO_ENCERRADA`.

### Requirement 24: Formato das respostas de erro de autenticação

**User Story:** Como desenvolvedor de Cliente, quero erros de autenticação padronizados, para tratá-los de forma previsível.

#### Acceptance Criteria

1. THE API SHALL responder erros de autenticação e autorização no formato Problem Details (RFC 7807), com os campos `type`, `title`, `status` e `reason`, conforme o catálogo de motivos desta especificação.
2. THE API SHALL omitir de respostas de erro rastros de pilha, nomes de classes internas e mensagens de exceção.
3. WHEN a API responde 401, THE API SHALL incluir o cabeçalho `WWW-Authenticate`.
4. THE Cliente SHALL decidir o comportamento diante de erros de autenticação pelo campo `reason`, e não pelo texto da mensagem.

## Parâmetros de autenticação em Settings

Valores iniciais. Os de **D-4** vêm de decisão aprovada. Os marcados com premissa são provisórios.

| Chave | Valor inicial | Origem |
|---|---|---|
| `Auth.AccessTokenMinutes` | 5 | D-4 |
| `Auth.RefreshTokenHours` | 24 | D-4 |
| `Auth.MaxSessionsPerChannel` | 1 | D-4 |
| `Auth.Lockout.MaxFailedAttempts` | 5 | [AUTH-PREM-02] |
| `Auth.Lockout.WindowMinutes` | 15 | [AUTH-PREM-02] |
| `Auth.Lockout.DurationMinutes` | 15 | [AUTH-PREM-02] |
| `Auth.RateLimit.LoginAttemptsPerWindow` | 20 por endereço de origem | [AUTH-PREM-05] |
| `Auth.Password.MinLength` / `Auth.Password.MaxLength` | 8 / 128 | [AUTH-PREM-03] |
| `Auth.TemporaryPassword.ValidityHours` | 24 | [AUTH-PREM-04] |
| `Auth.RefreshReuseGraceSeconds` | 0 | [AUTH-PREM-06] |

## Catálogo de motivos de autenticação

Estende o catálogo de motivos do design do `vittanexo-mvp`. Os motivos já existentes (`CREDENCIAIS_INVALIDAS`, `PERFIL_NAO_AUTORIZADO`, `REGISTRO_DE_OUTRO_ALUNO`, `DADO_OBRIGATORIO_INVALIDO`) são mantidos.

| `reason` | HTTP | Origem |
|---|---|---|
| `CREDENCIAIS_INVALIDAS` | 401 | Req. 2.3, 16.1 |
| `SESSAO_EXPIRADA` | 401 | Req. 4.7 (aciona renovação no Cliente) |
| `SESSAO_ENCERRADA` | 401 | Req. 4.8, 4.9, 5.3, 5.4, 23.5 (não aciona renovação) |
| `AUTENTICACAO_TEMPORARIAMENTE_BLOQUEADA` | 429 | Req. 12.3, 12.8 |
| `CANAL_INVALIDO` | 400 | Req. 3.2 |
| `USUARIO_JA_EXISTE` | 409 | Req. 1.5 |
| `SENHA_FORA_DA_POLITICA` | 422 | Req. 1.6, 14.5 |
| `SENHA_ATUAL_INCORRETA` | 422 | Req. 14.4 |
| `TROCA_DE_SENHA_OBRIGATORIA` | 403 | Req. 14.2 |
| `CSRF_INVALIDO` | 403 | Req. 17.8, 17.9 |

## Relação com decisões do vittanexo-mvp

| Decisão do MVP | Tratamento nesta especificação |
|---|---|
| ADR-02 (JWT emitido pelo backend, sem refresh token, token com tempo de vida em Settings) | **Estendida, não descartada.** Mantém o JWT emitido pelo próprio backend, o login único para os dois Perfis e o tempo de vida em Settings. Acrescenta refresh token com Rotação, Sessão por Canal e revogação imediata (Requisitos 4, 5, 6). |
| ADR-03 (hash com componente do framework, sem ASP.NET Core Identity completo) | **Mantida.** O Requisito 15 aplica essa decisão. |
| ADR-08 (autorização centralizada na Application) | **Mantida.** Requisito 10.3. |
| ADR-09 (parâmetros em Settings) | **Aplicada.** Requisito 22. |
| PEND-12 (credenciais, senha, sessão, bloqueio) | **Parcialmente fechada.** Sessão fechada por D-4. Redefinição pelo Administrador fechada por D-2. Bloqueio por tentativas fica provisório ([AUTH-PREM-02]). Alteração da senha pelo próprio Aluno fica provisória, apenas na troca obrigatória ([AUTH-PREM-01]). |
| PEND-27 (premissa: login não registrado em auditoria) | **Ajustada** pelo Requisito 21.7, por pedido do usuário de auditar eventos de autenticação. |
| RN-03, MVP-1.4, MVP-13.2 (cadastro somente pelo Administrador) | **Mantidos** pelo Requisito 1. |
| RD-08 (senha não recuperável, mensagem genérica, perfil verificado por operação) | **Mantida** pelos Requisitos 2, 10, 15 e 16. |

### Por que o ASP.NET Core Identity não foi adotado

O ASP.NET Core Identity completo foi considerado e **não foi adotado** (decisão D-3, alinhada à ADR-03).

- O Sistema não tem cadastro público, provedores externos, confirmação por e-mail nem recuperação por e-mail, que são os recursos que o Identity entrega prontos. Com D-1 e D-2, esses recursos ficariam sem uso.
- O Identity não fornece refresh token com Rotação, detecção de Reuso_de_Refresh_Token, sessão por Canal nem revogação imediata por `sid`. Essas peças precisariam de tabelas e código próprios de qualquer modo.
- A adoção traria um conjunto de tabelas e um modelo de usuário a mapear sobre a entidade `User` já aprovada, com pouco ganho para dois Perfis internos.
- Perde-se o bloqueio e o carimbo de segurança prontos e testados pela comunidade. O custo é implementar e testar esses comportamentos (Requisitos 12 e 8). A mitigação é manter o componente de hash do framework (Requisito 15.1) e cobrir os Requisitos 5, 6 e 12 com testes de propriedade e de integração.
- Se o escopo futuro incluir login externo, confirmação por e-mail ou autoatendimento de senha, a adoção do Identity deve ser reavaliada.

## Premissas a validar

Nenhuma destas premissas foi aprovada pelo usuário. Cada uma vale como provisória, e a resposta do usuário prevalece.

| ID | Premissa provisória | Requisitos afetados | Se a resposta for outra |
|---|---|---|---|
| AUTH-PREM-01 | O Aluno deve trocar a senha no primeiro acesso após criação ou redefinição. **O usuário não pediu isso explicitamente.** | 14 (inteiro), 9.1, 2.2 | Se rejeitada, remover o Requisito 14. A senha inicial ou temporária permanece válida até nova redefinição, e o Aluno não altera a própria senha (como sugerido em PEND-12). |
| AUTH-PREM-02 | Bloqueio após 5 Tentativas_Falhas em 15 minutos, com duração de 15 minutos. O usuário não definiu esses valores. Um atacante pode bloquear uma Conta alheia ao errar a senha de propósito. A redefinição pelo Administrador encerra o bloqueio. | 12 | Ajustar valores em Settings, sem mudança estrutural. |
| AUTH-PREM-03 | Senha de 8 a 128 caracteres, sem exigência de classes de caracteres. As senhas demo (`senhaadm`, `senhateste`) atendem ao mínimo. | 1.6, 14.5, 15.3 | Ajustar a política em Settings. |
| AUTH-PREM-04 | A Senha_Temporária é gerada pelo Sistema, com validade de 24 horas, e exibida uma única vez ao Administrador. | 13.3, 13.7 | Se o Administrador digitar a senha, ou se for adotado link de redefinição (AUTH-PEND-03), alterar o Requisito 13. |
| AUTH-PREM-05 | Limite de 20 tentativas de login por endereço de origem na janela do bloqueio. | 12.8 | Ajustar valor ou remover o limite por origem. |
| AUTH-PREM-06 | Sem tolerância ao Reuso_de_Refresh_Token (0 segundo). Cada Cliente envia uma única renovação por vez (Requisito 11.2) para evitar falso positivo com várias abas. | 5.3, 5.5, 11.2 | Se houver falsos positivos, definir tolerância curta em `Auth.RefreshReuseGraceSeconds`. |
| AUTH-PREM-07 | O Refresh_Token vale 24 horas a partir da emissão e cada Rotação renova esse prazo, sem limite absoluto de duração da Sessão. | 4.4, 5.2 | Ver AUTH-PEND-04. |
| AUTH-PREM-08 | O Cliente_Web e a API ficam no mesmo site (mesmo domínio registrável), o que permite `SameSite=Strict`. | 17.1 | Ver AUTH-PEND-05. |

## Pendências abertas

| ID | Pergunta | Sugestão provisória (não aprovada) | Requisitos afetados |
|---|---|---|---|
| AUTH-PEND-01 | Como o Administrador confirma que quem pede a redefinição é o Aluno (a conta não tem e-mail verificado)? | O Administrador confirma a identidade fora do Sistema (presencialmente ou por contato já cadastrado). O Sistema registra o Administrador como autor da redefinição e não faz verificação automática. | 13.9 |
| AUTH-PEND-02 | Como o Administrador recupera a própria senha, se não há outro Administrador (PEND-15)? | Procedimento operacional fora do Sistema (redefinição direta no banco de dados, por quem opera o ambiente), sem endpoint. | 13 |
| AUTH-PEND-03 | A redefinição usa Senha_Temporária ou link de redefinição? A decisão D-2 aceitou as duas formas. | Senha_Temporária, por não depender de canal de entrega ao Aluno. | 13, 14 |
| AUTH-PEND-04 | A Sessão deve ter duração máxima absoluta, mesmo com renovações contínuas? | Sem limite absoluto no MVP. Se desejado, limite de 30 dias em Settings. | 4.4, 5.2 |
| AUTH-PEND-05 | Web e API ficarão no mesmo domínio registrável em produção? | Sim. Se não, usar `SameSite=None; Secure` com proteção CSRF obrigatória. | 17.1, 17.7 |
| AUTH-PEND-06 | O Aluno poderá alterar a própria senha fora da troca obrigatória (SUG-02)? | Não no MVP. A alteração existe somente no fluxo do Requisito 14. | 14 |

## Rastreabilidade

| Entregável do pedido original | Onde está |
|---|---|
| Cadastro | Requisito 1 |
| Login e validação de credenciais | Requisitos 2 e 3 |
| Recuperação de senha | Requisitos 13 e 14 |
| Logout | Requisito 7 |
| Refresh token e rotação | Requisitos 4 e 5 |
| Revogação e controle de sessões | Requisitos 6 e 8 |
| Identificação do usuário autenticado | Requisito 9 |
| Proteção de rotas | Requisito 10 |
| Tratamento de sessão expirada | Requisito 11 |
| Hash seguro de senhas | Requisito 15 |
| Proteção contra força bruta | Requisito 12 |
| Proteção contra enumeração | Requisito 16 |
| Armazenamento seguro de tokens | Requisitos 17 e 18 |
| HTTPS obrigatório em produção e segredos | Requisito 19 |
| Credenciais de demonstração | Requisito 20 |
| Auditoria | Requisito 21 |
| Parâmetros configuráveis | Requisito 22 e seção de parâmetros |

### Fora do escopo desta especificação

- Cadastro público e auto-cadastro. [D-1]
- Provedor de e-mail, SMS, link de redefinição enviado ao Aluno e autenticação em duas etapas. [D-2]
- Login por provedor externo (OAuth, SSO).
- Tela de edição dos Parâmetros_de_Autenticação em Configurações (PEND-26).
- Tela de consulta de auditoria (PEND-27).
- Design técnico detalhado, DTOs, modelo de dados, fluxos e tarefas de implementação, que pertencem às fases seguintes deste fluxo.
- Implementação de código.
