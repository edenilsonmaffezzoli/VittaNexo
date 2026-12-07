# VittaNexo Design System

## Princípios

1. **Conexão antes da complexidade:** cada componente deve reduzir distância entre intenção e ação.
2. **Calma com energia:** usar coral para ação e foco; manter grandes áreas em base quente e marinho.
3. **Consistência multiplataforma:** mesmos tokens, comportamentos equivalentes e adaptação nativa de navegação.
4. **Acessibilidade por padrão:** foco visível, rótulos claros, contraste AA e alvos de toque mínimos de 44 px.

## Tokens

- Cores: ver `tokens.json`.
- Escala de espaçamento: 4 px base, de 4 a 80 px.
- Grid: 4 colunas mobile, 8 tablet, 12 desktop; gutters 16/24/32 px.
- Breakpoints: 360, 768, 1200 e 1440 px.
- Raio: 8, 12, 18, 28 px e pill.
- Elevação: sm para controles, md para cards, lg para modais e hero.

## Componentes

### Botões

- **Primário:** fundo `brand.coral`, texto branco, raio 12 px; hover escurece para `#D95548`; foco com anel de 3 px em `brand.mint`.
- **Secundário:** fundo transparente, borda marinho 1 px, texto marinho.
- **Terciário:** apenas texto, usado para ações de baixo peso.

### Campos

Label acima do campo, placeholder curto, estado de foco com borda teal e anel suave, mensagem de erro abaixo sem depender apenas de cor.

### Cards

Fundo branco sobre `brand.sand`, raio 18 px, padding 16–24 px, sombra sm. Usar ícone ou ponto cromático como âncora, nunca excesso de ornamento.

### Navegação

- **Mobile:** barra inferior com 3–5 destinos, ícone + label, item ativo coral.
- **Web:** header com logo à esquerda, navegação central e ação principal à direita.
- **Modal:** título, contexto, ação primária e saída clara; não usar modal para conteúdo essencial.

### Estados

- Loading: skeleton em base `#E8EEF1`, shimmer discreto.
- Empty: ilustração de linhas/arcos, título orientado à ação e CTA.
- Success: teal + ícone de confirmação.
- Warning: âmbar + texto explicativo.
- Error: vermelho + recuperação sugerida.

## Iconografia e imagem

Ícones lineares, terminais arredondados, espessura 1.75 px, grid 24 px. Ilustrações usam arcos, pontos e blocos orgânicos. Fotografias devem ser humanas, reais, luminosas e sem estética hospitalar genérica.

## Acessibilidade WCAG 2.2 AA

A combinação marinho/branco e marinho/areia atende contraste robusto para texto. Coral é reservado para áreas grandes, botões com texto branco e destaques; não usar coral como texto pequeno sobre branco. Estados sempre combinam cor, ícone e mensagem.
