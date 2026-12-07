# VittaNexo Mobile

Aplicativo mobile do sistema VittaNexo para gestão de alunos, agendamentos de aulas e mensalidades.

## Tecnologias

- React Native
- Expo SDK 58 (React Native 0.88, React 19.3)
- TypeScript
- Expo Router
- React Native Paper
- Expo Secure Store
- Axios

## Pré-requisitos

- Node.js 20+
- Expo CLI
- Android Studio (para desenvolvimento Android)
- Xcode (para desenvolvimento iOS, apenas macOS)

## Instalação

```bash
cd vittanexo/apps/mobile
npm install
```

## Executar

### Desenvolvimento
```bash
npm start
# ou
npx expo start
```

### Android
```bash
npm run android
# ou
npx expo start --android
```

### iOS
```bash
npm run ios
# ou
npx expo start --ios
```

## Estrutura de Pastas

```
src/
├── components/     # Componentes reutilizáveis
├── contexts/       # Contextos React (Auth)
├── services/       # Serviços de API
├── theme/          # Theme e tokens de design
app/                # Rotas do Expo Router
  ├── (auth)/       # Rotas de autenticação
  └── (app)/        # Rotas autenticadas
```

## Credenciais de Demonstração

- **Cliente (Studio Demo):** clientedemo / senhacliente
- **Aluno:** usuarioteste / senhateste

O ADM (`usuarioadm`) usa só o portal web. Se entrar no app, a sessão é encerrada com o aviso "O ADM usa o portal do VittaNexo".

## API

O aplicativo consome a API REST do backend. Configure a URL da API através da variável de ambiente `EXPO_PUBLIC_API_URL`.

## Licença

© 2024 VittaNexo. Todos os direitos reservados.