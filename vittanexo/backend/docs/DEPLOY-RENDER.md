# Deploy da API no Render

A API roda em contêiner Docker (`vittanexo/backend/Dockerfile`) e usa o banco do Supabase.
O `render.yaml` na raiz do repositório descreve o serviço.

## Criar o serviço

1. Envie as alterações para o GitHub (`main`).
2. No Render: **New > Blueprint**, escolha o repositório `edenilsonmaffezzoli/VittaNexo`.
3. O Render lê o `render.yaml` e pede os valores marcados como `sync: false`:

| Variável | Valor |
|---|---|
| `ConnectionStrings__DefaultConnection` | `Host=aws-1-us-west-2.pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.pnxftrrpsroedyfwleau;Password=<senha do banco>;SSL Mode=Require;Timeout=15;Command Timeout=60` |
| `Cors__AllowedOrigins` | Endereço(s) do site e do app web que chamam a API, separados por vírgula. Ex.: `https://vittanexo-web.onrender.com`. Pode ficar vazio enquanto só a API estiver no ar. |

As demais variáveis já vêm do `render.yaml`:

| Variável | Valor | Observação |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` | Swagger desligado, HSTS ligado. |
| `Jwt__Secret` | gerado pelo Render | Chave aleatória de 256 bits. Trocar o valor derruba os logins abertos. |
| `Seed__DemoData` | `true` | Garante o Cliente "Studio Demo" e os usuários `usuarioadm` (ADM), `clientedemo` (Cliente) e `usuarioteste` (Aluno), além da mensalidade da plataforma do mês atual do Studio Demo, da Atividade "Pilates" do Studio Demo e da Matrícula do `usuarioteste` nela. Desligar (`false`) num ambiente real. |

4. Crie o Blueprint. O primeiro deploy compila a imagem e sobe a API.

## Como a API se comporta no Render

- **Porta:** usa a variável `PORT` do Render. Sem ela, escuta na 8080.
- **Health check:** `GET /health` responde `200 Healthy`. O Render usa esse caminho para decidir se o deploy deu certo.
- **Banco:** na subida, a API aplica as migrations pendentes no schema `vittanexo` do Supabase. Com um banco já migrado, nada muda.
- **Migration `AddClients`:** é aplicada sozinha no primeiro deploy depois da gestão de Clientes. Ela cria o Cliente "Studio Demo", vincula a ele os alunos, horários, bloqueios, agendamentos e mensalidades que já existem, copia a lotação padrão e mantém o `usuarioadm` como ADM, sem exigir troca de senha dos usuários antigos. Como mexe em dados reais, faça um backup do Supabase com `pg_dump` antes do push que dispara o deploy e guarde o arquivo fora do repositório. A migration foi testada antes numa cópia local do banco.
- **Migration `AddActivities`:** é aplicada sozinha no primeiro deploy depois das Atividades. Ela cria em cada Cliente a Atividade "Pilates" (60 minutos, com a lotação padrão que o Cliente tinha), vincula a ela todos os horários, agendamentos e séries, e matricula cada Aluno no "Pilates" com a frequência semanal que ele tinha (limitada a 1 a 14). Os bloqueios existentes continuam valendo para todas as Atividades. Depois de copiar os valores, ela **remove as colunas `Students.WeeklyFrequency` e `Clients.DefaultSlotCapacity`**. O `Down` recria essas colunas, mas apaga Atividades, Profissionais e Matrículas. Por isso:
  1. Antes do push que dispara o deploy, faça um backup novo do Supabase com `pg_dump` e guarde o arquivo fora do repositório.
  2. Depois do deploy, o APK antigo do tablet deixa de agendar, porque a API passa a exigir a Atividade. Gere e instale um APK novo.

  A migration foi testada antes numa cópia local do banco, comparando as contagens de horários, agendamentos, séries, bloqueios e alunos antes e depois.
- **HTTPS:** termina no proxy do Render. A API lê `X-Forwarded-Proto` e `X-Forwarded-For` para saber o esquema e o IP de origem.
- **Região:** `oregon`, a mesma do Supabase (`us-west-2`).
- **Usuário do contêiner:** sem privilégios (`APP_UID` da imagem oficial).

## Plano gratuito

O serviço `free` hiberna após cerca de 15 minutos sem acesso. A primeira requisição depois disso leva de 30 a 60 segundos para responder.

## Testar a imagem localmente (opcional)

Exige Docker instalado. Na pasta `vittanexo/backend`:

```
docker build -t vittanexo-api .
docker run --rm -p 8080:8080 ^
  -e ConnectionStrings__DefaultConnection="<connection string do Supabase>" ^
  -e Jwt__Secret="<valor aleatório com 32+ caracteres>" ^
  -e Seed__DemoData=true ^
  vittanexo-api
```

Depois: `http://localhost:8080/health`.
