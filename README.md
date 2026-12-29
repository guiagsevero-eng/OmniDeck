# OmniDeck

Jogo de cartas para Windows em português, feito em Unity a partir do [MDPro3](https://github.com/SethPDA/MDPro3) (original: [sherry_chaos/MDPro3](https://code.moenext.com/sherry_chaos/MDPro3)).

## Instalar

Baixe o [OmniDeck-Setup.exe](https://github.com/guilhermesevero-ai/OmniDeck/releases/download/jogo/OmniDeck-Setup.exe) e abra. Ele baixa cerca de 7 GB, ocupa 8,3 GB no disco, continua de onde parou se a internet cair e atualiza o jogo sozinho ao abrir pelo atalho.

O programa não tem assinatura digital: o Windows pode mostrar o aviso "O Windows protegeu o seu computador".

## O que mudou em relação ao MDPro3

Tela inicial, conta e perfil, coleção de cartas, loja e missões, editor de decks, confronto contra a IA, anúncios e corrente no duelo, cartas e textos em português, instalador e atualizador. O código novo está em `Assets/OmniDeck`; as demais alterações estão nos arquivos do próprio MDPro3.

## Compilar

- Unity 6000.3.31f1. Abra esta pasta como projeto e use `OmniDeck.EditorTools.OmniDeckBuild.BuildWindows`.
- As pastas `StandaloneWindows64`, `Picture`, `Cosmetics`, `Puzzle` e `Expansions` não estão no código, pelo tamanho. Elas vêm na instalação do jogo.
- `Data/contas.json` também fica fora: é a configuração pública de login (Firebase e Discord) e vem na instalação.
- `Ferramentas` guarda o instalador, o publicador e os roteiros de compilação. Os caminhos dentro deles são os do computador de desenvolvimento.
- Para publicar uma versão que os jogos instalados aceitem é preciso a chave privada de publicação, que não está aqui. Para uma versão sua, gere outra com `Publicador chave` e recompile o instalador.

## Licença e créditos

O código segue a [GPL-3.0](LICENSE), como o MDPro3. Os scripts das cartas são do [ygopro-scripts](https://github.com/mycard/ygopro-scripts), os bancos de cartas do [ygopro-database](https://github.com/mycard/ygopro-database) e o adversário é baseado no WindBot. As origens dos outros recursos estão em `Assets/OmniDeck/UI/ASSETS.md`.

Yu-Gi-Oh! é marca de seus respectivos titulares. As cartas, artes e marcas não são cobertas pela GPL-3.0.
