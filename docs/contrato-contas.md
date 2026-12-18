# Contrato da API de contas

Fonte da verdade: [`contrato/openapi.json`](../contrato/openapi.json) (OpenAPI 3.1), gerado a partir de
`src/FutMoleque.Api/Funcionalidades/Contas`. O front gera o cliente desse arquivo (openapi-typescript + openapi-fetch).
O teste `ContratoTestes` falha se o código e o arquivo divergirem; para mudar o contrato de propósito:

```bash
ATUALIZAR_CONTRATO=1 dotnet test    # PowerShell: $env:ATUALIZAR_CONTRATO=1; dotnet test
```

## Rotas

| Rota | Corpo | Respostas |
|---|---|---|
| `POST /contas/cadastro` | `nome`, `email`, `senha` (8+) | 201 perfil · 400 validação · 409 e-mail já cadastrado |
| `POST /contas/confirmar-email` | `email`, `token` | 204 · 400 token inválido ou vencido |
| `POST /contas/reenviar-confirmacao` | `email` | 202 (sempre) |
| `POST /contas/login` | `email`, `senha` | 200 `{ token, expiraEm }` · 401 credenciais inválidas · 403 e-mail não confirmado · 429 muitas tentativas |
| `POST /contas/recuperar-senha` | `email` | 202 (sempre) |
| `POST /contas/redefinir-senha` | `email`, `token`, `novaSenha` (8+) | 204 · 400 token inválido ou senha fraca |
| `GET /contas/perfil` | (Bearer) | 200 `{ id, nome, email }` · 401 |
| `PUT /contas/perfil` | `nome` (Bearer) | 200 perfil · 400 · 401 |

- Erros seguem o Problem Details (`application/problem+json`); erros de validação trazem `errors` por campo.
- As rotas com "202 (sempre)" não dizem se o e-mail existe, para não expor quem tem conta.

## Fluxos

1. **Cadastro e primeiro acesso:** o cadastro envia um e-mail com o link
   `{Front:Url}/confirmar-email?email=...&token=...`. A tela do front manda `email` e `token` para
   `POST /contas/confirmar-email`. Até confirmar, o login responde 403.
2. **Recuperar senha:** `POST /contas/recuperar-senha` envia o link
   `{Front:Url}/redefinir-senha?email=...&token=...`. A tela do front pede a nova senha e chama
   `POST /contas/redefinir-senha`.
3. Os tokens dos links valem 24 horas; o de senha serve uma vez.
4. Senha: 8+ caracteres, com letra minúscula e número. Cinco senhas erradas seguidas bloqueiam o login por 5 minutos (429).
5. Os tokens vão no link em Base64Url; o front devolve o valor como recebeu.

## JWT

- Enviado em `Authorization: Bearer <token>`.
- Assinatura HS256 com a chave `Jwt:Chave` (32+ caracteres; user-secrets no PC, variável `Jwt__Chave` no servidor).
- Validade de 24 horas (`Jwt:HorasDeValidade`); sem refresh token na v1: vencido, o app pede login de novo.

| Claim | Valor |
|---|---|
| `iss` | `futmoleque-api` (`Jwt:Emissor`) |
| `aud` | `futmoleque` (`Jwt:Publico`) |
| `sub` | id do usuário (GUID) |
| `email` | e-mail do usuário |
| `name` | nome do usuário |
| `jti` | id único do token |
| `iat`, `exp` | emissão e vencimento (segundos Unix) |
