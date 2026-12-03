# CLAUDE.md — ChoppBook

Guia para quem (humano ou agente) for evoluir este código. Leia antes de mudar regras de negócio.

## Comandos

```powershell
cd backend; dotnet build; dotnet test        # build + testes (unitários e integração)
cd frontend; npm start                       # dev server em :4200 (proxy para a API em :5080)
cd frontend; npm run build                   # build de produção
docker compose up --build                    # stack completa (requer .env, veja .env.example)
```

Nova migração (PostgreSQL é o banco oficial):

```powershell
cd backend
dotnet ef migrations add <Nome> -p ChoppBook.Infrastructure -s ChoppBook.Api -o Persistence/Migrations
```

`DesignTimeDbContextFactory` permite gerar migrações sem banco ou segredos configurados.

## Arquitetura

Camadas em `backend/` (dependências só apontam para dentro):

- **Domain** — entidades e regras puras, sem EF/HTTP. `BookSelection` é o *aggregate root*: toda mudança de estado de uma seleção (indicar, votar, reabrir, iniciar votação, finalizar, cancelar) passa por métodos dele, que lançam `DomainException(code, mensagem)`. `VoteTallyCalculator` faz a apuração; `BookNormalizer` normaliza título/autor/ISBN.
- **Application** — casos de uso (`*Service`), DTOs (`Dtos/Dtos.cs`), mapeamentos e permissões (`Common/Mapping.cs`), interfaces de infraestrutura (`Common/Abstractions.cs`). Fala com o banco via `IAppDbContext`.
- **Infrastructure** — `AppDbContext`, configurações EF (`Persistence/Configurations.cs`), migrações, Identity, JWT, catálogo externo (Google Books → Open Library), e-mail, armazenamento de arquivos, `DbSeeder`.
- **Api** — controllers finos, `ApiExceptionHandler`, hub SignalR, `Program.cs`.

Frontend (`frontend/src/app`): `core/` (API, auth, guards, interceptor, tema, toasts, tempo real), `shared/` (componentes de UI), `layout/` (shell), `pages/` (uma página por rota, lazy-loaded).

## Regras de negócio (fonte da verdade: `Domain/Entities/BookSelection.cs`)

- **Estados**, sempre nesta ordem: `AwaitingNominations → NominationsCompleted → VotingOpen → VotingCompleted → Finished`. `Cancelled` a partir de qualquer estado ativo. Não há saltos.
- **Participantes**: mínimo 2, definidos na criação. Uma única seleção ativa por vez (garantida com `ClubSettings.SelectionLock` + concorrência otimista).
- **Indicações**: exatamente 3 livros distintos por participante, dentro do limite de páginas da seleção (padrão 200–300, configurável pelo admin). Reenviar substitui as indicações (permitido em `AwaitingNominations` e `NominationsCompleted`). `NominationsCompleted` é automático quando todos indicaram.
- **Consolidação**: mesmo ISBN, ou mesmo título+autor normalizados (sem acentos, minúsculas, pontuação vira espaço), viram **um único `Book`**; todos os indicadores ficam ligados a ele. Se o livro já existe no catálogo, **o número de páginas do catálogo prevalece** sobre o informado.
- **Sigilo**: indicações só são visíveis a partir de `VotingOpen`. Quem indicou cada livro só aparece após `Finished`. Votos individuais **nunca** são expostos — nem para admin; apenas totais agregados no resultado.
- **Iniciar votação**: só o criador (ou admin), só em `NominationsCompleted`, e só se todo participante tiver ≥ 3 livros elegíveis (livros que ele não indicou). Caso contrário retorna `422` (`insufficient_options`); o detalhe da seleção expõe `participantsWithoutEnoughOptions` ao criador.
- **Reabrir indicações**: limpa as indicações apenas de quem compartilha livros com outros (causa típica de falta de opções); se ninguém compartilha, limpa de todos.
- **Votação**: Top 3 com 3/2/1 pontos, posições 1..3 únicas, livros distintos, nunca um livro que o próprio eleitor indicou. Pode alterar o voto enquanto `VotingOpen`. Sem parciais. A ordem das opções é embaralhada de forma determinística por usuário (seed SHA-256) para evitar viés de posição.
- **Finalizar**: o criador (ou admin) revela o resultado em `VotingCompleted`, ou em `VotingOpen` se o prazo de votação passou e há ao menos 1 voto. **Idempotente** (repetir retorna o mesmo resultado) e executado em transação.
- **Desempate**: pontos → nº de votos em 1º → em 2º → em 3º → sorteio (`IRandomSource`, criptográfico), persistido em `SelectionResult.DecidedByDraw`. Nunca recalcule um resultado já gravado.
- **Avaliações** (`BookReview` + `BookReviewService`): só para livros lidos pelo clube (vencedores de seleções `Finished`, senão `422 book_not_read`), por qualquer membro ativo, mesmo sem ter participado da seleção. Nota inteira de 1 a 5 e comentário opcional (≤ 2000), uma por membro e livro (índice único; o `PUT .../reviews/me` cria ou atualiza). Remoção pelo autor ou por um admin. Avaliações **não** são sigilosas como os votos: autor e nota são públicos para o clube.
- **Nota geral e ranking**: nota geral = média simples das avaliações (arredondada a 1 casa só na exibição). O ranking ordena por média e depois por nº de avaliações; empate nos dois divide a posição ("1, 2, 2, 4") em `BookReviewService.ComputePositions`. Livros lidos sem avaliação ficam no fim, sem posição.
- **Permissões**: admin = primeiro usuário cadastrado (ou definido por outro admin). Criar seleção: admin, usuário com `CanCreateSelections` ou todos se `MembersCanCreateSelections`. Usuário desativado perde acesso imediatamente (o `OnTokenValidated` relê `IsActive` e `Role` do banco a cada requisição).

