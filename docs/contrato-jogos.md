# Contrato da API de mensais, jogos e convites

Fonte da verdade: [`contrato/openapi.json`](../contrato/openapi.json), gerado a partir de
`src/FutMoleque.Api/Funcionalidades/Jogos` (Issue #41). Regras no plano de jogos (`docs/plano-jogos.md` da pasta do projeto).
As rotas estão implementadas nas Issues #42 (mensal), #43 (avulso e conflito), #44 (convites, presença e próximas peladas)
#49 (mensal com vários horários na semana), #50 (início e fim automáticos) e #65 (busca de peladas e solicitações).

Todas as rotas pedem o JWT (`Authorization: Bearer`). Quem não é do mensal (ou convidado do avulso) recebe 404,
para não revelar que ele existe. Erros seguem o Problem Details; validação traz `errors` por campo (ex.: `Jogo.Nome`).

## Rotas

| Rota | Corpo | Respostas |
|---|---|---|
| `GET /dias-da-semana` | | 200 `[{ diaDaSemana, nome }]` (domingo a sábado, para o select) |
| `POST /mensais` | corpo do mensal (abaixo) | 201 mensal · 400 |
| `GET /mensais` | | 200 `[MensalResumo]` (os meus, com o próximo jogo) |
| `GET /mensais/{id}` | | 200 mensal (com o próximo jogo e as 5 últimas partidas) · 404 |
| `PUT /mensais/{id}` | corpo do mensal | 200 mensal · 400 · 403 não é admin · 404 |
| `GET /mensais/{id}/membros` | | 200 `[{ id, nome, posicao, papel }]` (organizador, administradores e mensalistas, cada grupo por nome) · 404 |
| `POST /mensais/{id}/convite` | | 200 `{ codigo }` (o anterior deixa de valer) · 403 · 404 |
| `POST /jogos` | `{ mensalId?, jogo }` | 201 jogo · 400 · 403 não é admin do mensal · 404 mensal · 409 conflito de horário |
| `GET /jogos/proximos` | | 200 `[JogoResumo]` (agendados ou em andamento, por início; também os em avaliação e os resultados, ver `contrato-partida.md`) |
| `GET /jogos/{id}` | | 200 jogo · 404 |
| `PUT /jogos/{id}` | `{ jogo }` | 200 jogo · 400 · 403 · 404 · 409 jogo que já começou, cancelado ou conflito |
| `POST /jogos/{id}/cancelar` | | 204 · 403 · 404 · 409 já cancelado ou já começou |
| `PUT /jogos/{id}/presenca` | `{ resposta: vou \| naoVou }` | 200 jogo · 400 · 404 · 409 jogo cancelado ou já começou |
| `PUT /jogos/{id}/jogadores/{usuarioId}/presenca` | `{ resposta }` | 200 jogo · 400 · 403 · 404 · 409 cancelado ou já terminou |
| `POST /jogos/{id}/convite` | | 200 `{ codigo }` · 403 · 404 · 409 jogo de mensal (usa o convite do mensal) |
| `GET /convites/{codigo}` | | 200 prévia · 404 código que não existe ou foi trocado |
| `POST /convites/{codigo}/entrar` | | 200 `{ tipo, id }` (para onde ir) · 404. Entrar de novo não duplica |
| `GET /peladas?busca=` | | 200 `[PeladaEncontrada]` (até 10 mensais e 10 avulsos; menos de 3 letras: lista vazia) |
| `POST /solicitacoes` | `{ tipo: mensal \| avulso, peladaId }` | 204 (pedir de novo não duplica) · 400 · 404 · 409 já está na pelada ou cadastro incompleto |
| `GET /solicitacoes` | | 200 `[Solicitacao]` (as pendentes das peladas que administro, da mais antiga para a mais nova) |
| `POST /solicitacoes/{id}/aceitar` | | 204 · 404 não é admin da pelada · 409 já respondida, ou o avulso começou ou foi cancelado |
| `POST /solicitacoes/{id}/recusar` | | 204 · 404 não é admin da pelada · 409 já respondida |

## Dados do avulso e do jogo (`jogo`)

| Campo | Regra |
|---|---|
| `nome` | 3 a 60 caracteres |
| `local` | nome da quadra, 2 a 80 caracteres |
| `data` | `aaaa-mm-dd`, de hoje em diante |
| `horarioInicio` | `hh:mm`, de 5 em 5 minutos, no fuso do jogo (padrão America/Sao_Paulo) |
| `duracaoMinutos` | 45, 60, 90, 120, 150, 180, 210 ou 240 |
| `jogadoresPorLado` | 1 a 11 (1x1 a 11x11) |
| `piso` | society, salao, grama, areia, terra |
| `vagas` | 2 a 60 |
| `precoAvulso` | opcional, 0 a 9999,99 (reais, só informativo) |
| `intensidade` | opcional: disputado, moderado, lazer |

## Corpo do mensal (`POST` e `PUT /mensais`)

```json
{
  "nome": "Teste mensal", "local": "Quadra Céu Azul",
  "duracaoMinutos": 60, "jogadoresPorLado": 6, "piso": "society", "vagas": 14,
  "precoAvulso": 20, "precoMensal": 15, "intensidade": "disputado",
  "horarios": [ { "id": null, "diaDaSemana": "sabado", "horarioInicio": "20:00" }, { "id": null, "diaDaSemana": "sabado", "horarioInicio": "21:00" } ]
}
```

- `nome`, `local`, `duracaoMinutos`, `jogadoresPorLado`, `piso`, `vagas`, `precoAvulso` e `intensidade`: as mesmas regras do avulso.
  A duração vale para todos os jogos do mensal. `precoMensal`: opcional, 0 a 9999,99.
- Sem data de início: o mensal vale pelos dias da semana, a partir do próximo jogo que ainda não começou.
- `vagas`: por jogo. O número do mensal é o padrão; cada jogo muda o seu em `PUT /jogos/{id}`, e editar o mensal não desfaz.
- `horarios`: de 1 a 7 (um por jogo da semana), cada um com `diaDaSemana` (domingo a sabado) e `horarioInicio` (`hh:mm`,
  de 5 em 5 minutos). O mesmo dia pode se repetir (3 jogos no sábado = 3 horários no sábado). Dois jogos não podem se cruzar
  (encostar pode; sábado 23:00 com 2 horas cruza domingo 00:30): o erro vem no item que cruza um anterior, na chave
  `Horarios[1].HorarioInicio`, com "Dois jogos no mesmo dia não podem se cruzar.".
- `id` do horário: `null` para um horário novo. Ao editar, mande o `id` que veio na resposta para manter os jogos daquele horário
  (e a presença); sem `id`, um horário com o mesmo dia e hora de um que já existe também é mantido. Horário que sai do corpo
  apaga os jogos futuros dele.
- Validação traz `errors` por campo no nível de cima (`Horarios`, `Horarios[0].HorarioInicio`).

## Respostas

- **MensalResumo:** `id`, `nome`, `local`, `horarios` (`[{ id, diaDaSemana, horarioInicio }]`, por dia da semana,
  domingo primeiro, e hora), `duracaoMinutos`, `meuPapel` (organizador, administrador, mensalista), `mensalistas`, `proximoJogo`.
- **Mensal:** `id` e os campos do corpo (`nome`, `local`, `duracaoMinutos`, `jogadoresPorLado`, `piso`, `vagas`,
  `precoAvulso`, `precoMensal`, `intensidade`, `horarios` com `id`), `fuso`, `organizador` (nome de exibição), `meuPapel`,
  `souAdministrador`, `mensalistas`, `codigoConvite` (só para os admins), `proximoJogo` (o próximo que não terminou) e `ultimosJogos`
  (as 5 últimas partidas que já terminaram, da mais recente para a mais antiga; cancelados ficam de fora).
- **JogoResumo:** `id`, `mensalId`, `nomeDoMensal`, `tipo` (mensal, avulso), `nome`, `local`, `inicio` e `fim`
  (ISO 8601 com o offset do fuso), `situacao` (agendado, emAndamento, finalizado, cancelado), `vagas`, `confirmados`, `minhaPresenca`.
- **Jogo:** `id`, `mensalId`, `nomeDoMensal`, `tipo`, `dados` (os dados acima), `inicio`, `fim`, `situacao`,
  `souOrganizador`, `souAdministrador`, `codigoConvite` (só admins de avulso solto), `minhaPresenca`, `jogadores`.
- **minhaPresenca:** `resposta` (pendente, vou, naoVou) e `posicaoNaEspera` (só na lista de espera; 1 = o próximo).
- **jogadores:** `id`, `nome` (apelido, senão o primeiro nome), `posicao`, `origem` (organizador, mensalista,
  convidado; o administrador do mensal é mensalista), `resposta`, `posicaoNaEspera`, `administrador`.
- **Prévia do convite:** `codigo`, `tipo`, `id`, `nome`, `local`, `organizador`, `horarios` (mensal; `diaDaSemana` e
  `horarioInicio` trazem o 1º deles) ou `inicio` (avulso), `participantes`, `jaParticipo`.
- **PeladaEncontrada:** `tipo`, `id`, `nome`, `local`, `organizador`, `horarios` (só no mensal) ou `inicio` (só no avulso),
  `participantes`, `participo` (já estou nela) e `jaPedi` (tenho um pedido pendente). Nunca traz o código do convite nem e-mail.
- **Solicitacao:** `id`, `tipo`, `peladaId`, `nomeDaPelada`, `jogadorId`, `jogador` (apelido, senão o primeiro nome) e `posicao`.

## Regras que a API aplica (Issues #42 a #44)

1. **Geração do mensal:** sempre os próximos 4 jogos de **cada** horário criados, na leitura (`GET /mensais`,
   `GET /mensais/{id}`, `GET /jogos/proximos`), sem duplicar (um jogo por horário e data). Editar o mensal muda os jogos
   futuros ainda agendados; se o horário mudar de dia ou sair do corpo, os jogos futuros
   fora da regra nova saem e os novos são gerados, com a presença zerada. O jogo que, pela regra, já teria começado (remarcado
   para depois ou com o horário novo já passado hoje) fica como está. Jogo da semana cancelado não volta.
2. **Conflito (409):** o avulso de um mensal não pode cruzar o horário (início até o fim) de um jogo agendado do mensal
   no mesmo dia, de qualquer horário do mensal, inclusive semanas ainda não geradas, nem de outro avulso agendado do mesmo mensal.
   Encostar pode (08:30 às 10:30 aceita avulso às 10:30). Cancelado libera o horário,
   e o horário de hoje que já tinha começado quando o mensal foi criado não conta (esse jogo não é gerado).
   Mensagem: "Já existe um jogo deste mensal nesse dia e horário." (no `detail` do Problem Details; 403 e os outros 409
   também trazem a mensagem para a tela em `detail`). A regra vale também ao editar um jogo do mensal. Editar um jogo da
   semana muda só ele, até o mensal ser editado de novo (aí ele segue o mensal, menos as vagas que ele tinha mudado).
3. **Presença:** até o início. Lotado, o Vou entra na lista de espera por ordem de resposta, mensalista na frente
   do convidado. Quem sai libera a vaga para o primeiro da espera. Repetir a mesma resposta não muda nada (na espera, não perde
   o lugar); quem sai da espera e volta vai para o fim. Quem está dentro não sai quando um mensalista chega depois.
   Mais vagas ao editar tiram gente da espera; menos vagas não tiram ninguém de dentro. Um admin (organizador ou
   administrador, Issue #56) ajusta a presença de qualquer convidado até o fim do jogo; com o jogo rolando, o Vou confirma
   sem limite de vagas (409 no jogo cancelado ou que já terminou). `confirmados` não conta a espera.
4. **Convite:** código legível (ex.: PDA-7K3Q); o link é `{Front:Url}/convite/{codigo}`. Maiúsculas ou minúsculas valem.
   Quem entra no mensal vira mensalista e convidado dos jogos agendados que ainda não começaram (e dos que forem gerados);
   no avulso solto, convidado. `/jogos/proximos` traz os jogos agendados que ainda não terminaram, de todos os mensais e avulsos
   de quem está logado, por início.
5. **Situação pelo relógio (Issue #50):** todo jogo, do mensal ou avulso, começa sozinho no início e termina sozinho no fim
   (início + duração), sem tarefa agendada: a API calcula a `situacao` a cada resposta. `agendado` antes do início,
   `emAndamento` do início até o fim, `finalizado` depois do fim, e `cancelado` (o único guardado além de agendado).
   A presença fecha no início (409 "O jogo já começou: a presença fecha no início."). Editar e cancelar só antes do início
   (409). Os admins seguem ajustando a presença depois do início, até o fim. `/jogos/proximos` e o `proximoJogo` do mensal trazem os
   agendados e os em andamento; o finalizado sai deles e vai para `ultimosJogos` do mensal.
6. **Busca de peladas (Issue #65):** pelo nome (3 letras ou mais, sem diferença de maiúsculas e acento) ou pelo código do convite
   inteiro. Acha todos os mensais e os avulsos soltos que ainda não começaram; o avulso de um mensal não aparece (entra-se pelo
   mensal), nem o avulso de onde um admin tirou quem busca (para ele, pedir também responde 404).
7. **Solicitações (Issue #65):** só quem tem o cadastro completo pede. Só os admins da pelada veem e respondem; para os outros é 404.
   A primeira resposta vale: o pedido some para todos os admins e quem responder depois recebe 409
   "Outro administrador já respondeu essa solicitação.". Aceito, vira mensalista (e convidado dos próximos jogos) ou convidado do
   avulso, com a presença pendente, como quem entra pelo convite. Recusado, pode pedir de novo; quem pediu não é avisado. Quem
   entra pelo convite ou é adicionado por um admin tem o pedido fechado. O pedido de um avulso que começou ou foi cancelado sai da lista.
