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
| `POST /contas/cadastro` | `email`, `senha` (8+): pré-cadastro | 202 sem corpo, com e-mail novo ou já cadastrado (não revela quem tem conta) · 400 validação (senha fraca dá 400 mesmo com conta) |
| `POST /contas/confirmar-email` | `email`, `token` | 204 · 400 token inválido ou vencido |
| `POST /contas/reenviar-confirmacao` | `email` | 202 (sempre) |
| `POST /contas/login` | `email`, `senha` | 200 `{ token, expiraEm }` · 401 credenciais inválidas · 403 e-mail não confirmado · 429 muitas tentativas |
| `POST /contas/recuperar-senha` | `email` | 202 (sempre) |
| `POST /contas/redefinir-senha` | `email`, `token`, `novaSenha` (8+) | 204 · 400 token inválido ou senha fraca |
| `GET /contas/perfil` | (Bearer) | 200 `{ id, email, cadastroCompleto, dados, peDominante, posicoes, atributos, cartinha }` · 401. `cartinha` (sempre presente): `categoria` (bronze, prata, ouro), `partidas`, `fotoAtualizadaEm` (null sem foto). `dados`: `nome`, `apelido`, `dataNascimento`, `celular`, `uf`, `cidadeId`, `cidade` (nome); vem assim que houver nome, com o resto null até o passo 1 ser salvo (passo 1 salvo = `cidadeId` preenchido) |
| `PUT /contas/perfil/dados` | passo 1: `nome`, `apelido` (opcional, 2 a 20; `null` sem apelido), `dataNascimento` (18+), `celular` (DDD + 9 dígitos, só números), `uf`, `cidadeId` (id do IBGE, da mesma UF) (Bearer) | 200 perfil · 400 (cidade de outra UF: erro em `cidadeId`) · 401 |
| `PUT /contas/perfil/pe` | passo 2: `peDominante` (direito, esquerdo, ambidestro) (Bearer) | 200 perfil · 400 · 401 |
| `PUT /contas/perfil/posicoes` | passo 3: `principal` (GOL, ZAG, ALA, VOL, MEI, ATA), `secundaria` (opcional, diferente da principal) (Bearer) | 200 perfil · 400 · 401 |
| `PUT /contas/perfil/atributos` | passo 4: `velocidade`, `chute`, `passe`, `drible`, `defesa`, `fisico`, `folego`, de 0 a 5 cada, soma de no máximo 15 (Bearer) | 200 perfil · 400 (soma acima de 15: erro em `soma`) · 401 |
| `PUT /contas/perfil/foto` | `multipart/form-data` com o arquivo no campo `foto`: JPG, PNG ou WebP (conferido pelos bytes iniciais) de até 1 MB (Bearer) | 200 perfil · 400 (erro em `foto`) · 401 |
| `GET /contas/perfil/foto` | (Bearer) | 200 bytes da imagem com o tipo salvo e `Cache-Control: private, no-cache` · 401 · 404 sem foto |
| `GET /estados` | | 200 `[{ uf, nome }]`, os 27 estados em ordem alfabética |
| `GET /estados/{uf}/cidades` | | 200 `[{ id, nome }]`, as cidades da UF (id do IBGE) em ordem alfabética · 404 UF que não existe |

- Erros seguem o Problem Details (`application/problem+json`); erros de validação trazem `errors` por campo.
- As rotas com "202 (sempre)" não dizem se o e-mail existe, para não expor quem tem conta.

## Fluxos

1. **Cadastro e primeiro acesso:** o cadastro responde 202 e envia um e-mail com o link
   `{Front:Url}/confirmar-email?email=...&token=...`. A tela do front manda `email` e `token` para
   `POST /contas/confirmar-email`. Até confirmar, o login responde 403.
   E-mail já cadastrado: a resposta é a mesma; o dono recebe a confirmação de novo (se faltar) ou um aviso de que já tem conta.
