# Contrato da API da partida (admins, súmula, avaliação e ranking)

Fonte da verdade: [`contrato/openapi.json`](../contrato/openapi.json), gerado a partir de
`src/FutMoleque.Api/Funcionalidades/Jogos` (Issue #55). Regras no plano da partida (`docs/plano-partida.md` da pasta do projeto).
Implementação: #56 (administradores, busca, adicionar e remover jogador), #57 (súmula e encerrar partida) e
#58 (avaliação, ranking e resultado). Fluxo dos vídeos: #69 (convidados, foto e dados novos nas respostas) e #70 (experiência,
avaliações do organizador, "Não fui" e ranking do ano), #71 (jogador sem conta) #72 (separar times) e #77 (ranking do mês e carta base). Regras de 22/12/2026: #79 (contrato), #80 (lançamento e votação), #81 (meia
estrela) e #82 (carta do início).

Todas as rotas pedem o JWT. **Admin** = organizador ou administrador. No mensal os admins valem para o mensal e todos os
jogos dele (inclusive os avulsos do mensal); no avulso solto, para o avulso. Quem não é do mensal ou do jogo recebe 404.
Erros seguem o Problem Details; validação traz `errors` por campo.

## Rotas novas

| Rota | Corpo | Quem | Respostas |
|---|---|---|---|
| `GET /jogadores?busca=` | | logado | 200 `[{ usuarioId, nome, nomeCompleto, posicao }]` |
| `PUT /mensais/{id}/administradores` | `{ usuarioIds }` | admin | 200 `[MembroDoMensal]` · 400 não é mensalista · 403 · 404 |
| `POST /mensais/{id}/membros` | `{ usuarioId }` | admin | 200 `[MembroDoMensal]` · 400 jogador não existe ou sem cadastro completo · 403 · 404 |
| `DELETE /mensais/{id}/membros/{usuarioId}` | | admin | 204 · 403 · 404 · 409 organizador |
| `PUT /jogos/{id}/administradores` | `{ usuarioIds }` | admin do avulso solto | 200 jogo · 400 não é do avulso · 403 · 404 · 409 jogo de mensal |
| `POST /jogos/{id}/jogadores` | `{ usuarioId }` | admin | 200 jogo · 400 · 403 · 404 · 409 cancelado ou já terminou |
| `POST /jogos/{id}/convidados` | `{ usuarioIds: [1 a 20] }` | admin | 200 jogo · 400 `UsuarioIds` · 403 · 404 · 409 o jogo começou ou foi cancelado |
| `POST /jogos/{id}/sem-conta` | `{ nome, posicao }` | admin | 200 jogo · 400 `Nome`, `Posicao` · 403 · 404 · 409 já está no jogo, cancelado ou já terminou |
| `GET /jogos/{id}/sem-conta` | | admin | 200 `[{ usuarioId, nome, posicao }]` · 403 · 404 |
| `POST /jogos/{id}/times/sortear` | `{ quantidade: 2 a 6 }` | admin | 200 `{ times: [{ numero, jogadores: [usuarioId] }] }`, sem gravar · 400 `Quantidade` · 403 · 404 · 409 cancelado ou já terminou |
| `PUT /jogos/{id}/times` | `{ times: [{ jogadores: [usuarioId] }] }` | admin | 200 jogo · 400 `Times`, `Times[i].Jogadores` · 403 · 404 · 409 cancelado ou já terminou |
| `GET /jogadores/{usuarioId}/foto` | | quem divide jogo ou mensal com ele (ou ele mesmo) | 200 bytes · 404 |
| `DELETE /jogos/{id}/jogadores/{usuarioId}` | | admin | 204 · 403 · 404 · 409 organizador, cancelado ou já terminou |
| `GET /jogos/{id}/estatisticas` | | do jogo | 200 súmula `[EstatisticaDoJogador]` |
| `PUT /jogos/{id}/estatisticas/{usuarioId}` | `{ gols, assistencias, defesas, desarmes }` | admin | 200 súmula · 400 · 403 · 404 · 409 |
| `POST /jogos/{id}/estatisticas/finalizar` | | admin | 200 `AvaliacaoResposta`, com a votação aberta · 403 · 404 · 409 fora do lançamento |
| `POST /jogos/{id}/encerrar` | | admin | 200 jogo · 403 · 404 · 409 não está em andamento |
| `GET /jogos/{id}/avaliacao` | | do jogo | 200 `AvaliacaoResposta` |
| `POST /jogos/{id}/avaliacao/nao-fui` | | participante | 200 `AvaliacaoResposta` · 403 não é participante · 404 · 409 fora da fase aberta |
| `GET /jogos/{id}/organizador/avaliacoes` | | do jogo | 200 `{ nome, positivas, negativas, comentarios: [{ positiva, comentario, jogo, data }] }` · 404 |
| `GET /mensais/{id}/ranking?ano=2026&mes=11` | | do mensal | 200 `{ ano, mes, partidas, rankings }` · 400 ano fora de 2000 a 2100 ou mês fora de 1 a 12 · 404 · 409 o mês não terminou |
| `PUT /jogos/{id}/avaliacao` | `{ estatisticas, notas, experiencia? }` | participante | 200 `AvaliacaoResposta` · 400 · 403 não participou · 404 · 409 fora da fase aberta |
| `POST /jogos/{id}/avaliacao/encerrar` | | admin | 200 `AvaliacaoResposta` · 403 · 404 · 409 não está aberta |
| `POST /jogos/{id}/ranking/publicar` | | admin | 200 `ResultadoResposta` · 403 · 404 · 409 antes do fim ou já publicado |
| `GET /jogos/minha-carta` | | logado | 200 `CartaDoInicio` |
| `GET /jogos/meus-totais` | `?mensalId=` (opcional) | logado | 200 `TotaisDoJogador` |
| `GET /jogos/anteriores` | `?soAvulsos=true&pagina=1` (opcionais) | logado | 200 `{ jogos, temMais }` · 400 página menor que 1 |
| `GET /jogos/{id}/resultado` | | do jogo | 200 `ResultadoResposta` · 404 · 409 ainda não publicado |

