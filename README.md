# ChoppBook 🍺📚

Aplicativo web do clube do livro: organiza a escolha da leitura do mês com indicações, votação Top 3 e revelação do resultado, além de guardar o histórico do clube em uma estante virtual com estatísticas.

- **Backend:** ASP.NET Core 9 (Web API), EF Core, PostgreSQL, ASP.NET Identity + JWT com refresh token, SignalR, OpenAPI (Scalar).
- **Frontend:** Angular 20 (standalone, signals), Tailwind CSS v4, Angular CDK (arrastar e soltar), canvas-confetti.
- **Infra:** Docker e Docker Compose (PostgreSQL + API + nginx servindo o SPA).

## Como funciona uma seleção

1. **Aguardando indicações:** cada participante indica exatamente 3 livros diferentes dentro do limite de páginas (200–300 por padrão). As indicações ficam ocultas até a votação.
2. **Indicações concluídas:** quando todos indicaram. O criador pode reabrir as indicações ou iniciar a votação (só é possível se todos tiverem ao menos 3 livros elegíveis, isto é, livros que não indicaram).
3. **Votação aberta:** cada participante monta seu Top 3 (3, 2 e 1 pontos), sem votar nos próprios livros. O voto pode ser alterado enquanto a votação estiver aberta; não há parciais.
4. **Votação concluída:** quando todos votaram. O criador revela o resultado.
5. **Finalizada:** pódio, ranking completo, percentuais e gráfico. Desempate: mais votos em 1º lugar → em 2º → em 3º → sorteio registrado no servidor.

Uma seleção ativa pode ser **cancelada** pelo criador (ou por um administrador) a qualquer momento.

## Avaliações e ranking dos livros lidos

Depois que um livro vence uma seleção, qualquer membro pode **avaliá-lo** de 1 a 5 estrelas, com comentário opcional. Cada membro tem uma avaliação por livro, que pode ser alterada ou removida a qualquer momento.

- **Nota geral:** média das avaliações, exibida com uma casa decimal, junto com a distribuição das notas.
- **Ranking** (*Nossa estante → Ranking*): ordena os livros lidos pela nota geral. Em caso de empate, fica à frente o livro com mais avaliações. Com nota e quantidade iguais, os livros dividem a posição. Livros ainda sem avaliação aparecem no fim, sem posição.
- Administradores podem remover qualquer avaliação (moderação de comentários).

## Executando com Docker Compose (recomendado)

Pré-requisitos: Docker com Compose v2.

```powershell
Copy-Item .env.example .env
```

Edite o `.env` e preencha **no mínimo** `POSTGRES_PASSWORD`, `JWT_SECRET` (32+ caracteres aleatórios) e, para os dados de demonstração, `SEED_DEMO_PASSWORD` (8+ caracteres, com letra minúscula e número). Depois:

```powershell
docker compose up --build -d
```

- App: <http://localhost:8080>
- Documentação da API: <http://localhost:8080/scalar>
- Saúde: <http://localhost:8080/health>

As migrações do banco são aplicadas automaticamente na inicialização da API. Dados persistem nos volumes `db-data` (PostgreSQL) e `api-data` (fotos de perfil e chaves de proteção de dados).

## Publicando no Render

O repositório traz um *Blueprint* (`render.yaml`) que cria um serviço web Docker (API + frontend na mesma imagem, via `Dockerfile` da raiz) e um PostgreSQL gerenciado, ambos no plano gratuito.

