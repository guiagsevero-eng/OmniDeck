# Origem dos arquivos da tela inicial

Copiado da secao 11 do DETALHES.md do pacote omnideck-home (27/12/2026).

## 11. Origem dos arquivos

Todas as imagens foram desenhadas do zero em código vetorial pelo Claude em 27/12/2026. Os SVG editáveis estão em `imagens/svg`. A tela enviada serviu de referência de posição, forma e cor para a interface. **Nenhum pixel dela foi copiado.** A fênix, o avatar e os cinco banners são criações novas, e os textos das notícias são exemplos.

| Fonte | Uso | Licença |
|---|---|---|
| Saira, instância expandida ExtraBold Italic | títulos dos botões | SIL OFL 1.1 |
| Noto Sans, Regular e SemiBold | demais textos | SIL OFL 1.1 |
| Michroma | só no desenho do logo, já em curvas | SIL OFL 1.1 |

As licenças acompanham as fontes na pasta `fontes`.

# Origem dos arquivos das telas de login e carregamento

Copiado da secao 11 do DETALHES.md do pacote omnideck-carregamento-login (27/12/2026). Arquivos em `Acesso/Sprites`.

## 11. Origem dos arquivos

Todas as imagens foram desenhadas do zero em código vetorial pelo Claude em 27/12/2026. Os SVG editáveis estão em `imagens/svg`. As telas enviadas serviram de referência de posição, forma e cor para a interface e o logo. **Nenhum pixel delas foi copiado.** A fênix, os cenários e o círculo de cartas são criações novas.

| Fonte | Uso | Licença |
|---|---|---|
| Noto Sans, Regular e SemiBold | textos e slogan do logo | SIL OFL 1.1 |
| Michroma | só no desenho do logo, já em curvas | SIL OFL 1.1 |

## Marcas do Google e do Discord

Os dois arquivos provisórios do pacote (`marca_google_espaco.png` e `marca_discord_espaco.png`) foram trocados em 28/12/2026 pelas marcas oficiais, convertidas de SVG para PNG de 88 px, sem mudar forma nem cor.

| Arquivo | Origem | Regras |
|---|---|---|
| `marca_google_espaco.png` | "G" de `signin-assets.zip`, botão claro | https://developers.google.com/identity/branding-guidelines |
| `marca_discord_espaco.png` | símbolo branco da página de marca | https://discord.com/branding |

São marcas registradas de Google LLC e Discord Inc., usadas só para identificar o botão de login de cada serviço.

# Origem das imagens das moedas

Arquivos em `Moedas` (128 px) e `Moedas/Grande` (512 px). Desde a build 88 são os ícones entregues pelo responsável: `OmniCoins_Icons` (moeda padrão) e `MillenniumGold_Icons` (moeda premium, desligada). A autoria e a licença deles não foram informadas.

As imagens anteriores, do pacote omnideck-moedas, saíram do jogo. A fonte Noto Sans (SIL OFL 1.1) está no pacote da home.

## Peças provisórias do contador

A pasta `interface` não veio no zip. Os quatro arquivos de `Moedas/Contador` foram desenhados em 28/12/2026 a partir das medidas do DETALHES.md e das cores da `previa_moedas.png`. Trocar pelos originais, com o mesmo nome, quando chegarem.

# Origem das imagens do editor de deck e dos pacotes

Copiado da secao 13 do DETALHES.md do pacote omnideck-editor-deck (28/12/2026). Arquivos em `Editor` e `Pacotes`.

## 13. Origem

Interface, ícones e cartas de exemplo desenhados do zero em código vetorial pelo Claude em 28/12/2026. Nenhuma imagem do modelo foi copiada. Nomes, textos e artes das cartas de exemplo são inventados. Noto Sans está sob a licença SIL OFL 1.1.

# Origem das essencias

Copiado do DETALHES.md do pacote omnideck-essencias (28/12/2026). Arquivos em `Essencias` (256 px).

## Origem

