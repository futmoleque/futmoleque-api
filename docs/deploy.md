# Deploy (fase de testes, tudo grátis)

| Parte | Onde | Endereço |
|---|---|---|
| Front | Cloudflare Pages, projeto `futmoleque` | https://futmoleque.pages.dev |
| API | Render, serviço `futmoleque-api` (plano free, Virgínia) | https://futmoleque-api.onrender.com |
| Banco | Neon, projeto `futmoleque` (Free, `aws-us-east-1`, Postgres 18) | só a API e o GitHub têm a conexão |

Nenhum dos três tem cartão cadastrado. Se algum pedir cartão, pare: é cobrança em potencial.

## Como publica
- **API**: cada push na `main` (PR mesclado) faz o Render construir o `Dockerfile` e publicar, só depois que o CI passar (`autoDeployTrigger: checksPass` no `render.yaml`). Ao subir, a API aplica as migrações novas. Toda migração precisa funcionar com o código anterior (só adicionar; remover em outro PR).
- **Front**: cada push na `main` do futmoleque-web faz o Cloudflare Pages rodar `npm run build` e publicar `dist`. A URL da API vem do `.env.production`.
- Conferir a versão no ar: `GET /versao` devolve o commit.

## Variáveis da API (Render)
Fixas no `render.yaml`: `ASPNETCORE_ENVIRONMENT=Production`, `PORT=8080`, `Front__Url`, `Front__IniciarJunto=false`, `Email__LimiteDiario=200` (o PC fica com 80; a cota do Brevo, 300/dia, é da conta) e `Jwt__Chave` (gerada pelo Render).
Coladas no painel (nunca no repositório): `ConnectionStrings__Banco` (a URL do Neon, como ele mostra), `Email__ChaveBrevo`, `Email__Remetente`.

## Segredos no GitHub (futmoleque-api)
`BANCO_PRODUCAO` (secret) e `API_URL` (variable), gravados pelo `scripts\configurar-producao.ps1` da pasta do projeto. Só o botão de zerar usa.

## Zerar os dados de produção
Apaga tudo (contas, fotos, e-mails enviados) **sem backup** e recria as tabelas vazias, com estados e cidades:
`gh workflow run zerar-producao.yml -R futmoleque/futmoleque-api -f confirmacao=ZERAR`
(ou Actions > Zerar produção > Run workflow, digitando ZERAR). O workflow apaga o schema, recria as tabelas rodando as migrações no próprio GitHub (com estados e cidades) e confere `/estados`. Não precisa do Deploy Hook do Render.

## Desfazer
Botão Rollback do Render (API) e do Pages (front). O banco não tem backup nesta fase.

## Limites grátis e sintomas
- Render: a API dorme após 15 min sem uso e leva cerca de 1 min para acordar (o front avisa). 750 h/mês por conta: não criar outro serviço free. Sem cartão, se estourar, o serviço é suspenso até o mês seguinte.
- Neon: 100 CU-h/mês e 1 GB; ao passar, as escritas falham (não cobra).
- Brevo: passou de 200 e-mails em 24 h, a API responde 503 "O sistema está com instabilidade..." e não envia nada.