## Rotas que mudam

- "Só o organizador" passa a "só admin": editar mensal e jogo, cancelar, gerar convite, criar avulso do mensal,
  ajustar presença (`PUT /jogos/{id}/jogadores/{usuarioId}/presenca`, agora até o **fim** do jogo).
- `GET /mensais/{id}/membros`: organizador, administradores e depois os mensalistas.
- `GET /jogos/proximos`: além das agendadas e em andamento, os jogos que eu joguei ou administro em `lancamento` ou em avaliação, **aberta** ou
  **encerrada** sem o ranking publicado (Issue #69), e, por último, os que eu joguei com o ranking **publicado** há menos de 24 h (para o
  cartão "Ver resultados").

## Campos novos nas respostas

- **Mensal:** `souAdministrador`; `meuPapel` e `membros[].papel` ganham `administrador`; `codigoConvite` vai para todo admin.
- **Jogo:** `souAdministrador`, `encerradoEm` (quando um admin encerrou a partida; nulo se não), `avaliacao`
  (`{ fase, votacaoAbreEm, terminaEm, publicadaEm }`) e, em `jogadores[]`, `administrador` (o organizador também é). `codigoConvite`
  vai para os admins do avulso solto. `fim` passa a ser `encerradoEm` quando a partida foi encerrada antes da hora.
- **JogoResumo:** `avaliacao` (`{ fase, votacaoAbreEm, terminaEm, publicadaEm }`), `jaAvaliei`, `souAdministrador` e `souParticipante`
  (confirmado, fora da espera; vale também antes do jogo).
- **Jogo (Issue #69):** `organizador` (`{ id, nome, avaliacoes }`; no jogo de mensal, o do mensal; `avaliacoes` = quantas ele tem dos
  jogos publicados) e `precoMensal` (só no jogo de mensal).
