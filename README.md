# futmoleque-api

API do FutMoleque, o app para organizar peladas.

- Stack: C# .NET 11 com minimal APIs por funcionalidade, EF Core + PostgreSQL, Identity + JWT, OpenAPI com Scalar e testes xUnit.
- Tarefas nas [Issues](https://github.com/futmoleque/futmoleque-api/issues), um milestone por marco.

## Como contribuir

Leia o [CONTRIBUTING.md](CONTRIBUTING.md) antes do primeiro commit.

## Rodar no PC

Precisa do .NET SDK 11 e da chave do JWT (uma vez, 32+ caracteres):

```bash
dotnet user-secrets set "Jwt:Chave" "<uma frase longa e aleatória>" --project src/FutMoleque.Api
```
No Visual Studio 2026: abra `FutMoleque.slnx` e rode o perfil `FutMoleque.Api` (F5), que abre o Scalar.

```bash
dotnet run --project src/FutMoleque.Api   # API em http://localhost:5000 (abre o Scalar)
dotnet test                               # testes
```

- `GET /saude`: health check.
- `GET /openapi/v1.json`: OpenAPI gerado; o contrato versionado fica em [`contrato/openapi.json`](contrato/openapi.json) e é explicado em [`docs/contrato-contas.md`](docs/contrato-contas.md). `GET /scalar`: documentação interativa.

## Estrutura

- `src/FutMoleque.Api`: minimal APIs, uma pasta por funcionalidade em `Funcionalidades/`.
- `tests/FutMoleque.Api.Testes`: testes xUnit (v3, Microsoft.Testing.Platform).
- CI (`.github/workflows/ci.yml`): build e testes em todo PR, com Postgres em container.