1. No [painel do Render](https://dashboard.render.com), clique em **New → Blueprint** e conecte este repositório do GitHub.
2. Confirme os recursos (`choppbook` e `choppbook-db`) e clique em **Deploy Blueprint**. O `Jwt__Secret` é gerado automaticamente e a conexão com o banco é configurada pelo próprio Blueprint.
3. Ao terminar, o app fica disponível em `https://<nome-do-serviço>.onrender.com`. **Cadastre-se primeiro**: a primeira conta criada vira administradora.

Observações do plano gratuito: o serviço "dorme" após 15 minutos sem acesso (o primeiro acesso seguinte leva ~1 minuto); o PostgreSQL gratuito expira após 30 dias; o disco é efêmero, então fotos de perfil enviadas se perdem a cada novo deploy. Para uso contínuo, mude os planos no `render.yaml`. Cada `git push` na `main` gera um novo deploy automaticamente.

## Executando localmente (sem Docker)

Pré-requisitos: .NET SDK 9, Node.js 20+ e (opcionalmente) PostgreSQL 15+.

### 1. API

Em Development a API roda **sem nenhuma configuração** (F5 no Visual Studio ou `dotnet run`): usa um banco SQLite local (`choppbook-dev.db`, criado automaticamente) e uma chave JWT temporária (os logins expiram ao reiniciar a API). Tabelas novas (de funcionalidades adicionadas depois) são criadas automaticamente nesse banco, sem apagar os dados.

```powershell
cd backend/ChoppBook.Api
dotnet run --launch-profile http
```

A API sobe na porta 5080. Ajustes opcionais, sempre fora do repositório, com `dotnet user-secrets` (ou variáveis de ambiente no formato `Secao__Chave`; no Visual Studio: botão direito no projeto → *Gerenciar Segredos do Usuário*):

```powershell
dotnet user-secrets set "Jwt:Secret" "<pelo-menos-32-caracteres-aleatorios>"
```

```powershell
dotnet user-secrets set "Seed:DemoPassword" "<senha-dos-membros-de-demonstracao>"
```

O primeiro mantém os logins entre reinícios. O segundo cria os dados de demonstração (com o banco vazio).

**Com PostgreSQL** em vez de SQLite:

```powershell
dotnet user-secrets set "Database:Provider" "Postgres"
```

```powershell
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=choppbook;Username=<usuario>;Password=<senha>"
```

### 2. Frontend

```powershell
cd frontend
npm install
npm start
```

Acesse <http://localhost:4200>. O servidor de desenvolvimento encaminha `/api`, `/hubs` e `/uploads` para `http://localhost:5080` (veja `frontend/proxy.conf.json`).

## Contas de demonstração

Com o seed habilitado e o banco vazio, são criados 6 membros, 20 livros, 3 seleções finalizadas (setembro a novembro de 2026) com avaliações dos livros lidos e a seleção de dezembro em andamento (Bruno, Carla e Diego já indicaram). Todos usam a senha definida em `Seed:DemoPassword` / `SEED_DEMO_PASSWORD`.

| Membro       | E-mail                 | Perfil                          |
| ------------ | ---------------------- | ------------------------------- |
| Ana Souza    | `ana@choppbook.dev`    | Administradora                  |
| Bruno Lima   | `bruno@choppbook.dev`  | Membro (pode criar seleções)    |
| Carla Mendes | `carla@choppbook.dev`  | Membro                          |
| Diego Rocha  | `diego@choppbook.dev`  | Membro                          |
| Elisa Prado  | `elisa@choppbook.dev`  | Membro                          |
| Felipe Costa | `felipe@choppbook.dev` | Membro                          |

Fora do seed, a **primeira conta cadastrada** vira administradora.

## Testes

```powershell
cd backend
dotnet test
```

- **Unitários:** máquina de estados da seleção, regras de indicação e votação, apuração e desempates (`ChoppBook.Tests/Unit`).
- **Integração:** fluxo completo via HTTP com `WebApplicationFactory` e SQLite temporário — permissões, autenticação, refresh token, sigilo dos votos, finalização idempotente e seed (`ChoppBook.Tests/Integration`).

Build de produção do frontend:

```powershell
cd frontend
npm run build
```

## API

Documentação interativa em `/scalar` (OpenAPI em `/openapi/v1.json`). Principais rotas:

| Área       | Rotas |
| ---------- | ----- |
| Autenticação | `POST /api/auth/register`, `login`, `refresh`, `logout`, `forgot-password`, `reset-password` |
| Usuários   | `GET /api/users`, `GET/PUT /api/users/me`, `POST /api/users/me/avatar`, `PUT /api/users/me/password`, `PUT /api/users/{id}` (admin) |
| Clube      | `GET /api/settings`, `PUT /api/settings` (admin), `GET /api/dashboard`, `GET /api/bookshelf`, `GET /api/statistics` |
| Livros     | `GET /api/books`, `GET /api/books/search?q=`, `GET /api/books/{id}` |
| Avaliações | `GET /api/books/ranking`, `GET /api/books/{id}/reviews`, `PUT/DELETE /api/books/{id}/reviews/me`, `DELETE /api/books/{id}/reviews/{reviewId}` (autor ou admin) |
| Seleções   | `GET /api/selections`, `GET /api/selections/active`, `GET/POST /api/selections`, `POST /api/selections/{id}/start-voting`, `reopen-nominations`, `finish`, `cancel` |
| Indicações | `GET /api/selections/{id}/nominations`, `GET/PUT /api/selections/{id}/nominations/me` |
| Votação    | `GET /api/selections/{id}/voting-options`, `GET/PUT /api/selections/{id}/votes/me` |
| Resultado  | `GET /api/selections/{id}/results` |

Tempo real: hub SignalR em `/hubs/selections` (evento `selectionChanged`).

## Estrutura

```
ChoppBook/
├── backend/
│   ├── ChoppBook.Api/             # Controllers, hub SignalR, Program.cs, tratamento de erros
│   ├── ChoppBook.Application/     # Casos de uso (services), DTOs, interfaces
│   ├── ChoppBook.Domain/          # Entidades, máquina de estados, apuração
│   ├── ChoppBook.Infrastructure/  # EF Core, Identity, JWT, catálogo de livros, seed
│   └── ChoppBook.Tests/           # Testes unitários e de integração
├── frontend/                      # Angular + Tailwind
├── docker-compose.yml
├── .env.example
└── CLAUDE.md                      # Regras de negócio, decisões e convenções
```