- **Respostas com jogador (Issue #69):** `nomeCompleto` e `fotoAtualizadaEm` (nulo sem foto) em `JogadorNoJogo`, `MembroDoMensal`,
  `ParticipanteDaAvaliacao`, `EstatisticaDoJogador`, `LinhaDoRanking` e `Destaque` (este também `posicaoEmCampo`). A busca não traz foto.
- **Sem conta (Issue #71):** `semConta` em `JogadorNoJogo`, `ParticipanteDaAvaliacao`, `EstatisticaDoJogador`, `LinhaDoRanking` e `Destaque`;
  `avaliadores` (participantes com conta) em `AvaliacaoResposta` e `ResultadoResposta`: o total de "2 de 5 avaliaram".
- **Times (Issue #72):** `time` (1 a 6, nulo sem time) em `JogadorNoJogo` e `EstatisticaDoJogador`.
- **Carta base (Issue #77):** `cartaBase` (`bronze`, `prata` ou `ouro`) em `LinhaDoRanking` e `Destaque`, pela mesma regra da `cartinha` do
  perfil (categoria de hoje, não a do dia da partida); nula para quem não tem conta.

## Regras

- **Busca:** apelido ou nome, sem acento e sem diferença de maiúsculas, a partir de 3 letras (menos que isso: lista vazia),
  até 10 resultados, só contas com cadastro completo. `nome` = nome de exibição (apelido, senão o primeiro nome),
  `nomeCompleto`, `posicao` (principal). Nunca o e-mail. O termo pode estar em qualquer parte do apelido ou do nome
  ("ceição" acha "Maria Conceição"); a lista vem por apelido (ou nome, sem apelido). Quem busca também pode aparecer.
- **Administradores:** `usuarioIds` substitui a lista dos escolhidos; o organizador segue admin (mandado ou não) e não sai.
  No mensal, só membros (400 em `UsuarioIds`); quem sai da lista volta a mensalista. No avulso solto, só jogadores do
  avulso (400 em `UsuarioIds`). Admin pode escolher e tirar outros admins (e a si mesmo). No jogo, o administrador do
  mensal tem `origem` mensalista (na espera, fica na frente do convidado como os outros mensalistas).
- **Adicionar:** jogador que não existe ou sem cadastro completo: 400 em `UsuarioId`. No mensal, vira mensalista e é
  convidado (pendente) dos jogos que ainda não começaram; quem já é do mensal fica como está. No jogo, entra com `origem`
  mensalista se for do mensal, senão convidado; antes do início entra confirmado (lotado: na espera); durante o jogo entra
  confirmado, sem limite de vagas. Já está no jogo: passa a confirmado (na espera, segue na espera antes do início).
  Depois do fim a lista congela (409).
- **Convidar vários** (`POST /jogos/{id}/convidados`, Issue #69): só antes do início; entram pendentes e respondem do lado deles, com
  `origem` do mensal se forem dele, senão convidado. Quem já está no jogo fica como está; quem um admin tirou volta pendente. Id
  repetido conta uma vez. Tudo ou nada: se um não existe ou não completou o cadastro, 400 em `UsuarioIds` e ninguém entra. Fecha o
  pedido pendente de quem foi convidado para o avulso.
- **Foto** (`GET /jogadores/{usuarioId}/foto`, Issue #69): os bytes, com `Cache-Control: private, no-cache`, para quem é do mesmo mensal ou vê
  um jogo em que a pessoa está. Estranho, pessoa tirada do jogo e quem não tem foto: 404. `fotoAtualizadaEm` muda a cada foto nova.
- **Sem conta** (`/jogos/{id}/sem-conta`, Issue #71): uma linha de `usuario` só com nome (2 a 40, sem espaço sobrando) e posição, marcada
  `sem_conta`, sem e-mail e sem senha (o banco confere). Não entra por nenhuma rota de conta, não recebe e-mail e não aparece na busca.
  - É do mensal (e dos avulsos dele) ou só do avulso solto onde foi criada. Ali, o mesmo nome, sem diferença de acento e maiúsculas, é a
    mesma pessoa: volta com o mesmo id e a posição mandada agora, e o ranking do ano soma. Em outra pelada é outra pessoa.
  - Entra como convidado que disse Vou, com a regra de Adicionar. Já está no jogo com esse nome (mesmo com Não vou): 409. Tirada do
    jogo, volta por esta rota. Presença, estatísticas e remover usam as rotas de sempre. Nome igual ao de quem tem conta pode.
  - `GET`: quem está em outro jogo do mensal (sem ter sido tirado) e não neste, por nome; no avulso solto, vazia.
  - Recebe notas e entra em rankings e destaques, mas não avalia: não vem em `quemNaoAvaliou` nem conta em `avaliadores`. Avaliou quem deu nota
    a todos os outros, inclusive a ela. `nome` e `nomeCompleto` trazem o nome inteiro. Não pode ser admin nem mensalista (400).
- **Times** (Issue #72): só admin, até o fim do jogo; todos do jogo veem o `time` de cada um.
  - **Sortear** não grava. Espalha os goleiros, depois as outras posições, com diferença de no máximo 1 jogador entre os times, e equilibra
    pela média das estrelas das partidas já publicadas, sem as estatísticas nem a punição (de qualquer pelada; sem nota, a média do grupo). Sortear de novo muda os times. A
    média usada não vem em nenhuma resposta. Mais times que confirmados: 400 em `Quantidade`.
  - **Salvar** substitui todos: o 1º da lista é o time 1 e confirmado fora da lista fica sem time; lista vazia desfaz. Só confirmado,
    cada um num time só (400 em `Times[i].Jogadores`, e nada é gravado).
  - Quem sai de Dentro (Não vou, tirado do jogo, "Não fui") perde o time e, se voltar, volta sem time, como quem entra depois.
- **Remover:** do jogo, até o fim (a espera anda); do mensal, sai dos jogos que ainda não começaram e deixa de ver o
  mensal. O organizador não sai (409). Quem é tirado de um jogo fica marcado como removido nesse jogo
  (`jogo_jogador.removido_em`): some das listas e contagens, não vê o jogo em `/jogos/proximos` nem no mensal (próximo
  jogo e últimas partidas) e recebe 404 em todas as rotas do jogo e no convite do avulso, mesmo sendo do mensal (segue
  vendo os outros jogos). Nada o convida de novo sozinho (Vou, convite, entrar no mensal, editar o mensal, geração); só
  volta se um admin o adicionar, com a regra de Adicionar.
- **Ajustar presença** (`PUT /jogos/{id}/jogadores/{usuarioId}/presenca`): admin, até o fim do jogo; com o jogo rolando,
  o Vou confirma sem limite de vagas. 409 no jogo cancelado ou que já terminou.
- **Estatísticas** (`gols`, `assistencias`, `defesas`, `desarmes`): inteiros de 0 a 30. Admin lança para qualquer um, do início do jogo até a
  publicação; o jogador, só para si (403 para outro), com o jogo rolando e com a votação aberta (409 no lançamento e depois da votação).
  Quem não tem conta depende do admin. Vale a última gravação. A súmula traz os confirmados
  (`usuarioId`, `nome`, `posicao`, as quatro estatísticas, 0 sem lançamento, e `avaliou`), e todos do jogo a veem.
  A súmula vem por nome (de exibição) e mostra quem está confirmado agora: quem sai da lista some dela (o lançamento
  fica guardado e volta se ele voltar). 409: antes do início, jogo cancelado ou ranking publicado. `avaliou` segue a regra da avaliação. 400 em
  `UsuarioId`: jogador que não está confirmado (ou nem é do jogo). Lançar devolve a súmula inteira.
- **Encerrar partida:** só em andamento (409 agendado, finalizado, cancelado ou já encerrado). Grava `encerradoEm`; o fim
  passa a ser esse momento: `situacao` finalizado, lista congelada (adicionar, remover e ajustar presença: 409), `fim`
  = `encerradoEm` nas respostas, lançamento das estatísticas até um admin finalizar ou `encerradoEm` + 1 h 30 min. O jogo sai das próximas peladas (volta como
  cartão da avaliação para quem jogou, enquanto ela estiver aberta) e do próximo
  jogo do mensal e entra nas últimas partidas. `dados.duracaoMinutos` segue com a duração marcada.

### Avaliação (`GET`, `PUT /jogos/{id}/avaliacao`, `POST .../avaliacao/encerrar`)

- **Fases** (`avaliacao.fase`), pelo relógio, sem tarefa agendada (regra única em `Jogo.FaseDaAvaliacaoEm`): `aguardando`
  (antes do fim efetivo; o jogo cancelado fica sempre aqui), `lancamento` (do fim até um admin finalizar as estatísticas, no máximo
  1 h 30 min), `aberta` (a votação, até `terminaEm` = `votacaoAbreEm` + 24 h), `encerrada` (um admin finalizou a votação e o ranking
  ainda não saiu) e `publicada` (um admin publicou, ou passaram as 24 h da votação). `votacaoAbreEm`: quando um admin finalizou as
  estatísticas, senão o fim efetivo + 1 h 30 min (nulo antes do fim). `terminaEm` é nulo antes da votação; `publicadaEm`: o momento da
  publicação (`terminaEm` quando saiu sozinho), nulo antes. Jogo que terminou antes desta regra (Issue #80): a votação abriu no fim dele.
- **Finalizar estatísticas** (`POST .../estatisticas/finalizar`, Issue #80): só admin (403), só no `lancamento` (409). A votação abre agora. Fim efetivo = `encerradoEm` quando a partida foi encerrada, senão o fim marcado. Horários no fuso do jogo.
- **Participante** = confirmado (fora da espera) e não removido. Depois do fim a lista já está congelada.
- `GET`: qualquer jogador do jogo (404 para quem não é). Quem não é participante recebe `souParticipante` false,
  `minhasEstatisticas` nulo e `minhasNotas` vazio.
- `PUT` corpo: `{ "estatisticas": { "gols": 2, "assistencias": 1, "defesas": 0, "desarmes": 3 }, "notas": [ { "usuarioId": "...", "estrelas": 4 } ] }`.
  Ordem das checagens: 404 (não é do jogo), 403 (não é participante, em qualquer fase), 409 (fora da fase `aberta`),
  400. Estrelas de 0,5 a 5, de meia em meia (400 em `Notas[i].Estrelas`; cada uma vale 2 pontos da nota). Só para outros
  participantes, sem repetir nem dar nota a si mesmo (400 em `Notas[i].UsuarioId`, um erro por nota errada; nada é
  gravado). `notas` pode vir vazio. Pode reenviar até fechar: cada nota mandada substitui a anterior para o mesmo
  jogador (e o momento dela); as que não vierem ficam como estavam. As estatísticas vão para a mesma tabela da súmula:
  vale a última gravação, do participante ou de um admin.
- **Avaliou** = mandou a avaliação **e** deu nota a todos os outros participantes (com um participante só, basta mandar).
  Vale em `participantes[].avaliou`, `jaAvaliei`, `avaliacoes`, `quemNaoAvaliou`, na súmula (`avaliou`), em
  `/jogos/proximos` e nas últimas partidas do mensal (`jaAvaliei`).
- Resposta: `fase`, `terminaEm`, `publicadaEm`, `souParticipante`, `jaAvaliei`, `minhasEstatisticas` (valores atuais,
  só para participante; 0 sem lançamento), `minhasNotas` (`[{ usuarioId, estrelas }]`, **só as que eu dei**, na ordem em
  que foram dadas), `participantes` (`[{ usuarioId, nome, posicao, avaliou, souEu }]`, por nome de exibição),
  `avaliacoes` (quantos avaliaram) e `quemNaoAvaliou` (nomes de exibição, por nome).
- **Experiência** (Issue #70): `experiencia` opcional no `PUT`, `{ positiva, comentario? }` (comentário até 280; em branco vira nulo). Sem ela,
  a gravada fica; mandada de novo, substitui a anterior inteira. O organizador do jogo (no de mensal, o do mensal) não avalia a
  si mesmo: 400 em `Experiencia`. A resposta traz `minhaExperiencia` (nula sem ela), só a de quem pede.
- **Avaliações do organizador** (`GET /jogos/{id}/organizador/avaliacoes`, Issue #70): de todos os jogos com ranking publicado que a
  pessoa organizou. `comentarios`: só as experiências com texto, do jogo mais novo para o mais antigo, até 50, com o nome do jogo e o dia
  dele (`data`, `aaaa-mm-dd`), **sem o nome de quem escreveu**.
- **Não fui** (`POST /jogos/{id}/avaliacao/nao-fui`, Issue #70): só participante, na fase `aberta`. A presença vira `naoVou` (conta em
  `naoForam`) e são apagadas as notas que dei e recebi, as minhas estatísticas e a minha experiência. A espera não anda (o jogo
  acabou) e não há volta pelo app. Quem mandar nota para mim depois recebe 400 em `Notas[i].UsuarioId`: recarregue a lista.
- **Encerrar avaliação** (finalizar a votação): só admin (403), só na fase `aberta` (409 antes dela, cancelado, já encerrada ou publicada)
  e só depois que todos os participantes com conta avaliaram (409); `podeEncerrar` diz ao admin quando dá.
  Grava `avaliacaoEncerradaEm`; ninguém mais manda notas, os admins seguem lançando estatísticas até a publicação.
  Devolve a `AvaliacaoResposta` de quem encerrou.
- `/jogos/proximos` traz também:
  - o jogo que eu joguei (participante: confirmado, fora da espera e não removido) ou administro, mesmo sem ter jogado, com a
    avaliação `aberta` (com `jaAvaliei`) ou `encerrada` por um admin e ainda não publicada. Jogo sem nenhum confirmado não aparece;
  - o que eu joguei, com a avaliação `publicada` há menos de 24 h (cartão "Ver resultados"). Conta de `avaliacao.publicadaEm`: a hora
    em que um admin publicou ou, se saiu sozinho, o `terminaEm` da votação.

  Ordem: primeiro as agendadas, em andamento e em avaliação, por início; depois as publicadas, por início.
  O formato da resposta não muda (`JogoResumo`).
- **Sigilo:** nenhuma rota devolve nota dada por outro, nem para admin. As notas dos outros só são lidas sem as estrelas
  (quem deu nota a quem, para saber quem avaliou) ou somadas por jogador (soma e quantidade) para o resultado. A média só
  aparece no resultado, depois de publicado.

### Ranking e resultado (`POST .../ranking/publicar`, `GET .../resultado`)

- Publicar: só admin (403), na fase `encerrada` ou na `aberta` com todos votando (409 antes disso, no jogo cancelado ou já publicado,
  inclusive quando saiu sozinho). Grava `rankingPublicadoEm` (fecha a avaliação) e devolve o resultado. Sem admin, sai sozinho
  24 h depois do início da votação. Publicado, estatísticas (`PUT .../estatisticas`) e avaliação (`PUT .../avaliacao`) dão 409.
- `GET .../resultado`: qualquer jogador do jogo (404 para quem não é); 409 enquanto não foi publicado.
- **Nota da partida** (Issue #93), de 1 a 10, com uma casa. As respostas trazem só a nota final: nunca o bônus, os pesos, a média das estrelas nem a punição.
  - `pontos = gols x 1,3 + defesas x 1,0 + assistencias x 0,75 + desarmes x 0,75` e `bonus = pontos / (pontos + 3)`, sempre menor que 1.
  - `nota = min(10, média das estrelas x 2 + bonus)`; menos 1,75 para quem tem conta e não votou (votou = mandou a avaliação e deu nota a todos
    os outros); no mínimo 1. O arredondamento é só no fim (meio para cima: 8,25 vira 8,3).
  - Contam todas as estrelas recebidas de participantes, mesmo de quem não terminou de avaliar. Sem estrelas: sem nota (nula), mesmo com estatísticas.
  - Vale para os jogos com `jogo.nota_com_estatisticas`. Os que terminaram antes da regra (a migração marcou falso) ficam só com as estrelas x 2.
- `rankings`: `nota` (só quem recebeu nota), `gols`, `assistencias`, `defesas`, `desarmes` (todos os participantes,
  inclusive com 0), cada linha `{ posicao, usuarioId, nome, posicaoEmCampo, valor }`. `posicao` vai de 1 em diante sem
  repetir (o empate é desfeito pelo critério). Empate: maior nota (sem nota fica atrás), depois o maior
  valor da nota sem o teto, o piso e o arredondamento (já com a punição) e, por fim, o nome de exibição. No mês e no ano, da nota vai direto ao nome.
- **Ranking do ano** (`GET /mensais/{id}/ranking?ano=`, Issue #70): os jogos do mensal (da semana e extras) com ranking publicado e início
  no ano, no fuso do mensal (padrão: o ano atual). `nota` = média das notas das partidas em que a pessoa recebeu nota, com uma
  casa; gols, assistências, defesas e desarmes somam. Mesmos campos e desempate do resultado. Entra quem jogou, mesmo que já
  tenha saído do mensal ou só tenha sido convidado. `partidas`: quantos jogos contaram (sem nenhum confirmado, não conta).
- **Ranking do mês** (`mes=`, Issue #77): a mesma conta só com os jogos que começaram no mês, no fuso do mensal. Só abre quando o mês
  termina (à 0h do dia 1º seguinte); antes, 409 sem nenhum dado. Jogo do último dia cujo ranking ainda não saiu entra quando sair (no máximo
  25 h 30 min depois do fim dele). Sem `ano`, vale o atual. No ranking do ano, `mes` vem nulo.
- `destaques` (`{ usuarioId, nome, valor, nomeCompleto, posicaoEmCampo, fotoAtualizadaEm }` ou nulo): `melhorDaPartida` (1º da nota), `artilheiro` (gols), `garcom`
  (assistências), `paredao` (defesas), `xerife` (desarmes) e `bolaBucha` (último da nota, só com 3 ou mais participantes
  com nota, e nunca o melhor da partida). Estatística zerada não tem destaque. Empate: o mesmo critério dos rankings.
- **Carta do início** (`GET /jogos/minha-carta`, Issue #82): `{ tipo, premios, nota, estatisticas, valeAte }`.
  - **Vale** de quando o ranking sai até 7 dias depois ou até começar o próximo jogo em que a pessoa está confirmada (não cancelado e que
    começa depois de o ranking sair), o que vier primeiro: `valeAte`. No instante `valeAte` já é a base.
  - `inform`: um ou mais destaques na mesma partida (`melhorDaPartida`, `artilheiro`, `garcom`, `paredao`, `xerife`), todos em `premios`.
    `bolaBucha`: só ela em `premios`, mesmo que a pessoa tenha outro destaque. Mais de uma partida valendo: a que saiu por último.
  - `mes`: 1º da nota no ranking do mês passado de um mensal, com o mês terminado e todos os jogos dele com ranking; vale a contar daí. Vem antes
    das cartas da partida; `premios` traz `melhorDoMes` e, depois, os da inform que ainda vale (a Bola Bucha não entra). Com mais de um
    prêmio, `valeAte` é quando o primeiro deles acaba e a carta muda. Melhor em dois mensais: um `melhorDoMes` de cada.
  - `premios`: `[{ premio, origem, valor }]`, com `origem` = nome do jogo ou do mensal. `nota` e `estatisticas`: da partida ou do mês.
    `base`: `premios` vazio e o resto nulo.
- **Totais do jogador** (`GET /jogos/meus-totais`): `{ partidas, estatisticas }` de quem está logado nos jogos já **terminados** em que
  estava confirmado (fora cancelados), sem esperar o ranking. Com `mensalId`, só os daquele mensal, com os avulsos dele.
- **Jogos anteriores** (`GET /jogos/anteriores`): os mesmos jogos dos totais, do mais recente ao mais antigo, 20 por página, sem prazo para
  sumir. Cada item: `{ jogo, minhasEstatisticas, minhaNota }`, com `jogo` = `JogoResumo`; `minhaNota` só depois do ranking (nula sem
  notas). Com `soAvulsos`, sem os jogos fixos dos mensais. Quem só administrou, sem jogar, não os vê aqui.
- `meuResultado` (`{ nota, estatisticas }`, só para participante; nulo para os outros), `avaliacoes`, `participantes`,
  `naoForam` (jogadores do jogo que responderam "não vou"; removidos não contam) e `quemNaoAvaliou` (nomes, por nome).
  `publicadaEm`.
