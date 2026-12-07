# Modernização visual do VittaNexo: diagnóstico e plano

Estado: **aguardando aprovação**. Nenhum arquivo de código ou de identidade visual foi alterado.

## 1. Diagnóstico da identidade visual

### 1.1 Duas identidades no repositório

| Pasta | Conceito | Símbolo |
|---|---|---|
| `Identidade Visual/Logos/` (nova) | Pulso Vivo | Linha de pulso entre dois arcos abertos, com um ponto marinho no vale da linha |
| `Identidade Visual/VittaNexo-brand-kit/` (antiga) | Nexo Vivo | Dois arcos fechados (coral em cima, petróleo embaixo) em volta de um núcleo |

O `brand-book.md` descreve só o Nexo Vivo. Não há brand book do Pulso Vivo. A paleta dos SVGs do Pulso Vivo é idêntica à do brand book: nenhum SVG usa cor fora da tabela oficial. Por isso as regras de cor, tipografia, contraste e iconografia do brand book continuam aplicáveis. Área de proteção e tamanho mínimo precisam ser confirmados para o novo símbolo (ver perguntas).

### 1.2 Arquivos do Pulso Vivo

Todos são SVG, UTF-8, XML válido, fundo transparente, exceto onde indicado.

| Arquivo | Tamanho | Composição | Fundo | Uso indicado |
|---|---|---|---|---|
| `pulso-vivo-simbolo.svg` | 142×108 | Pulso coral, arcos petróleo, ponto marinho | Transparente | Espaços pequenos, carregamento, avatar institucional |
| `pulso-vivo-horizontal-header.svg` | 520×120 | Símbolo + "Vitta" marinho e "Nexo" coral | Transparente | Sidebar, topo, cabeçalho |
| `pulso-vivo-horizontal-hero.svg` | 760×160 | Mesma composição, maior | Transparente | Destaque grande em fundo claro |
| `pulso-vivo-horizontal-footer.svg` | 360×96 | Pulso petróleo, arcos cinza, "Nexo" petróleo | Transparente | Rodapé e assinaturas discretas |
| `pulso-vivo-vertical-titulo.svg` | 360×210 | Símbolo em cima, nome e "VIDA EM CONEXÃO" | Transparente | Login mobile e telas centradas |
| `pulso-vivo-negativo.svg` | 760×160 | Pulso coral, arcos menta, ponto e nome brancos | **Retângulo `#0E1726` com raio 24 embutido** | Fundo escuro `#0E1726` |
| `pulso-vivo-monocromatico.svg` | 760×160 | Tudo em marinho | Transparente | Documentos, impressão, baixa reprodução |
| `pulso-vivo-app-icon.svg` | 160×160 | Pulso areia, arcos menta, ponto branco | **Retângulo `#102A43` com raio 24 embutido** | Ícone do app, favicon, splash |
| `pulso-vivo-documento-profissional.svg` | 760×112 | Logo + "ECOSSISTEMA DIGITAL / vida, saúde e conexão" | Transparente | Documentos e e-mail. Não proposto para a interface |

### 1.3 Limitações técnicas dos arquivos

1. **O nome é texto vivo, não contorno.** "VittaNexo" está em `<text font-family="Manrope">`.
   - No navegador, um SVG carregado como `<img>` não acessa as fontes da página. O nome sairia em Arial, com o espaçamento entre letras calibrado para Manrope.
   - No React Native, o `react-native-svg` renderiza `<text>` com fonte personalizada de forma inconsistente entre Android e iOS.
2. **Não há versão negativa do símbolo sem fundo.** A versão negativa e o ícone trazem o retângulo embutido. Eles só ficam limpos sobre exatamente `#0E1726` e `#102A43`, respectivamente.
3. **Não há PNG do Pulso Vivo.** O Expo precisa de PNG para ícone, ícone adaptativo do Android e splash.
4. **Faltam em `app.json`:** os arquivos de ícone, splash e ícone adaptativo não existem em `apps/mobile/assets/`. Isso quebra um build de loja.

## 2. Diagnóstico do design system atual

### 2.1 Contraste (cálculo WCAG 2.2)

| Combinação | Contraste | AA texto normal (4,5) | Onde aparece hoje |
|---|---|---|---|
| Branco sobre coral `#F26B5B` | 3,0:1 | **Falha** | Botão primário web e mobile |
| Branco sobre coral hover `#D95548` | 3,9:1 | **Falha** | Especificado no brand kit |
| Marinho `#102A43` sobre coral | 4,9:1 | Passa | Não usado |
| Coral sobre branco | 3,0:1 | **Falha** | 15 usos de `text-brand-coral` no web (títulos, links, números) |
| Alerta `#B97818` sobre branco | 3,6:1 | **Falha** | Badges e textos de pendência |
| Petróleo `#197C78` sobre branco | 5,0:1 | Passa | Pouco usado |
| Cinza `#62748A` sobre areia | 4,6:1 | Passa (justo) | Textos secundários |
| Erro, sucesso e info sobre branco | 4,6 a 5,1:1 | Passa | Badges |

