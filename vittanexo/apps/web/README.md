# VittaNexo Web

Website administrativo do sistema VittaNexo para gestão de alunos, agendamentos de aulas e mensalidades.

## Tecnologias

- React 19
- TypeScript 6
- Vite 8
- Tailwind CSS 4 (tokens em `@theme`, no `src/index.css`)
- React Router 8
- Axios
- Lucide React

## Pré-requisitos

- Node.js 22.22+ (recomendado: 24 LTS)

## Instalação

```bash
cd vittanexo/apps/web
npm install
```

## Executar

### Desenvolvimento
```bash
npm run dev
```

### Build
```bash
npm run build
```

### Preview
```bash
npm run preview
```

## Variáveis de Ambiente

Crie um arquivo `.env` na raiz do projeto:

```env
VITE_API_URL=http://localhost:5000
```

## Estrutura de Pastas

```
src/
├── components/     # Componentes reutilizáveis
├── contexts/       # Contextos React (Auth)
├── pages/          # Páginas da aplicação
├── services/       # Serviços de API
app/                # Rotas do React Router
```

## Credenciais de Demonstração

- **ADM (dono da plataforma):** usuarioadm / senhaadm
- **Cliente (Studio Demo):** clientedemo / senhacliente
- **Aluno:** usuarioteste / senhateste

## API

O website consome a API REST do backend. Configure a URL da API através da variável de ambiente `VITE_API_URL`.

## Licença

© 2024 VittaNexo. Todos os direitos reservados.