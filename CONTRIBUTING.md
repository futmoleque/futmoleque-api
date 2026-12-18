# Como contribuir

Vale para os três repositórios do FutMoleque: `futmoleque-api`, `futmoleque-web` e `futmoleque-app`.

## Regras

- Os repositórios são públicos: nada de senha, chave, token ou `.env` no código.
- Commits só com a conta **everlansouza** e o e-mail noreply dela, configurados em cada clone (nada de `--global`).
- Tarefas nas **Issues** do GitHub, uma por tarefa, com o milestone do marco.

## Depois de clonar

```bash
git config core.hooksPath .githooks
git config pull.rebase true
git config alias.salvar '!sh scripts/salvar.sh'
```

## Fluxo: uma branch e um PR por Issue

1. Branch `tipo/N-descricao-curta`, com N = número da Issue (minúsculo, com hífens, sem acento). Ex.: `feat/12-tela-de-login`.
2. Commits em Conventional Commits: `tipo: descrição` ou `tipo(escopo): descrição`.
   Tipos: `feat`, `fix`, `chore`, `docs`, `refactor`, `test`, `style`, `perf`, `build`, `ci`, `revert`. Quebra de compatibilidade: `feat!: ...`.
3. PR para a `main` com título no mesmo padrão e `Closes #N` na descrição.
4. O check **Validar PR** confere branch, título e Issue. O merge é só por **Squash and merge**: o título do PR vira o commit na main.

Ajuste rápido direto na main (só o admin): `git salvar "fix: corrige texto do README"`. Ele confere a conta, o hook e segredos, commita, junta com o GitHub e envia. O aviso `Bypassed rule violations` é normal.

## O que é conferido

| Onde | O quê |
|---|---|
| Hook `commit-msg` | A mensagem de cada commit |
| Check **Validar PR** | Branch, título e `Closes #N` |
| Job **Validar commits** | A mensagem de cada commit que chega na main |
| Regra `main-basico` | Ninguém apaga a main nem faz force push; histórico linear |
| Regra `main-pr` | PR com 1 aprovação e o check **Validar PR**; o admin pode passar direto |

## Nomes no banco

Tudo em português, minúsculo e snake_case, aplicado em `Infra/Banco/NomesDoBanco.cs` e conferido por `NomesDoBancoTestes`:

- Tabela: o nome da entidade no singular, sem prefixo (`usuario`, `usuario_login`), definido no `ToTable`.
- Coluna: o nome da propriedade (`DataNascimento` vira `data_nascimento`). As do Identity, em inglês, são traduzidas lá (`EmailConfirmed` vira `email_confirmado`).
- Chaves e índices: `pk_tabela`, `fk_tabela_coluna`, `ix_tabela_coluna`.
