# Contrato da API de mensais, jogos e convites

Fonte da verdade: [`contrato/openapi.json`](../contrato/openapi.json), gerado a partir de
`src/FutMoleque.Api/Funcionalidades/Jogos` (Issue #41). Regras no plano de jogos (`docs/plano-jogos.md` da pasta do projeto).
As rotas estão implementadas nas Issues #42 (mensal), #43 (avulso e conflito) e #44 (convites, presença e próximas peladas).

Todas as rotas pedem o JWT (`Authorization: Bearer`). Quem não é do mensal (ou convidado do avulso) recebe 404,
para não revelar que ele existe. Erros seguem o Problem Details; validação traz `errors` por campo (ex.: `Jogo.Nome`).

## Rotas

| Rota | Corpo | Respostas |
|---|---|---|
| `POST /mensais` | `{ jogo, precoMensal }` | 201 mensal · 400 |
| `GET /mensais` | | 200 `[MensalResumo]` (os meus, com o próximo jogo) |
| `GET /mensais/{id}` | | 200 mensal (com os próximos 4 jogos) · 404 |
| `PUT /mensais/{id}` | `{ jogo, precoMensal }` | 200 mensal · 400 · 403 não é organizador · 404 |
| `GET /mensais/{id}/membros` | | 200 `[{ id, nome, posicao, papel }]` · 404 |
| `POST /mensais/{id}/convite` | | 200 `{ codigo }` (o anterior deixa de valer) · 403 · 404 |
| `POST /jogos` | `{ mensalId?, jogo }` | 201 jogo · 400 · 403 não é organizador do mensal · 404 mensal · 409 conflito de horário |
| `GET /jogos/proximos` | | 200 `[JogoResumo]` (mensais e avulsos agendados, por data) |
| `GET /jogos/{id}` | | 200 jogo · 404 |
| `PUT /jogos/{id}` | `{ jogo }` | 200 jogo · 400 · 403 · 404 · 409 jogo não agendado ou conflito |
| `POST /jogos/{id}/cancelar` | | 204 · 403 · 404 · 409 já cancelado |
| `PUT /jogos/{id}/presenca` | `{ resposta: vou \| naoVou }` | 200 jogo · 400 · 404 · 409 jogo cancelado ou já começou |
| `PUT /jogos/{id}/jogadores/{usuarioId}/presenca` | `{ resposta }` | 200 jogo · 400 · 403 · 404 · 409 |
| `POST /jogos/{id}/convite` | | 200 `{ codigo }` · 403 · 404 · 409 jogo de mensal (usa o convite do mensal) |
| `GET /convites/{codigo}` | | 200 prévia · 404 código que não existe ou foi trocado |
| `POST /convites/{codigo}/entrar` | | 200 `{ tipo, id }` (para onde ir) · 404. Entrar de novo não duplica |

## Dados do jogo (`jogo`)

| Campo | Regra |
|---|---|
| `nome` | 3 a 60 caracteres |
| `local` | nome da quadra, 2 a 80 caracteres |
| `data` | `aaaa-mm-dd`, de hoje em diante. No mensal, a data do 1º jogo (o dia da semana sai dela) |
| `horarioInicio` | `hh:mm`, de 5 em 5 minutos, no fuso do mensal (padrão America/Sao_Paulo) |
| `duracaoMinutos` | 45, 60, 90, 120, 150, 180, 210 ou 240 |
| `jogadoresPorLado` | 1 a 11 (1x1 a 11x11) |
| `piso` | society, salao, grama, areia, terra |
| `genero` | masculino, feminino, misto |
| `vagas` | 2 a 60 |
| `precoAvulso` | opcional, 0 a 9999,99 (reais, só informativo) |
| `intensidade` | opcional: disputado, moderado, lazer |
| `idadeMinima`, `idadeMaxima` | opcionais, 10 a 60 (60 = 60+), mínima até a máxima |

## Respostas

- **MensalResumo:** `id`, `nome`, `local`, `diaDaSemana` (domingo a sabado), `horarioInicio`, `duracaoMinutos`,
  `meuPapel` (organizador, mensalista), `mensalistas`, `proximoJogo`.
- **Mensal:** `id`, `jogo` (os dados acima), `precoMensal`, `diaDaSemana`, `fuso`, `organizador` (nome de exibição),
  `meuPapel`, `mensalistas`, `codigoConvite` (só para o organizador), `proximosJogos` (4).
- **JogoResumo:** `id`, `mensalId`, `nomeDoMensal`, `tipo` (mensal, avulso), `nome`, `local`, `inicio` e `fim`
  (ISO 8601 com o offset do fuso), `situacao` (agendado, cancelado), `vagas`, `confirmados`, `minhaPresenca`.
- **Jogo:** `id`, `mensalId`, `nomeDoMensal`, `tipo`, `dados` (os dados acima), `inicio`, `fim`, `situacao`,
  `souOrganizador`, `codigoConvite` (só organizador de avulso solto), `minhaPresenca`, `jogadores`.
- **minhaPresenca:** `resposta` (pendente, vou, naoVou) e `posicaoNaEspera` (só na lista de espera; 1 = o próximo).
- **jogadores:** `id`, `nome` (apelido, senão o primeiro nome), `posicao`, `origem` (organizador, mensalista,
  convidado), `resposta`, `posicaoNaEspera`.
- **Prévia do convite:** `codigo`, `tipo`, `id`, `nome`, `local`, `organizador`, `diaDaSemana` e `horarioInicio`
  (mensal) ou `inicio` (avulso), `participantes`, `jaParticipo`.

## Regras que a API aplica (Issues #42 a #44)

1. **Geração do mensal:** sempre as próximas 4 semanas criadas, na leitura (`GET /mensais`, `GET /mensais/{id}`,
   `GET /jogos/proximos`), sem duplicar. Editar o mensal muda os jogos futuros ainda agendados; se mudar o dia
   (ou a data do próximo jogo), os jogos futuros fora da regra nova saem e os novos são gerados, com a presença zerada.
   Jogo da semana cancelado não volta e aparece como cancelado em `proximosJogos`. Em `MensalResposta.jogo`, `data`
   é a data do próximo jogo pela regra (serve para o formulário de edição).
2. **Conflito (409):** o avulso de um mensal não pode cruzar o horário (início até o fim) de um jogo agendado do mensal
   no mesmo dia, inclusive semanas ainda não geradas, nem de outro avulso agendado do mesmo mensal.
   Encostar pode (08:30 às 10:30 aceita avulso às 10:30). Cancelado libera o horário.
   Mensagem: "Já existe um jogo deste mensal nesse dia e horário." (no `detail` do Problem Details; 403 e os outros 409
   também trazem a mensagem para a tela em `detail`). A regra vale também ao editar um jogo do mensal. Editar um jogo da
   semana muda só ele, até o mensal ser editado de novo (aí ele segue o mensal).
3. **Presença:** até o início. Lotado, o Vou entra na lista de espera por ordem de resposta, mensalista na frente
   do convidado. Quem sai libera a vaga para o primeiro da espera. Repetir a mesma resposta não muda nada (na espera, não perde
   o lugar); quem sai da espera e volta vai para o fim. Quem está dentro não sai quando um mensalista chega depois.
   Mais vagas ao editar tiram gente da espera; menos vagas não tiram ninguém de dentro. O organizador ajusta a presença
   de qualquer convidado, inclusive depois do início (409 só no jogo cancelado). `confirmados` não conta a espera.
4. **Convite:** código legível (ex.: PDA-7K3Q); o link é `{Front:Url}/convite/{codigo}`. Maiúsculas ou minúsculas valem.
   Quem entra no mensal vira mensalista e convidado dos jogos agendados que ainda não começaram (e dos que forem gerados);
   no avulso solto, convidado. `/jogos/proximos` traz os jogos agendados que ainda não terminaram, de todos os mensais e avulsos
   de quem está logado, por início.