Ícones desenhados do zero em código vetorial pelo Claude em 28/12/2026. Não usam símbolos, logos nem ícones oficiais. Os nomes das raridades são os usados no jogo de cartas físico.

Fontes da lista: [Yugipedia](https://yugipedia.com/wiki/Rarity), [SNKRDUNK, escala de 2025](https://snkrdunk.com/en/magazine/2025/03/28/yu-gi-oh-tcg-konami-overhauls-rarity-scale/), [Torecamap](https://torecamap.co.jp/column/yugioh-rarity/) e [Misprint](https://www.misprint.com/posts/yugioh-card-rarities-explained).

# Origem das imagens da abertura de pacotes

Copiado da secao 7 do DETALHES.md do pacote omnideck-abertura-pacotes (28/12/2026). Arquivos em `Abertura`.

## 7. Origem

Imagens criadas para o OmniDeck em 28/12/2026, por código, sem cópia de arte de outros jogos. As cartas do protótipo são inventadas e servem só de exemplo. Fonte Noto Sans, licença SIL OFL 1.1.

## Ave removida (2026-12-28)
A ave do carregamento, do login, da home e do pacote Aurora foi retirada por decisão do responsável e não deve voltar.
As telas mostram só o fundo enquanto o papel de parede sorteado carrega. As quatro imagens do pacote Aurora foram
refeitas a partir dos SVG do pacote omnideck-editor-deck, com o símbolo do OmniDeck no lugar da ave (`tools/arte-pacote/sem-ave.mjs`).
Originais em `D:\Games\OmniDeck\backup\fenix-removida`, fora do projeto Unity.

# Origem das imagens do fluxo contra a IA e da corrente

Copiado da secao 9 do DETALHES.md do pacote omnideck-contra-ia (28/12/2026). Arquivos em `Confronto`, `Oponentes` e `Corrente`.

## 9. Origem

Imagens criadas para o OmniDeck em 28/12/2026, por código, sem cópia de arte de cartas ou de outros jogos. Os retratos de robôs desse pacote foram trocados na build 88 pelos 66 personagens: imagens do Yu-Gi-Oh! Fandom, com a origem de cada uma em `docs/oponentes-personagens.md`. A licença delas precisa ser conferida antes de publicar. Não há aves, conforme decisão registrada em `STATUS-GERAL.md`. Os nomes dos decks vêm do `bot.conf`. Fontes Noto Sans e Saira, licença SIL OFL 1.1.

`Corrente/PecasCorrente.asset` e `Confronto/PecasConfronto.asset` só listam essas imagens e as peças do editor de deck.

# Robôs do modo contra a IA

Código em `Assets/Scripts/Windbot` e decks em `Data/Windbot`: projeto WindBot, de IceYGO, versão 9be8d61, licença MIT (`Assets/Scripts/Windbot/LICENSE.txt`).
Os retratos dos oponentes não vêm desse projeto: são as imagens de `Oponentes`, acima.

# Vozes dos personagens

`resources/Sound/Voice`, 1,6 GB: cópia de `D:\Games\MDPro4\Sound\Voice\English`, pedida pelo responsável em 30/12/2026. São áudios do jogo original (Konami). O responsável declara ter autorização; nenhum documento foi visto.

# Origem das embalagens dos boosters

Arquivos em `Data/pack/capas` (01/01/2027), originais em `tools/boosters/embalagens`.

- A embalagem é desenho próprio do OmniDeck, sem logo nem layout oficiais. As figuras são artes das cartas: a pendência de licença continua por causa delas.
- Booster novo: `capas.mjs` pula quem já tem capa, mas um produto novo entra com a capa oficial. Ele precisa de uma embalagem própria.
- Quando `previa-paso` e `previa-27pp` ganharem id definitivo, copiar a imagem para o id novo.
- Depois de rodar `montar.mjs` ou `previas.mjs`, listar os boosters sem arquivo em `tools/boosters/embalagens`.
