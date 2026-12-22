# Contrato da API da partida (admins, súmula, avaliação e ranking)

Fonte da verdade: [`contrato/openapi.json`](../contrato/openapi.json), gerado a partir de
`src/FutMoleque.Api/Funcionalidades/Jogos` (Issue #55). Regras no plano da partida (`docs/plano-partida.md` da pasta do projeto).
Implementação: #56 (administradores, busca, adicionar e remover jogador), #57 (súmula e encerrar partida) e
#58 (avaliação, ranking e resultado). A busca, os administradores e adicionar e remover jogador (#56), a súmula e
encerrar partida (#57) já funcionam; as rotas da avaliação, do ranking e do resultado validam o corpo e respondem 501
até a #58.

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
| `DELETE /jogos/{id}/jogadores/{usuarioId}` | | admin | 204 · 403 · 404 · 409 organizador, cancelado ou já terminou |
| `GET /jogos/{id}/estatisticas` | | do jogo | 200 súmula `[EstatisticaDoJogador]` |
| `PUT /jogos/{id}/estatisticas/{usuarioId}` | `{ gols, assistencias, defesas, desarmes }` | admin | 200 súmula · 400 · 403 · 404 · 409 |
| `POST /jogos/{id}/encerrar` | | admin | 200 jogo · 403 · 404 · 409 não está em andamento |
| `GET /jogos/{id}/avaliacao` | | do jogo | 200 `AvaliacaoResposta` |
| `PUT /jogos/{id}/avaliacao` | `{ estatisticas, notas }` | participante | 200 `AvaliacaoResposta` · 400 · 403 não participou · 404 · 409 fora da fase aberta |
| `POST /jogos/{id}/avaliacao/encerrar` | | admin | 200 `AvaliacaoResposta` · 403 · 404 · 409 não está aberta |
| `POST /jogos/{id}/ranking/publicar` | | admin | 200 `ResultadoResposta` · 403 · 404 · 409 antes do fim ou já publicado |
| `GET /jogos/{id}/resultado` | | do jogo | 200 `ResultadoResposta` · 404 · 409 ainda não publicado |

## Rotas que mudam

- "Só o organizador" passa a "só admin": editar mensal e jogo, cancelar, gerar convite, criar avulso do mensal,
  ajustar presença (`PUT /jogos/{id}/jogadores/{usuarioId}/presenca`, agora até o **fim** do jogo).
- `GET /mensais/{id}/membros`: organizador, administradores e depois os mensalistas.
- `GET /jogos/proximos`: além das agendadas e em andamento, os jogos que eu joguei com a avaliação **aberta**
  (para o cartão "Avalie até ...").

## Campos novos nas respostas

- **Mensal:** `souAdministrador`; `meuPapel` e `membros[].papel` ganham `administrador`; `codigoConvite` vai para todo admin.
- **Jogo:** `souAdministrador`, `encerradoEm` (quando um admin encerrou a partida; nulo se não), `avaliacao`
  (`{ fase, terminaEm, publicadaEm }`) e, em `jogadores[]`, `administrador` (o organizador também é). `codigoConvite`
  vai para os admins do avulso solto. `fim` passa a ser `encerradoEm` quando a partida foi encerrada antes da hora.
- **JogoResumo:** `avaliacao` (`{ fase, terminaEm, publicadaEm }`) e `jaAvaliei`.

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
- **Remover:** do jogo, até o fim (a espera anda); do mensal, sai dos jogos que ainda não começaram e deixa de ver o
  mensal. O organizador não sai (409). Quem é tirado de um jogo fica marcado como removido nesse jogo
  (`jogo_jogador.removido_em`): some das listas e contagens, não vê o jogo em `/jogos/proximos` nem no mensal (próximo
  jogo e últimas partidas) e recebe 404 em todas as rotas do jogo e no convite do avulso, mesmo sendo do mensal (segue
  vendo os outros jogos). Nada o convida de novo sozinho (Vou, convite, entrar no mensal, editar o mensal, geração); só
  volta se um admin o adicionar, com a regra de Adicionar.
- **Ajustar presença** (`PUT /jogos/{id}/jogadores/{usuarioId}/presenca`): admin, até o fim do jogo; com o jogo rolando,
  o Vou confirma sem limite de vagas. 409 no jogo cancelado ou que já terminou.
- **Estatísticas** (`gols`, `assistencias`, `defesas`, `desarmes`): inteiros de 0 a 30. Admin lança do início do jogo até a
  publicação; o participante manda as próprias na avaliação. Vale a última gravação. A súmula traz os confirmados
  (`usuarioId`, `nome`, `posicao`, as quatro estatísticas, 0 sem lançamento, e `avaliou`), e todos do jogo a veem.
  A súmula vem por nome (de exibição) e mostra quem está confirmado agora: quem sai da lista some dela (o lançamento
  fica guardado e volta se ele voltar). 409: antes do início, jogo cancelado ou ranking publicado (#58). 400 em
  `UsuarioId`: jogador que não está confirmado (ou nem é do jogo). Lançar devolve a súmula inteira.
- **Encerrar partida:** só em andamento (409 agendado, finalizado, cancelado ou já encerrado). Grava `encerradoEm`; o fim
  passa a ser esse momento: `situacao` finalizado, lista congelada (adicionar, remover e ajustar presença: 409), `fim`
  = `encerradoEm` nas respostas, avaliação aberta até `encerradoEm` + 24 h. O jogo sai das próximas peladas e do próximo
  jogo do mensal e entra nas últimas partidas. `dados.duracaoMinutos` segue com a duração marcada.

### Avaliação (`GET`, `PUT /jogos/{id}/avaliacao`)

- **Fases** (`avaliacao.fase`), pelo relógio: `aguardando` (antes do fim), `aberta` (do fim até `terminaEm` = fim + 24 h),
  `encerrada` (um admin fechou antes das 24 h e o ranking ainda não saiu) e `publicada` (um admin publicou, ou passaram
  as 24 h). `publicadaEm`: o momento da publicação (fim + 24 h quando saiu sozinho).
- **Participante** = confirmado (fora da espera) no fim do jogo.
- Corpo: `{ "estatisticas": { "gols": 2, "assistencias": 1, "defesas": 0, "desarmes": 3 }, "notas": [ { "usuarioId": "...", "estrelas": 4 } ] }`.
  Estrelas de 1 a 5 (a nota vale estrelas x 2, de 2 a 10). Só para outros participantes, sem repetir nem dar nota a si
  mesmo (400 em `Notas[i].UsuarioId`). Pode reenviar até fechar: cada nota mandada substitui a anterior para o mesmo
  jogador; as que não vierem ficam como estavam. **Avaliou** = deu nota a todos os outros participantes.
- Resposta: `fase`, `terminaEm`, `publicadaEm`, `souParticipante`, `jaAvaliei`, `minhasEstatisticas` (valores atuais,
  só para participante), `minhasNotas` (`[{ usuarioId, estrelas }]`, **só as que eu dei**), `participantes`
  (`[{ usuarioId, nome, posicao, avaliou, souEu }]`), `avaliacoes` (quantos avaliaram) e `quemNaoAvaliou` (nomes).
- **Sigilo:** nenhuma rota devolve nota dada por outro, nem para admin. A média só aparece no resultado, depois de publicado.

### Ranking e resultado (`POST .../ranking/publicar`, `GET .../resultado`)

- Publicar: um admin, a qualquer momento depois do fim (fecha a avaliação), ou sozinho 24 h depois do fim.
  Publicado, estatísticas e notas travam (409).
- **Nota da partida** = média das notas recebidas (estrelas x 2), com uma casa (9,0). Sem notas: sem nota.
- `rankings`: `nota` (só quem recebeu nota), `gols`, `assistencias`, `defesas`, `desarmes` (todos os participantes),
  cada linha `{ posicao, usuarioId, nome, posicaoEmCampo, valor }`, `posicao` de 1 em diante. Empate: maior nota
  (sem nota fica atrás), depois nome.
- `destaques` (`{ usuarioId, nome, valor }` ou nulo): `melhorDaPartida` (maior nota), `artilheiro` (gols), `garcom`
  (assistências), `paredao` (defesas), `xerife` (desarmes) e `bolaBucha` (menor nota, só com 3 ou mais participantes
  com nota, e nunca o melhor da partida). Estatística zerada não tem destaque. Empate: o mesmo critério dos rankings.
- `meuResultado` (`{ nota, estatisticas }`, só para participante), `avaliacoes`, `participantes`, `naoForam` (quantos
  responderam "não vou") e `quemNaoAvaliou` (nomes). `publicadaEm`.