O próprio brand book pede AA e proíbe coral em texto pequeno, mas especifica botão coral com texto branco. As duas regras se contradizem (ver perguntas).

### 2.2 Web

- **Escala tipográfica distorcida:** o `tailwind.config.js` redefine `text-2xl` como 36 px e `text-3xl` como 56 px. Os títulos de página (`text-2xl`) saem com 36 px e os números dos indicadores (`text-3xl`) com 56 px. São 33 usos.
- **Badges com cores genéricas do Tailwind** (`green-100`, `amber-100`, `red-100`), fora da paleta.
- **Painel do aluno com degradê coral→petróleo** e indicadores com fundo inteiro colorido (coral, verde, vermelho), o visual de dashboard genérico que você quer evitar.
- **Raio único de 12 px em tudo.** O brand kit pede 18 px nos cards.
- **Nenhum logo:** a marca é o texto "VittaNexo" em coral. O `index.html` aponta para `/favicon.svg`, que não existe (`public/` não existe).
- **Diálogos nativos do navegador:** `alert()` e `confirm()` para confirmar cancelamento e mostrar erros.
- **Modais escritos dentro das páginas** (`AdminStudents`, `AdminPayments`), sem componente reutilizável e sem `role="dialog"`.
- **Loading sempre em tela cheia,** mesmo dentro do layout.

### 2.3 Mobile

- **Fontes da marca não carregam.** O tema declara Manrope e Inter, mas não existe `expo-font` nem pacote de fontes. O app usa a fonte do sistema.
- **Ícones preenchidos** (`MaterialCommunityIcons`), contra a diretriz de ícones lineares com terminais arredondados. O web usa Lucide, que é linear: os dois apps ficam com linguagens diferentes.
- **Barra de abas com altura fixa de 60 px,** sem considerar a área segura inferior do iPhone.
- **Badges com tons fixos no código,** fora dos tokens.
- **Nenhum logo, splash ou ícone real.**

### 2.4 Coerência entre web e mobile

| Aspecto | Web | Mobile |
|---|---|---|
| Fontes | Manrope e Inter carregadas | Fonte do sistema |
| Ícones | Lucide (linear) | Material Community (preenchido) |
| Cores de estado | Tailwind genérico | Hex fixo |
| Painel do aluno | Degradê | Card branco |
| Navegação | Sidebar | Abas inferiores (adequado à plataforma) |

## 3. Direção visual proposta

Uma interface calma e clara, com energia concentrada nos pontos de ação, como pede o princípio "calma com energia" do brand kit:

- **Base:** fundo areia `#FFF8F2`, superfícies brancas, texto marinho. Marinho escuro `#0E1726` só no painel de marca do login.
- **Coral:** reservado para a ação principal de cada tela, o foco e o item ativo. Sai dos títulos, números e textos.
- **Petróleo:** links, ações secundárias, confirmação e dados positivos.
- **Menta:** fundos suaves de destaque, anel de foco e ícones de apoio.
- **Sem degradês, fundos coloridos inteiros ou brilhos.** Hierarquia por tipografia, espaço e um ponto de cor por bloco.
- **Tipografia:** Manrope em títulos e números de destaque, Inter no resto. Algarismos tabulares em valores e horários.
- **Microinterações de 150 a 200 ms** em hover, foco e pressionar. Animação só no carregamento. `prefers-reduced-motion` respeitado.

### 3.1 Paleta e tokens semânticos

Só cores oficiais. Os tons de fundo dos badges são as cores oficiais com opacidade, não cores novas.

| Token | Valor | Uso |
|---|---|---|
| `bg.canvas` | `#FFF8F2` areia | Fundo das telas |
| `bg.surface` | `#FFFFFF` | Cards, sidebar, modais |
| `bg.brand` | `#0E1726` escuro | Painel do login |
| `text.primary` | `#102A43` marinho | Texto principal |
| `text.secondary` | `#62748A` | Texto de apoio (mínimo 14 px) |
| `text.link` | `#197C78` petróleo | Links e ações terciárias |
| `action.primary` | `#F26B5B` coral | Botão principal (rótulo conforme a decisão de contraste) |
| `action.secondary` | `#102A43` | Botão secundário (contorno marinho) |
| `focus.ring` | `#BFE8D8` menta, 3 px | Anel de foco |
| `border.subtle` | `#DCE5EC` | Bordas e divisórias |
| `state.*` | sucesso `#23836B`, alerta `#B97818`, erro `#C84646`, info `#2A6FBD` | Ponto e ícone do badge. O texto do badge fica em marinho |
| `skeleton` | `#E8EEF1` | Carregamento em blocos (valor do brand kit) |

