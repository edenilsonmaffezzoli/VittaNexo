# Relatório de auditoria técnica do MVP VittaNexo

Data: 04/12/2026. Escopo: `vittanexo/` (backend, web, mobile). Nenhum arquivo-fonte foi alterado e nenhum commit foi feito.

## Conclusão

O MVP não está pronto para teste em Android, iPhone, distribuição ou publicação. O backend e o web não compilam e o mobile não passa no typecheck. Esse era o estado real do código desde a geração. Ele só ficou visível agora, porque as ferramentas foram instaladas nesta sessão.

## Como a auditoria foi feita

- Executados: `dotnet build`, `npm install`, `npm run build` (web), `npm run lint` (web e mobile), `npm run typecheck` (mobile).
- Leitura de código dirigida por busca para os problemas de regra de negócio e segurança.
- Os itens "Observado no código" de `KNOWN-ISSUES.md` não foram confirmados por execução, porque o backend não compila e não há banco PostgreSQL disponível.

## Resultado por área

| Área | Situação | Base |
|---|---|---|
| Arquitetura e organização | Parcial. A estrutura de projetos do backend segue Clean Architecture. Faltam `packages/`, `.gitignore`, `.env.example`, README raiz e configuração do monorepo. | Verificado (A-08) |
| Qualidade do código | Insuficiente. 3 projetos com erros de compilação ou de tipo. | Verificado (C-01 a C-04) |
| Segurança | Reprovada. Segredo JWT padrão no código, token em `localStorage`, sem refresh token, sem bloqueio por tentativas, dependência com vulnerabilidade alta. | C-05, C-06 verificados no código; M-01 verificado |
| Autenticação | Reprovada pelos mesmos motivos. A spec `integrated-authentication` já cobre as correções. | KNOWN-ISSUES |
| Persistência | Sem migrations. Usa `EnsureCreated`. | Verificado (A-01) |
| Regras de negócio (frequência, recorrência, pendência, fuso) | Defeitos prováveis em contagem semanal, bloqueio de cancelamento, atualização de atrasos e concorrência. Sem testes que os cubram. | Observado no código (A-03 a A-06) |
| Integração entre aplicações | Não validada. Tipos duplicados à mão em web e mobile. | A-09 |
| Responsividade, Android, iOS, acessibilidade, desempenho | Não auditado. | — |
| Tratamento de erros | Parcial. Controllers capturam `InvalidOperationException`. Não há tratamento global. | A-07 |
| Cobertura de testes | Baixa. Há só testes unitários do backend (não executados). Nenhum teste em web e mobile. | Verificado |
| Documentação | Parcial. Existe `backend/docs/API.md` e READMEs de web e mobile. Falta README raiz. | Verificado |

## Dependências entre problemas

1. C-01 bloqueia a compilação de `Infrastructure`, `Api` e `Tests`. Depois de corrigir, podem surgir novos erros nesses projetos.
2. C-03 pode esconder outros erros de tipo no mobile.
3. As correções de regras de negócio (A-03 a A-06) precisam de testes de regressão. Os testes só podem existir depois de C-01 e C-02.

## Ordem de correção sugerida (aguardando sua aprovação)

1. Fazer o backend compilar (C-01, C-02) e executar os testes unitários existentes.
2. Fazer o web e o mobile compilarem (C-03, C-04) e configurar lint do web.
3. Criar migrations e vincular os usuários demo a um aluno (A-01, A-02).
4. Corrigir as regras de negócio com testes de regressão: bloqueio no cancelamento, contagem semanal, atualização de atrasos, transação e concorrência (A-03 a A-06).
5. Executar a spec `integrated-authentication` (resolve C-05, C-06 e parte de A-07).
6. Completar os fluxos que faltam (M-03) e os `packages/` (A-08, A-09).
7. Reauditar, incluindo Android, iPhone, acessibilidade e desempenho.

## Perguntas

- Autoriza começar pelos itens 1 e 2, que só fazem o código compilar, sem mudar comportamento?
- Há um PostgreSQL disponível (local ou em contêiner) para os testes de integração? Sem ele, os testes de integração ficam limitados ao provedor em memória.