2. **Recuperar senha:** `POST /contas/recuperar-senha` envia o link
   `{Front:Url}/redefinir-senha?email=...&token=...`. A tela do front pede a nova senha e chama
   `POST /contas/redefinir-senha`.
3. Os tokens dos links valem 24 horas; o de senha serve uma vez.
4. Senha: 8+ caracteres, com letra minúscula e número. Cinco senhas erradas seguidas bloqueiam o login por 5 minutos (429).
5. Os tokens vão no link em Base64Url; o front devolve o valor como recebeu.
6. Limite de tentativas: as 6 rotas abertas acima (cadastro, confirmar, reenviar, login, recuperar e redefinir)
   somam no máximo `Seguranca:TentativasPorMinuto` (10) pedidos por minuto por IP. Acima disso: 429 com
   `detail` "Muitas tentativas. Aguarde um minuto e tente de novo." e o cabeçalho `Retry-After` (segundos).

## Segurança

- Todas as respostas: `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`.
- Em produção (`ASPNETCORE_ENVIRONMENT=Production`): lê `X-Forwarded-For` e `X-Forwarded-Proto` do proxy,
  manda HSTS (365 dias) e `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'`, leva HTTP para
  HTTPS (menos `/saude`) e não publica `/openapi` nem `/scalar`.

## JWT

- Enviado em `Authorization: Bearer <token>`.
- Assinatura HS256 com a chave `Jwt:Chave` (32+ caracteres; user-secrets no PC, variável `Jwt__Chave` no servidor).
- Validade de 1 hora (`Jwt:MinutosDeValidade`, 60). Renovação a cada uso: toda resposta 2xx a um pedido com token válido traz um token novo em `X-Token-Renovado` e a nova validade (ISO 8601) em `X-Token-Expira-Em`, cabeçalhos expostos no CORS; o front troca o token salvo. Quem fica 1 hora sem usar entra de novo.

| Claim | Valor |
|---|---|
| `iss` | `futmoleque-api` (`Jwt:Emissor`) |
| `aud` | `futmoleque` (`Jwt:Publico`) |
| `sub` | id do usuário (GUID) |
| `email` | e-mail do usuário |
| `name` | nome do usuário |
| `jti` | id único do token |
| `iat`, `exp` | emissão e vencimento (segundos Unix) |

## Cadastro completo

- Depois do pré-cadastro e do primeiro login, o front leva o jogador aos passos do cadastro completo
  e não deixa seguir para as outras telas enquanto `cadastroCompleto` for `false`.
- `dados` vem `null` sem nome e, com nome (contas antigas), traz o que já existe para pré-preencher; `peDominante`, `posicoes` e `atributos` vêm `null` até os passos 2, 3 e 4 serem salvos. O cadastro fica completo com os 4 passos salvos.
- O claim `name` do JWT é o apelido; sem apelido, o primeiro nome (o e-mail só antes do passo 1).
  O topo do front mostra o apelido ou o primeiro nome, nunca o e-mail.
- Estados e cidades vêm do IBGE (27 estados e 5.571 municípios), carregados no banco pela migração
  `CriaEstadoECidade` a partir de `src/FutMoleque.Api/Infra/Banco/Dados/*.csv` (tabelas `estado` e `cidade`,
  id = código do IBGE). A API não chama o IBGE em tempo de execução; para atualizar, troque os CSV e crie uma migração.
- Celular e nome completo só aparecem para o próprio jogador.

## Cartinha

- Categoria pelas partidas jogadas: bronze ao começar, prata com 20 ou mais, ouro com 70 ou mais
  (`CategoriasDaCartinha`). As partidas chegam no M4; até lá, `partidas` é 0 e toda cartinha é bronze.
- A foto fica na tabela `usuario_foto` (fora de `usuario`, para o perfil não carregar os bytes). Como a rota exige o
  Bearer, o front busca a imagem com `fetch` (não dá para usar a URL direto num `<img>`) e usa `fotoAtualizadaEm`
  como versão para buscar de novo depois de um envio.
- O envio é por JWT no header, sem cookie: a rota não usa antiforgery.