### 3.2 Escala tipográfica

| Nome | Tamanho | Fonte | Uso |
|---|---|---|---|
| `display` | 36 px | Manrope 700 | Só no painel de marca do login |
| `title` | 28 px | Manrope 700 | Título da página |
| `heading` | 20 px | Manrope 600 | Título de card e seção |
| `metric` | 28 px | Manrope 600, tabular | Número de indicador |
| `body` | 16 px | Inter 400 | Texto |
| `body-sm` | 14 px | Inter 400/500 | Tabelas, rótulos |
| `caption` | 12 px | Inter 500 | Metadados, badges |

A escala vai para nomes próprios (`text-title`, `text-metric`…). As classes padrão do Tailwind voltam ao normal e o tamanho de 36 px para de vazar nos títulos.

### 3.3 Componentes

| Componente | Mudança |
|---|---|
| Botão | Variantes primária, secundária (contorno marinho), terciária (texto petróleo) e perigo. Estados hover, pressionado, foco, desabilitado e carregando. Altura mínima de 44 px |
| Campo | Rótulo acima, borda petróleo e anel menta no foco, erro abaixo com ícone (não só cor), dica opcional |
| Select | Mesmo visual do campo. Hoje cada página estiliza o seu |
| Card | Raio 18 px, sombra `sm`, padding 20 a 24 px. Hover com elevação só em card clicável |
| Indicador (`StatCard`) | Rótulo, número em Manrope, ícone em quadrado de fundo suave. Substitui os cards de fundo colorido |
| Badge | Fundo da cor de estado com opacidade, ponto colorido, texto marinho. Mesmo componente para aula e mensalidade |
| Tabela (web) | Cabeçalho discreto, linhas com hover, números alinhados à direita. Abaixo de 768 px vira lista de cards |
| Modal (web) | Componente único com sobreposição, título, conteúdo e ações, `role="dialog"`, foco inicial e fechamento por Esc |
| Diálogo de confirmação | Substitui `confirm()` com o mesmo fluxo: confirmar e então executar |
| Alerta | Bloco de erro, sucesso, aviso e informação. Substitui texto vermelho solto e `alert()` |
| Carregamento | Skeleton dentro do layout. Tela cheia só na abertura, com o símbolo |
| Estado vazio | Ícone linear em círculo menta, título e ação, como pede o brand kit. Sem logo |
| Cabeçalho de página | Título, contexto e ações à direita, padrão em todas as telas |
| Navegação web | Sidebar branca. Item ativo com fundo areia, barra coral à esquerda e texto marinho |
| Abas mobile | Ícones lineares de 24 px. Ativo com ícone coral e rótulo marinho. Altura com área segura |

## 4. Uso das logos por contexto

Os arquivos originais ficam intocados. As cópias vão para `apps/web/public/brand/` e `apps/mobile/assets/brand/`.

### 4.1 Web

| Local | Arquivo | Tamanho | Motivo |
|---|---|---|---|
| Sidebar (desktop) | `horizontal-header` | ~168 px de largura | Fundo branco e uso previsto em cabeçalho |
| Barra superior (abaixo de 1024 px) | `horizontal-header` | 132 px | Acima do mínimo de 120 px |
| Login, painel esquerdo (desktop) | `negativo` | ~300 px | O retângulo embutido `#0E1726` some sobre o painel da mesma cor |
| Login e recuperação (abaixo de 1024 px) | `vertical-titulo` | ~200 px | Tela centrada, sem painel de marca |
| Carregamento inicial | `simbolo` | 56 px | Única animação: o traço do pulso se desenha. Usa o desenho original sem alterar forma |
| Rodapé do Perfil (no lugar do "© 2024" atual) | `horizontal-footer` | 120 px | Assinatura discreta |
| Favicon e `apple-touch-icon` | `app-icon` | SVG + PNG 180 | Fundo marinho mantém leitura em tamanho pequeno |
| Painel, tabelas, estados vazios, menu do usuário | Nenhum | — | A sidebar já mostra a marca. Repetir viraria ornamento |

### 4.2 Mobile

