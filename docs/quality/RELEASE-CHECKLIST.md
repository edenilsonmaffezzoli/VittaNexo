# Checklist de liberação

Estado em 04/12/2026: **o MVP NÃO está pronto** para nenhum dos alvos abaixo. Existem falhas críticas abertas (ver `KNOWN-ISSUES.md`).

| Item | Estado | Bloqueio |
|---|---|---|
| Backend compila | Não | C-01, C-02 |
| Testes unitários do backend executam e passam | Não executado | C-01 |
| Testes de integração do backend existem e passam | Não existem | A-03 a A-06 não têm cobertura |
| Migrations criadas e aplicáveis em PostgreSQL | Não | A-01 |
| Segredos fora do código | Não | C-06 |
| Web compila | Não | C-04 |
| Web com lint e testes | Não | A-10 |
| Tokens do web fora do `localStorage` | Não | C-05 |
| Mobile passa no typecheck | Não | C-03 |
| Mobile com testes | Não | A-10 |
| Fluxos do aluno completos (agendar, transferir, recorrência) | Não | M-03 |
| Fluxos do administrador completos | Não | M-03 |
| Regras de frequência, recorrência e pendência validadas | Não | A-03 a A-06 |
| Teste em Android Emulator | Não executado | Depende dos itens acima |
| Teste em iPhone físico | Não executado | Depende dos itens acima |
| Distribuição via TestFlight e Google Play | Não avaliada | Depende dos itens acima |
| Publicação do website | Não avaliada | Depende dos itens acima |
| Vulnerabilidades de dependências tratadas | Não | M-01 |
| Documentação atualizada | Parcial | A-08 |

Nenhuma publicação nem commit foi feito.
