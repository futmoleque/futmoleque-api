# futmoleque-api

API do FutMoleque, o app para organizar peladas.

- Stack: C# .NET 11 com minimal APIs por funcionalidade, EF Core + PostgreSQL, Identity + JWT, OpenAPI com Scalar e testes xUnit.
- Tarefas nas [Issues](https://github.com/futmoleque/futmoleque-api/issues), um milestone por marco.

## Como contribuir

Leia o [CONTRIBUTING.md](CONTRIBUTING.md) antes do primeiro commit.

## Rodar no PC

Precisa do .NET SDK 11, do PostgreSQL e de dois segredos (uma vez; ficam fora do repositório, no user-secrets):

```bash
dotnet user-secrets set "Jwt:Chave" "<frase longa e aleatória, 32+ caracteres>" --project src/FutMoleque.Api
dotnet user-secrets set "ConnectionStrings:Banco" "Host=localhost;Username=postgres;Password=<senha>;Database=futmoleque" --project src/FutMoleque.Api
```

Em Development a API aplica as migrations ao iniciar.

**E-mails (confirmação e nova senha):** sem configuração, vão só para o log do console. Para enviar de verdade pelo [Brevo](https://www.brevo.com) (plano grátis de 300 por dia, sem domínio próprio), crie a conta, verifique o e-mail remetente em *Senders* e gere uma chave em *SMTP & API → API Keys*. Depois:

```bash
dotnet user-secrets set "Email:Remetente" "<e-mail verificado no Brevo>" --project src/FutMoleque.Api
dotnet user-secrets set "Email:ChaveBrevo" "<chave xkeysib-...>" --project src/FutMoleque.Api
```

No servidor, as variáveis são `Email__Remetente` e `Email__ChaveBrevo`.

**Nunca passa do grátis:** a API conta os e-mails entregues ao Brevo nas últimas 24 h (tabela `email_enviado`) e, ao chegar em `Email:LimiteDiario` (280, abaixo dos 300 por dia do plano grátis), não chama mais o Brevo. Quando um e-mail não pode sair (teto atingido ou recusa do Brevo), a rota responde **503** com "O sistema está com instabilidade e será resolvido pelo administrador." e o motivo real fica no log; no cadastro, a conta é desfeita para a pessoa tentar de novo depois. Não cadastre cartão no Brevo.

Os e-mails vão em HTML (layout com a identidade em `Infra/Email/LayoutDoEmail.cs`) e em texto puro. O escudo no topo vem de `assets/email/escudo.png`, servido pelo GitHub na URL de `Email:UrlDoEscudo` (padrão no `appsettings.json`, a imagem da main). Sem a URL, vai só o nome FutMoleque.

**API e front juntos (o jeito padrão):** com o clone `futmoleque-web` ao lado deste (e `npm install` nele), F5 no Visual Studio, `dotnet run --project src/FutMoleque.Api` ou `scripts\iniciar.ps1` sobem a API (http://localhost:5000) e o front (http://localhost:5173), que abre no navegador pelo F5. Em Development a API sobe o Vite junto (`Infra/FrontEmDesenvolvimento.cs`); se um cair, os dois param. Se o front já estiver rodando, a API usa esse. Para subir só a API: `Front:IniciarJunto=false`. O `npm run dev` no web também sobe os dois. O CORS libera só a origem `Front:Url`.

No Visual Studio 2026: abra `FutMoleque.slnx` e rode o perfil `FutMoleque.Api` (F5); o Scalar fica em http://localhost:5000/scalar. Pelo terminal:

```bash
dotnet run --project src/FutMoleque.Api   # API em http://localhost:5000
dotnet test                               # testes (banco em TESTES_BANCO, veja abaixo)
```

- `GET /saude`: health check.
- `GET /openapi/v1.json`: OpenAPI gerado; o contrato versionado fica em [`contrato/openapi.json`](contrato/openapi.json) e é explicado em [`docs/contrato-contas.md`](docs/contrato-contas.md), [`docs/contrato-jogos.md`](docs/contrato-jogos.md) e [`docs/contrato-partida.md`](docs/contrato-partida.md). `GET /scalar`: documentação interativa.

Os testes recriam o banco `futmoleque_testes`. Sem a variável `TESTES_BANCO`, usam `Host=localhost;Username=postgres;Password=postgres;Database=futmoleque_testes`:

```powershell
$env:TESTES_BANCO = "Host=localhost;Username=postgres;Password=<senha>;Database=futmoleque_testes"
```

Nova migration: `dotnet tool restore` e `dotnet ef migrations add Nome -p src/FutMoleque.Api -o Infra/Banco/Migrations`.

Toda tabela tem `data_criacao` e `data_atualizacao`, preenchidas sozinhas ao salvar pelo EF (`Infra/Banco/DatasDoRegistro.cs`): a segunda fica vazia até a primeira alteração. Tabela nova ganha as duas sem configurar nada; não use `ExecuteUpdate` sem atualizar `DataAtualizacao`. Exceção: o que o próprio banco muda por chave estrangeira (`SET NULL`, como nos jogos antigos de um horário que saiu do mensal) não conta como alteração.

## Estrutura

- `src/FutMoleque.Api`: minimal APIs, uma pasta por funcionalidade em `Funcionalidades/`.
- `tests/FutMoleque.Api.Testes`: testes xUnit (v3, Microsoft.Testing.Platform).
- CI (`.github/workflows/ci.yml`): build e testes em todo PR, com Postgres em container.