| Local | Arquivo | Motivo |
|---|---|---|
| Ícone do app (iOS e Android) | `app-icon` exportado em PNG 1024 | Ícone previsto no kit |
| Ícone adaptativo Android | Pulso e arcos do `app-icon` em fundo transparente, com fundo `#102A43` no `app.json` | O Android aplica a própria máscara |
| Splash | `app-icon` centralizado sobre `#102A43` | O brand kit pede "fundo marinho e símbolo em areia/menta". O retângulo some sobre a mesma cor |
| Login | `vertical-titulo` | Tela centrada |
| Recuperação de senha | `horizontal-header` | Secundária, menor |
| Topo do Início | `horizontal-header` | Presença de marca na tela principal. As outras abas mostram só o título |
| Rodapé do Perfil | `horizontal-footer` | Assinatura |
| Carregamento em tela cheia | `simbolo` | Mesmo do web |

## 5. Telas que mudam

Nenhuma tela nova. Cada tela mantém dados, chamadas à API, validações e ações.

| Tela | Web | Mobile | Principais mudanças |
|---|---|---|---|
| Login | ✓ | ✓ | Web dividido em painel de marca e formulário. Mobile com logo vertical. Credenciais de demonstração em aviso discreto |
| Recuperação de senha | ✓ | ✓ | Mesmo layout do login |
| Início do aluno | ✓ | ✓ | Sem degradê. Situação financeira como faixa de alerta quando houver pendência. Frequência com barra de uso a partir dos números que a API já envia. Próxima aula em destaque |
| Agenda do aluno | ✓ | ✓ | Abas como controle segmentado. Cartões com bloco de data (dia e semana) e horário |
| Mensalidades do aluno | ✓ | ✓ | Resumo em indicadores. Lista com mês, vencimento, valor e situação alinhados |
| Perfil | ✓ | ✓ | Cabeçalho com iniciais. Grupos de informação. Rodapé com logo |
| Painel admin | ✓ | — | Indicadores brancos com ícone. Lista de pendências como tabela compacta |
| Agenda geral | ✓ | — | Seletor de data estilizado. Lista em linha do tempo por horário. Resumo do dia |
| Gestão de alunos | ✓ | — | Tabela com hover, badges e ações. Cards em telas estreitas. Modal de cadastro no componente único |
| Financeiro | ✓ | — | Filtro de mês e ano em uma barra. Indicadores. Lista em tabela. Modal de registro no componente único |
| Navegação | ✓ | ✓ | Sidebar e abas redesenhadas |

## 6. Arquivos previstos

### Web (`vittanexo/apps/web`)
- `tailwind.config.js`, `src/index.css`, `index.html` (favicon, `theme-color`, metadados).
- `public/brand/*.svg` (cópias), `public/favicon.svg`, `public/apple-touch-icon.png`.
- `src/components/`: revisar `Button`, `Input`, `Card`, `Badge`, `Loading`, `ErrorMessage`, `EmptyState` e `Layout`. Criar `Logo`, `PageHeader`, `StatCard`, `Modal`, `ConfirmDialog`, `Alert`, `Select`, `Skeleton` e `index.ts`.
- `src/pages/`: as 10 páginas, só na camada de apresentação.

### Mobile (`vittanexo/apps/mobile`)
- `app.json` (ícone, splash, ícone adaptativo, cores).
- `package.json`: `react-native-svg`, `lucide-react-native`, `expo-font`, `expo-splash-screen`, `@expo-google-fonts/manrope` e `@expo-google-fonts/inter`, instalados com `npx expo install` para casar com o SDK 52.
- `assets/brand/*` e `assets/icon.png`, `adaptive-icon.png`, `splash-icon.png`, `favicon.png`.
- `src/theme/index.ts` e `tokens.json`.
- `src/components/`: revisar os 7 existentes e criar `Logo`, `ScreenHeader`, `StatCard`, `Alert` e `Skeleton`.
- `app/_layout.tsx` (carregar fontes e manter o splash até terminar), `app/(app)/_layout.tsx` (abas) e as 6 telas.

### Fora dos apps
- Nada em `Identidade Visual/`.
- Backend, contratos, rotas e regras: nada.

## 7. Validação prevista

- `npm run build` e `npm run lint` no web. `npm run typecheck`, `npm run lint` e `expo export` no mobile. `dotnet test` no backend, para confirmar que nada mudou.
- **Capturas do web** em 360, 768, 1200 e 1440 px com Playwright (via `npx`, sem entrar no projeto). Eu reviso as imagens antes de entregar.
- **Mobile:** sem emulador funcionando, a validação visual fica limitada. Proponho terminar a instalação do emulador para capturar as telas. A instalação foi interrompida antes.
- Fluxo manual na API: login, agenda, cancelamento, mensalidades e registro de pagamento, para confirmar que nada funcional mudou.