## Decisões técnicas

- **IDs gerados no domínio** (`Guid.NewGuid()`), por isso `ValueGeneratedNever` em todas as entidades de domínio. Sem isso o EF trata filhos novos como existentes (erro "expected to affect 1 row").
- **Integridade no banco além do domínio**: FKs compostas `(SelectionId, UserId)` de `Vote`/`BookNomination` para `SelectionParticipant`; índices únicos em votos (posição e livro por eleitor), resultados e livros; *check constraints* em páginas, posição e pontos.
- **Concorrência**: `BookSelection.ConcurrencyStamp` é token de concorrência; serviços que alteram seleções usam `ConcurrencyRetry` (4 tentativas, depois `409`).
- **Erros**: `DomainException → 422` (com `code`), validação → `400`, não encontrado → `404`, sem permissão → `403`, conflito → `409`. Sempre `ProblemDetails` com título em pt-BR; o frontend exibe `detail`/`title`.
- **Auth**: access token JWT curto (15 min, claim `sub` = id), refresh token rotativo de 14 dias guardado como hash SHA-256. `MapInboundClaims = false`. SignalR recebe o token por `?access_token=`. Rate limit `auth` nos endpoints de autenticação. Recuperação de senha sem SMTP registra o link no log.
- **Tempo real**: o hub só emite `selectionChanged { selectionId }` para os clientes autenticados (clube único); os clientes buscam o estado atualizado via REST. Nunca envie dados sensíveis pelo hub.
- **SQLite** existe apenas para desenvolvimento/testes (`Database:Provider=Sqlite`). O esquema vem de `SqliteSchemaUpdater`: `EnsureCreated` em banco vazio e, em banco existente, `CREATE ... IF NOT EXISTS` das tabelas/índices novos (colunas novas em tabelas antigas exigem apagar o `.db` local). Migrações são para PostgreSQL: toda mudança de modelo precisa de uma migração nova.
- **Hospedagem em serviço único** (Render): o `Dockerfile` da raiz copia o build do Angular para `wwwroot`; a API serve os arquivos e usa `index.html` como fallback das rotas do SPA (exceto `/api`, `/hubs`, `/uploads`, `/openapi`, `/scalar`). `UseRouting()` fica explícito depois de `UseStaticFiles` para o fallback não engolir os assets. Conexões no formato URL (`postgres://...`) são convertidas em `DependencyInjection.ToNpgsqlConnectionString`; sem `App:FrontendUrl`, usa-se `RENDER_EXTERNAL_URL`.
- **Proxy reverso**: com `ReverseProxy:TrustForwardedHeaders=true` (ligado no Compose) a API usa `X-Forwarded-For` para o rate limit. Não ligue se a API estiver exposta diretamente.

## Convenções

- **Idioma**: todo texto visível ao usuário (UI, mensagens de erro, e-mails, títulos de ProblemDetails) em **pt-BR**. Código, identificadores e enums em inglês; comentários em pt-BR.
- **Segredos**: nunca no repositório. `appsettings.json` traz chaves vazias; use `dotnet user-secrets`, variáveis de ambiente ou `.env` (ignorado pelo git). `Jwt:Secret` com < 32 caracteres impede a API de subir.
- **Backend**: controllers não têm regra de negócio; validam autorização via serviços (`Permissions.*`), nunca confiam no frontend. Datas sempre UTC (`DateTime` convertido no `AppDbContext`). Regras novas de seleção entram no aggregate + teste unitário em `Unit/BookSelectionTests.cs`; fluxos HTTP em `Integration/`.
- **Frontend**: componentes standalone, `ChangeDetectionStrategy.OnPush`, signals e `input()`, controle de fluxo `@if/@for`. Tailwind v4: tokens em `@theme` (`src/styles.css`), modo escuro por classe `.dark` (`@custom-variant dark`), botões como `@utility btn-*` (v4 não aceita `@apply` de classes próprias). Em bindings de classe com `:`/`/`, use `[class]="cond ? '...' : ''"`.
- **Identidade visual**: Âmbar `#D97706`, Marrom `#422006`, Bege `#F5EBDD`, Branco, Grafite `#18181B`. Títulos em Fraunces, texto em Inter. Capas ausentes usam a capa tipográfica gerada em `BookCoverComponent`.
- **Seed** (`DbSeeder`): só roda com banco vazio e `Seed:DemoPassword` definido; deve continuar determinístico (sementes fixas) e passar em `SeedTests`.
