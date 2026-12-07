# Resultados dos testes e verificações

Data: 04/12/2026. Ambiente: Windows, .NET SDK 10.0.404, Node 26.14.0, npm 11.21.3, Git 2.56.1.
As ferramentas foram instaladas via winget nesta sessão. Antes disso, nada em `vittanexo/` havia sido compilado.

Legenda: PASSOU, FALHOU, NÃO EXECUTADO (com motivo).

| # | Verificação | Local | Resultado | Evidência |
|---|---|---|---|---|
| 1 | Build do backend (`dotnet build VittaNexo.sln`) | `vittanexo/backend` | **FALHOU** | 5 erros CS0234/CS0246 em `VittaNexo.Application/Services/AuthService.cs`. O projeto não referencia `Microsoft.Extensions.Configuration` nem `System.IdentityModel.Tokens.Jwt`. O build para em `Application`, então `Infrastructure`, `Api` e `Tests` não foram compilados e podem ter erros adicionais. |
| 2 | Testes unitários do backend | `VittaNexo.Tests` | **NÃO EXECUTADO** | Depende do build (item 1). |
| 3 | Testes de integração do backend | — | **NÃO EXISTEM** | Só há testes unitários com Moq (`StudentServiceTests`, `SchedulingServiceTests`). |
| 4 | Typecheck e build do web (`npm run build`) | `vittanexo/apps/web` | **FALHOU** | 8 erros TypeScript: `src/index.css` e `import.meta.env` sem tipos (falta `vite-env.d.ts`), `Login.tsx(63,15)` passa `boolean` onde se espera `string` (`autoCorrect`), 5 imports ou variáveis não usados (`noUnusedLocals`). |
| 5 | Lint do web (`npm run lint`) | `vittanexo/apps/web` | **FALHOU** | ESLint 9 não encontra `eslint.config.js`. Não existe configuração de lint. |
| 6 | Testes do web | `vittanexo/apps/web` | **NÃO EXISTEM** | Não há script `test` nem framework de testes configurado. |
| 7 | Typecheck do mobile (`npm run typecheck`) | `vittanexo/apps/mobile` | **FALHOU** | `src/theme/tokens.json` contém `"400" as const`, que não é JSON válido. 10 erros TS1328/TS8016. Esse erro pode esconder outros problemas de tipo. |
| 8 | Lint do mobile (`npm run lint`) | `vittanexo/apps/mobile` | **PASSOU com avisos** | Avisos de imports não usados e dependência de hook em `schedule.tsx`. Saída lida só em parte (primeiras linhas). |
| 9 | Testes do mobile | `vittanexo/apps/mobile` | **NÃO EXISTEM** | Não há script `test` nem framework configurado. |
| 10 | Instalação de dependências web e mobile | — | **PASSOU** | `npm install` concluiu (264 pacotes no web, 1101 no mobile). |
| 11 | Testes de API, autorização, agendamento, recorrência, frequência, financeiro, pendência | — | **NÃO EXECUTADO** | Backend não compila e não há banco PostgreSQL disponível para esta auditoria. |
| 12 | Builds de produção, Android, iOS | — | **NÃO EXECUTADO** | Dependem de correções acima. Nenhum emulador ou dispositivo foi usado. |

## Efeitos colaterais da auditoria
Criados por `dotnet build` e `npm install`: pastas `bin/`, `obj/` e `node_modules/`, e arquivos de lock. Nenhum arquivo-fonte foi alterado. Nenhum commit foi feito.

## Cobertura
Esta rodada cobriu apenas compilação, typecheck, lint e instalação. A execução de testes ficou bloqueada pelo item 1.

---

# Rodada 2: após correção dos erros de compilação (04/12/2026)

Mudanças: apenas o necessário para compilar, passar no typecheck e no lint. Nenhuma regra de negócio foi alterada. A exceção é a linha 90 de `SchedulingService.cs`, que buscava o aluno pela data em vez do `StudentId` (C-02).

| # | Verificação | Resultado | Evidência |
|---|---|---|---|
| 1 | Build do backend | **PASSOU** | `dotnet build`: 0 erros, 0 avisos. Foram adicionados pacotes ao `Application` (Configuration.Abstractions, System.IdentityModel.Tokens.Jwt, BCrypt.Net-Next), corrigido o mapeamento EF de `SchedulingSeries` e fixado `System.Security.Cryptography.Pkcs` em 10.0.15. |
| 2 | Testes unitários do backend | **PASSOU** | 11 de 11. Um teste estava errado (usava perfil Admin para testar o bloqueio por pendência) e foi corrigido para perfil Student. |
| 3 | API contra PostgreSQL 17 | **PASSOU (parcial)** | A API subiu em `http://localhost:5000`, criou as 7 tabelas no banco `vittanexo` e o login de `usuarioadm` e `usuarioteste` devolveu token. Senha errada devolveu 401. `GET /api/students` com token de aluno devolveu 403. O aluno demo não tem `studentId`, então `/api/students/me` devolve 404 e `/api/schedulings/my` e `/api/payments/my` devolvem 400 (A-02, aberto). Não foram testados os demais endpoints. |
| 4 | Build do web | **PASSOU** | `tsc -b && vite build`: 1645 módulos, bundle de 275 kB. |
| 5 | Lint do web | **PASSOU com avisos** | 0 erros, 4 avisos (`exhaustive-deps` em 3 telas e `only-export-components` no `AuthContext`). Foi criado `eslint.config.js` e um helper `getErrorMessage` no lugar de `catch (err: any)`. |
| 6 | Typecheck do mobile | **PASSOU** | `tsc --noEmit` sem erros. |
| 7 | Lint do mobile | **PASSOU com avisos** | 0 erros, 12 avisos (imports e variáveis não usados). |
| 8 | Bundle Android do mobile (`expo export --platform android`) | **PASSOU** | Bundle Hermes de 3,52 MB gerado. Faltavam `query-string`, `expo-constants`, `expo-linking` e `react-native-reanimated`, instalados. Versões de `react-native`, `react-native-screens`, `react-native-safe-area-context` e `eslint-config-expo` foram alinhadas ao Expo SDK. |

## Ainda não verificado nesta rodada
- Testes de integração do backend (não existem) e testes de web e mobile (não existem).
- Execução do app em emulador Android ou iPhone. O bundle compila, mas o `app.json` referencia `assets/icon.png`, `splash-icon.png`, `adaptive-icon.png` e `favicon.png`, que não existem. Isso quebra um build de EAS.
- A rota `/(app)/schedule/new`, usada por botões do mobile, não existe e falha em execução, embora o typecheck passe.
- `npm audit` do mobile aponta 23 vulnerabilidades (1 crítica, 5 altas) em dependências de desenvolvimento e transitivas. Não foram analisadas.
- Regras de negócio (A-03 a A-06) continuam sem correção e sem testes.
