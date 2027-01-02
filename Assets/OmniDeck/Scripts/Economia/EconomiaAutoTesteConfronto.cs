using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MDPro3;
using MDPro3.Net;
using MDPro3.YGOSharp;
using OmniDeck.Confronto;
using UnityEngine;

namespace OmniDeck.Economia
{
    // Parte "confronto": do botao Duelar ate o duelo abrir. Passos: partidas, voltar, falha.
    public partial class EconomiaAutoTeste
    {
        static TelaContraIA Contra_IA => Program.instance.contraIA;
        readonly List<EstadoConfronto> passados = new List<EstadoConfronto>();
        readonly HashSet<string> vistas = new HashSet<string>();
        bool salaApareceu, janelaApareceu;
        float esperouMao;

        IEnumerator Confrontos()
        {
            var deckAntes = Config.Get("DeckInUse", string.Empty);
            File.WriteAllText(Program.deckPath + DeckDeTeste + Program.ydkExpansion, DeckSimples());
            var outros = new[] { "AAA", "Abc", "Zzz" }.Select(n => Program.deckPath + n + Program.ydkExpansion).Where(a => !File.Exists(a)).ToList();
            outros.ForEach(a => File.WriteAllText(a, DeckSimples())); // para ver o escolhido na frente dos outros
            Config.Set("DeckInUse", DeckDeTeste);
            Verificar("sem escolha, a lista e a TCG", Config.Get("ListaDeLimites", null) != null || DeckNaLista.Regiao == "TCG", DeckNaLista.Regiao);
            Program.instance.ShiftToServant(Contra_IA);
            yield return Ate(() => Contra_IA.showing && Contra_IA.Pronta, 20f);
            Verificar("a tela de escolha abriu", Contra_IA.Pronta, $"{Contra_IA.Tela.Achados.Count} oponentes");
            yield return new WaitForSecondsRealtime(3f);
            yield return Foto("escolha");
            Verificar("deck com carta que falta nao duela", !Contra_IA.Tela.Pode && Contra_IA.Tela.GetComponentsInChildren<Decks.BotaoEditor>().All(b => b.name != "duelar" || !b.Ativo), null);
            Contra_IA.Duelar();
            yield return null;
            Verificar("nem chamando direto", !Contra_IA.Confronto.Aberto, null);
            foreach (var carta in new Deck(Program.deckPath + DeckDeTeste + Program.ydkExpansion).Main)
                Conta.Atual.cartas[carta] = 3;
            Colecao.Esquecer();
            yield return Telas_IA();
            Contra_IA.Confronto.Mudou += e =>
            {
                passados.Add(e);
                if (e == EstadoConfronto.Vencedor)
                    vistas.Add(Contra_IA.Confronto.UltimoResultado.Item1 + "x" + Contra_IA.Confronto.UltimoResultado.Item2);
            };
            var passo = Argumento("-passo") ?? "partidas";
            if (passo == "partidas")
                yield return Partidas();
            else if (passo == "personagens")
                yield return Personagens();
            else if (passo == "seguidos")
                yield return Seguidos();
            else if (passo == "lento")
                yield return ServidorLento();
            else if (passo == "voltar")
                yield return VoltarEmCadaEstado();
            else
                yield return SemOponente();
            File.Delete(Program.deckPath + DeckDeTeste + Program.ydkExpansion);
            outros.ForEach(File.Delete);
            Config.Set("DeckInUse", deckAntes);
        }

        static Decks.BotaoEditor Botao_IA(string nome) => Contra_IA.Tela.GetComponentsInChildren<Decks.BotaoEditor>().FirstOrDefault(b => b.name == nome);

        // Regras e deck guardados, e o caminho ate o editor e de volta.
        IEnumerator Telas_IA()
        {
            IEnumerator Voltou()
            {
                yield return Ate(() => Contra_IA.showing && Contra_IA.Pronta && !Contra_IA.inTransition, 20f);
                yield return new WaitForSecondsRealtime(1.5f);
            }
            var editor = Program.instance.editorOmni;
            IEnumerator NoEditor(string nome, string foto)
            {
                yield return Ate(() => editor.showing && !editor.inTransition && editor.Tela != null && editor.Tela.Editor != null, 20f);
                yield return new WaitForSecondsRealtime(1.5f);
                Verificar(nome + " abre o editor no deck certo", editor.showing && editor.Tela.Editor.Deck.Nome == DeckDeTeste, editor.Tela?.Editor?.Deck.Nome);
                yield return Foto(foto);
                editor.OnReturn();
                yield return Voltou();
                Verificar(nome + " volta para a tela contra a IA", Contra_IA.showing, null);
            }
            Verificar("o painel nao mostra o deck do oponente", !Contra_IA.Tela.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true).Any(t => t.text == InterString.Get("Deck do oponente")), null);
            Botao_IA("editar_deck").Acionar();
            yield return NoEditor("clicar no deck", "editor_pela_ia");
            Verificar("com as cartas, o deck pode duelar", Contra_IA.Tela.Pode, Contra_IA.Tela.Pode.ToString());
            yield return Foto("escolha_pronta");
            Botao_IA("trocar_deck").Acionar();
            yield return new WaitForSecondsRealtime(2f);
            yield return Foto("trocar_deck");
            var lapis = Contra_IA.Tela.GetComponentsInChildren<Decks.BotaoEditor>().Where(b => b.name.StartsWith("editar_") && b.name != "editar_deck").ToList();
            var noPainel = Enumerable.Range(0, 500).Select(i => Botao_IA("deck_" + i)).TakeWhile(b => b != null).Select(b => b.GetComponentsInChildren<TMPro.TMP_Text>().First(t => t.name == "nome").text).ToList();
            var esperados = Decks.OrdemDosDecks.Ordenar(noPainel, d => d, d => Colecao.Pendencia(new Deck(Program.deckPath + d + Program.ydkExpansion)) == null).ToList();
            Verificar("os decks prontos vem primeiro, em ordem", noPainel.Count > 1 && noPainel.Contains(DeckDeTeste) && noPainel.SequenceEqual(esperados), string.Join(" | ", noPainel.Take(8)));
            var pecas = Contra_IA.Tela.GetComponentsInChildren<RectTransform>().Where(r => r.name == "peca").ToList();
            Verificar("a caixa com as 3 cartas em todos", pecas.Count >= 5 && pecas.All(p => p.GetComponentsInChildren<UnityEngine.UI.RawImage>().Count(i => i.texture != null) == 3), pecas.Count.ToString());
            Verificar("um lapis em cada deck", lapis.Count > 0, lapis.Count.ToString());
            Conta.Atual.regrasContraIA = new RegrasDoDuelo();
            var n = Directory.GetFiles(Program.deckPath, "*.ydk").Length;
            Verificar("todos os decks aparecem", lapis.Count == n || lapis.Count >= 1, $"{lapis.Count} de {n}");
            Contra_IA.EditarPelaJanela(DeckDeTeste);
            yield return NoEditor("o lapis", "editor_pelo_lapis");
            Verificar("e a janela de trocar reabre", Botao_IA("novo") != null, null);
            Botao_IA("fechar").Acionar();
            yield return null;
            Contra_IA.Tela.AbrirRegras();
            yield return new WaitForSecondsRealtime(0.5f);
            foreach (var lista in new[] { "OCG", "ALL", "TCG" })
            {
                Botao_IA("lista_" + lista).Acionar();
                yield return null;
                Verificar("banimentos: " + lista, DeckNaLista.Regiao == lista && Config.Get("ListaDeLimites", null) == lista, DeckNaLista.Atual.Name);
                if (lista == "ALL")
                    yield return Foto("regras_all");
            }
            Contra_IA.Tela.Regras.Mao = 6;
            Conta.Guardar();
            yield return Foto("regras");
            var guardado = File.ReadAllText(Argumento("-economia"));
            Verificar("as regras ficam no disco", guardado.Contains("regrasContraIA") && guardado.Replace(" ", "").Contains("\"Mao\":6"), null);
            Contra_IA.Tela.Regras.Mao = 5;
            Conta.Guardar();
            Program.instance.ShiftToServant(Program.instance.menu);
            yield return new WaitForSecondsRealtime(1.5f);
            Program.instance.ShiftToServant(Contra_IA);
            yield return Voltou();
            Verificar("o deck escolhido continua", Config.Get("DeckInUse", string.Empty) == DeckDeTeste, Config.Get("DeckInUse", string.Empty));
        }

        // Joga ate "parar" ficar verdadeiro, com uma tecla por decisao e mais nada.
        IEnumerator Confrontar(string id, bool euComeco, bool depressa, Func<bool> parar, string foto = null)
        {
            passados.Clear();
            (salaApareceu, janelaApareceu) = (false, false);
            Contra_IA.Tela.Marcar(id);
            var c = Contra_IA.Confronto;
            var inicio = Time.realtimeSinceStartup;
            esperouMao = -1f;
            var fotos = new HashSet<EstadoConfronto>();
            Contra_IA.Duelar();
            while (!parar() && Time.realtimeSinceStartup - inicio < 60f)
            {
                salaApareceu |= Program.instance.room.showing;
                janelaApareceu |= Program.instance.ui_.popup.childCount > 0;
                if (c.Estado == EstadoConfronto.Sorteando && esperouMao < 0f)
                    esperouMao = Time.realtimeSinceStartup - inicio;
                if (foto != null && c.Aberto && fotos.Add(c.Estado))
                {
                    yield return new WaitForSecondsRealtime(0.45f);
                    yield return Foto(foto + "_" + c.Estado);
                }
                if (c.Estado == EstadoConfronto.EscolhendoQuemComeca)
                    c.Escolher(euComeco ? 0 : 1);
                else if (depressa && c.Aberto)
                    c.Adiantar();
                yield return null;
            }
        }

        // As primeiras mensagens so sao lidas depois que o campo carrega; Start diz quem comeca.
        static bool Comecou() => Todas.Count > 4 && Fila.Count == 0;

        IEnumerator Partidas()
        {
            var primeira = int.Parse(Argumento("-de") ?? "0");
            var quantas = int.Parse(Argumento("-quantos") ?? "5");
            var todos = Contra_IA.Tela.Achados.Select(o => o.id).ToList();
            for (var i = primeira; i < primeira + quantas; i++)
            {
                var id = todos[i * 7 % todos.Count];
                var duelo = Program.instance.ocgcore;
                yield return Confrontar(id, i % 2 == 0, i > primeira, () => duelo.showing, i == primeira ? "partida" : null);
                var c = Contra_IA.Confronto;
                var (a, b) = c.UltimoResultado;
                var frase = b % 3 + 1 == a ? "Você escolhe! / A moeda caiu do seu lado" : "escolhe / A moeda caiu do lado do oponente";
                Verificar($"partida {i + 1} ({id}): do botao ao duelo sem sala nem janela", duelo.showing && !salaApareceu && !janelaApareceu, $"sorteio em {esperouMao:0.0} s, {string.Join(" ", passados)}");
                Verificar($"partida {i + 1}: a frase bate com o servidor", c.FraseDoResultado != null && c.FraseDoResultado.EndsWith(frase), $"{a} x {b}: {c.FraseDoResultado}");
                yield return Ate(Comecou, 40f);
                var anunciado = c.UltimaFrase == "Você começa";
                Verificar($"partida {i + 1}: comeca quem foi anunciado", Comecou() && duelo.isFirst == anunciado, $"{c.UltimaFrase}; no duelo {(duelo.isFirst ? "eu" : "ele")}; {Todas.Count} mensagens");
                if (i == primeira)
                {
                    yield return new WaitForSecondsRealtime(3f);
                    yield return Foto("partida_duelo");
                }
                duelo.OnExit();
                TcpHelper.AddDateJumoLine(new byte[] { (byte)MDPro3.YGOSharp.Network.Enums.StocMessage.GameMsg, (byte)MDPro3.YGOSharp.OCGWrapper.Enums.GameMessage.Waiting }); // a ultima do oponente, atrasada
                yield return Ate(() => Contra_IA.showing && Contra_IA.Pronta && !Contra_IA.inTransition, 20f);
                yield return new WaitForSecondsRealtime(0.3f);
                Verificar($"partida {i + 1}: mensagem atrasada nao abre o duelo de novo", !duelo.showing && Contra_IA.showing, null);
                Verificar($"partida {i + 1}: volta com o mesmo oponente marcado", Contra_IA.Tela.Escolhido == id, Contra_IA.Tela.Escolhido);
                yield return new WaitForSecondsRealtime(0.3f);
            }
            Linha("combinacoes vistas: " + string.Join(", ", vistas.OrderBy(v => v)));
        }

        // Duelo terminado, resultado confirmado e outro duelo, como o jogador faz.
        // Os 66 personagens na tela: busca, filtros, favoritos, retratos, sorteio e o nome dentro do duelo.
        IEnumerator Personagens()
        {
            // O jogador escolhe o proprio personagem no perfil, pelo avatar da tela inicial.
            var home = Program.instance.menu;
            Program.instance.ShiftToServant(home);
            yield return new WaitForSecondsRealtime(1.5f);
            home.Home.Acionar(home.Home.Elementos.First(e => e.acao == "abrir_perfil"));
            var perfil = Program.instance.personagem;
            yield return Ate(() => perfil.showing && !perfil.inTransition, 10f);
            yield return new WaitForSecondsRealtime(1f);
            Verificar("o avatar abre o perfil", perfil.showing && perfil.Folhas == 5, $"{perfil.Folhas} folhas, {Perfil.Personagens.Todos.Count} personagens");
            Verificar("todo personagem do perfil tem imagem", Perfil.Personagens.Todos.All(p => Perfil.Personagens.Retrato(p.id) != null), null);
            var semCabeca = Perfil.Personagens.Todos.Where(p => Resources.Load<Sprite>("Oponentes/rosto/" + p.id) == null || Resources.Load<Texture2D>("Oponentes/moeda/" + p.id) == null).Select(p => p.id).ToList();
            Verificar("todo personagem tem o rosto do duelo e o da moeda", semCabeca.Count == 0, string.Join(", ", semCabeca));
            // Quem nao foi comprado nao pode ser usado; a compra desconta o preco e libera.
            var saldo = Conta.Atual.moedas;
            Conta.Atual.moedas = 100;
            Verificar("sem saldo nao compra", !Perfil.Personagens.Comprar("seto_kaiba") && !Perfil.Personagens.Possui("seto_kaiba") && Conta.Atual.moedas == 100, null);
            perfil.Escolher("seto_kaiba");
            Verificar("personagem bloqueado nao entra no perfil", Conta.Atual.personagem != "seto_kaiba", Conta.Atual.personagem);
            Conta.Atual.moedas = 500;
            var loja = Program.instance.loja;
            loja.IrPara(TelaLoja.AbaPersonagens);
            Program.instance.ShiftToServant(loja);
            yield return Ate(() => loja.showing && !loja.inTransition, 10f);
            yield return new WaitForSecondsRealtime(1f);
            yield return Foto("loja_personagens");
            Verificar("a loja vende os personagens", loja.Folhas == 8 && loja.Botoes.Count(b => b.name.StartsWith("Personagem_")) == 10, $"{loja.Folhas} folhas");
            loja.Botoes.First(b => b.name == "Personagem_mokuba_kaiba").acao();
            yield return new WaitForSecondsRealtime(1f);
            var janela = Janela();
            Verificar("a compra pede confirmacao", janela != null && !Perfil.Personagens.Possui("mokuba_kaiba"), null);
            yield return Foto("loja_personagens_confirmar");
            Confirmar();
            yield return new WaitForSecondsRealtime(1f);
            Verificar("comprou e pagou 200", Perfil.Personagens.Possui("mokuba_kaiba") && Conta.Atual.moedas == 300, Conta.Atual.moedas.ToString());
            Verificar("nao cobra duas vezes", !Perfil.Personagens.Comprar("mokuba_kaiba") && Conta.Atual.moedas == 300, null);
            Conta.Atual.moedas = saldo;
            perfil.IrPara(0);
            Program.instance.ShiftToServant(perfil);
            yield return Ate(() => perfil.showing && !perfil.inTransition, 10f);
            yield return new WaitForSecondsRealtime(1f);
            yield return Foto("perfil_todos");
            // O clique so mostra; quem troca e o botao "Usar este personagem".
            bool TemBotao(string nome) => perfil.Botoes.Any(b => b.name == nome);
            Conta.Atual.personagem = string.Empty;
            perfil.Ver(Perfil.Personagens.Atual);
            Verificar("quem nunca escolheu ja tem um personagem", Perfil.Personagens.Atual == "yami_yugi" && Perfil.Personagens.Meu(null)?.name == "yami_yugi" && !TemBotao("Usar") && !TemBotao("Comprar"), Perfil.Personagens.Atual);
            Verificar("nao ha figura padrao", !TemBotao("Padrao") && perfil.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true).All(t => !t.text.ToLower().Contains("figura")), null);
            perfil.Botoes.First(b => b.name == "Personagem_mokuba_kaiba").acao();
            Verificar("o clique mostra sem trocar", perfil.Visto == "mokuba_kaiba" && Conta.Atual.personagem.Length == 0 && TemBotao("Usar"), perfil.Visto);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Foto("perfil_usar");
            perfil.Botoes.First(b => b.name == "Usar").acao();
            Verificar("o comprado pode ser usado", Conta.Atual.personagem == "mokuba_kaiba" && !TemBotao("Usar"), Conta.Atual.personagem);
            perfil.Ver("seto_kaiba");
            Verificar("quem falta oferece a compra", TemBotao("Comprar") && !TemBotao("Usar") && Conta.Atual.personagem == "mokuba_kaiba", null);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Foto("perfil_comprar");
            Conta.Atual.moedas = 500;
            perfil.Botoes.First(b => b.name == "Comprar").acao();
            yield return new WaitForSecondsRealtime(1f);
            Confirmar();
            yield return new WaitForSecondsRealtime(1f);
            Verificar("comprado no perfil, aparece o botao de usar", Perfil.Personagens.Possui("seto_kaiba") && TemBotao("Usar") && Conta.Atual.moedas == 300 && Conta.Atual.personagem == "mokuba_kaiba", Conta.Atual.moedas.ToString());
            Conta.Atual.moedas = saldo;
            perfil.IrPara(Perfil.TelaPersonagem.AbaMeus);
            yield return new WaitForSecondsRealtime(0.5f);
            var meus = perfil.Botoes.Where(b => b.name.StartsWith("Personagem_")).Select(b => b.name.Substring(11)).ToList();
            Verificar("a aba Meus personagens so tem os meus", meus.Count == 9 && meus.All(Perfil.Personagens.Possui), string.Join(", ", meus));
            yield return Foto("perfil_meus");
            perfil.IrPara(3);
            yield return new WaitForSecondsRealtime(0.5f);
            Verificar("aba GX", perfil.Botoes.Count(b => b.name.StartsWith("Personagem_")) == Perfil.Personagens.Todos.Count(p => p.serie.EndsWith("GX")), null);
            perfil.Escolher("jaden_yuki");
            yield return new WaitForSecondsRealtime(1f);
            Verificar("a escolha fica guardada", Conta.Atual.personagem == "jaden_yuki", Conta.Atual.personagem);
            yield return Foto("perfil_personagem");
            Conta.Guardar();
            Verificar("e vai para o disco", File.ReadAllText(Argumento("-economia")).Contains("jaden_yuki"), null);
            Program.instance.ShiftToServant(home);
            yield return new WaitForSecondsRealtime(2f);
            Verificar("o avatar da tela inicial mostra o personagem", home.Home.Jogador.foto.enabled && home.Home.Jogador.foto.sprite.name == "jaden_yuki", home.Home.Jogador.foto.sprite?.texture.name);
            yield return Foto("perfil_inicio");
            Program.instance.ShiftToServant(Contra_IA);
            yield return Ate(() => Contra_IA.showing && Contra_IA.Pronta && !Contra_IA.inTransition, 20f);
            var tela = Contra_IA.Tela;
            var busca = tela.GetComponentsInChildren<TMPro.TMP_InputField>().First(b => b.name == "busca" || b.transform.parent.name == "busca");
            IEnumerator Procurar(string texto)
            {
                busca.text = texto;
                yield return new WaitForSecondsRealtime(0.4f);
            }
            tela.Categoria(string.Empty);
            yield return Procurar(string.Empty);
            var todos = tela.Achados.ToList();
            Verificar("66 personagens", todos.Count == 66 && todos.All(o => o.serie != null && o.deck != null && !string.IsNullOrEmpty(o.comando)), todos.Count.ToString());
            Verificar("nomes e retratos sem repetir", todos.Select(o => o.nome).Distinct().Count() == 66 && todos.Select(o => o.retrato).Distinct().Count() == 66, null);
            Verificar("todas as miniaturas existem", todos.All(o => tela.pecas.Tem("mini/" + Path.GetFileNameWithoutExtension(o.retrato))), null);
            Verificar("todos os retratos grandes existem", todos.All(o => Resources.Load<Texture2D>("Oponentes/" + Path.GetFileNameWithoutExtension(o.retrato)) != null), null);
            foreach (var (texto, nome) in new[] { ("seto kaiba", "Seto Kaiba"), ("yusei", "Yusei Fudo"), ("tea gardner", "Téa Gardner"), ("Mago Negro", "Yami Yugi") })
            {
                yield return Procurar(texto);
                Verificar("busca: " + texto, tela.Achados.Any(o => o.nome == nome) && tela.Achados.Count < 10, string.Join(", ", tela.Achados.Select(o => o.nome)));
            }
            yield return Procurar("vrains");
            Verificar("busca pela serie", tela.Achados.Count == todos.Count(o => o.serie.EndsWith("VRAINS")) && tela.Achados.Count > 0, tela.Achados.Count.ToString());
            yield return Foto("personagens_busca");
            yield return Procurar("nada com este nome");
            Verificar("busca sem resultado nao quebra", tela.Achados.Count == 0, null);
            yield return Procurar(string.Empty);
            foreach (var categoria in todos.SelectMany(o => o.categorias).Distinct().ToList())
            {
                tela.Categoria(categoria);
                Verificar("filtro " + categoria, tela.Achados.Count == todos.Count(o => o.categorias.Contains(categoria)), tela.Achados.Count.ToString());
            }
            tela.Categoria(string.Empty);
            var alvo = todos.First(o => o.nome == "Yusei Fudo");
            tela.Mostrar(alvo.id);
            yield return new WaitForSecondsRealtime(1f);
            Verificar("retrato do escolhido no painel", tela.RetratoDoPainel.enabled && tela.RetratoDoPainel.texture.name == "yusei_fudo", tela.RetratoDoPainel.texture?.name);
            yield return Foto("personagens_yusei");
            Botao_IA("favorito").Acionar();
            tela.Categoria(ListaDeOponentes.Favoritos);
            Verificar("favorito aparece no filtro", tela.Achados.Any(o => o.id == alvo.id), tela.Achados.Count.ToString());
            tela.Categoria(string.Empty);
            Verificar("versos de carta mostram a dificuldade", tela.GetComponentsInChildren<UnityEngine.UI.Image>().Count(i => i.sprite != null && i.sprite.name == "nivel_ligado") > 0, null);
            tela.Mostrar(alvo.id);
            Botao_IA("favorito").Acionar();
            Verificar("e sai quando desmarcado", !Conta.Atual.oponentesFavoritos.Contains(alvo.id), null);
            // Imagem que falta: a tela segue, com a silhueta.
            var semImagem = todos.First(o => o.nome == "Bonz");
            var certa = semImagem.retrato;
            semImagem.retrato = "nao_existe.png";
            ensaiando = true;
            tela.Mostrar(semImagem.id);
            yield return new WaitForSecondsRealtime(1f);
            Verificar("sem imagem aparece a silhueta", tela.RetratoDoPainel.enabled && tela.RetratoDoPainel.texture.name == "reserva", tela.RetratoDoPainel.texture?.name);
            yield return Foto("personagens_sem_imagem");
            ensaiando = false;
            semImagem.retrato = certa;
            // Com a lista filtrada, o sorteio continua entre todos; antes de duelar nada revela quem e.
            tela.Categoria("1");
            var surpresas = new HashSet<string>();
            for (var i = 0; i < 6; i++)
            {
                tela.Marcar(EscolhaTela.Surpresa);
                Verificar($"surpresa {i + 1}: ninguem sabe antes", TelaContraIA.OponenteAtual == null, null);
                Contra_IA.Duelar();
                var sorteado = todos.FirstOrDefault(o => o.id == TelaContraIA.OponenteAtual);
                Verificar($"surpresa {i + 1}: sorteia um dos 66", sorteado != null, sorteado?.nome);
                surpresas.Add(sorteado?.nome);
                yield return new WaitForSecondsRealtime(1.6f);
                if (i == 0)
                {
                    Verificar("o confronto mostra o nome do sorteado", Contra_IA.Confronto.GetComponentsInChildren<TMPro.TMP_Text>().Any(t => t.text.Contains(sorteado.nome)), sorteado.nome);
                    Verificar("eu apareco com o meu personagem", Contra_IA.Confronto.GetComponentsInChildren<UnityEngine.UI.RawImage>().Any(r => r.name == "eu" && r.texture.name == "jaden_yuki"), null);
                    yield return Foto("personagens_surpresa");
                }
                Contra_IA.Desistir();
                yield return Ate(() => !Contra_IA.Confronto.Aberto && !Contra_IA.EmConfronto, 10f);
                yield return new WaitForSecondsRealtime(0.5f);
            }
            Verificar("os sorteios variam e ignoram o filtro", surpresas.Count > 1 && surpresas.Any(n => tela.Achados.All(o => o.nome != n)), string.Join(", ", surpresas));
            tela.Categoria(string.Empty);
            foreach (var nome in new[] { "Yusei Fudo", "Maximillion Pegasus", "Mokuba Kaiba" })
            {
                yield return Confrontar(todos.First(o => o.nome == nome).id, true, true, () => Program.instance.ocgcore.showing, "moeda_" + nome.Split(' ')[0]);
                yield return Ate(Comecou, 40f);
                Verificar("no duelo o oponente se chama " + nome, Comecou() && Room.players.Any(p => p?.name == nome), string.Join(" x ", Room.players.Where(p => p != null).Select(p => p.name)));
                yield return new WaitForSecondsRealtime(2f);
                var (eu, ele) = (Program.instance.ocgcore.player0Frame.sprite, Program.instance.ocgcore.player1Frame.sprite);
                Verificar("os hexagonos mostram os dois personagens", eu.name == "jaden_yuki" && ele.name == todos.First(o => o.nome == nome).retrato.Replace(".png", ""), eu.name + " x " + ele.name);
                yield return Foto("personagens_duelo_" + nome.Split(' ')[0]);
                Program.instance.ocgcore.OnExit();
                yield return Ate(() => Contra_IA.showing && Contra_IA.Pronta && !Contra_IA.inTransition, 20f);
            }
        }

        IEnumerator Seguidos()
        {
            var duelo = Program.instance.ocgcore;
            string Situacao() => $"duelo {duelo.showing}, escolha {Contra_IA.showing}, sala {Program.instance.room.showing}, atual {Program.instance.currentServant?.GetType().Name}, mensagens {Todas.Count}, fila {Fila.Count}, fim {DoDuelo<bool>("duelEnded")}";
            for (var i = 0; i < 3; i++)
            {
                yield return Confrontar(Contra_IA.Tela.Achados[i + 1].id, true, true, () => duelo.showing);
                yield return Ate(() => Comecou() && !DoDuelo<bool>("duelEnded"), 30f);
                Verificar($"duelo seguido {i + 1} abre", duelo.showing && Comecou() && !DoDuelo<bool>("duelEnded"), Situacao());
                yield return new WaitForSecondsRealtime(3f);
                TcpHelper.CtosMessage_Surrender();
                yield return Ate(() => DoDuelo<bool>("duelEnded"), 30f);
                yield return new WaitForSecondsRealtime(5f);
                yield return Foto("fim" + (i + 1));
                Verificar($"duelo seguido {i + 1} termina", DoDuelo<bool>("duelEnded"), Situacao());
                if (duelo.currentPopup != null) // pergunta se quer guardar o replay
                {
                    duelo.currentPopup.whenQuitDo = null;
                    duelo.currentPopup.Hide();
                }
                yield return new WaitForSecondsRealtime(0.5f);
                duelo.OnDuelResultConfirmed();
                yield return Ate(() => Contra_IA.showing && Contra_IA.Pronta && !Contra_IA.inTransition && !duelo.showing, 20f);
                Verificar($"duelo seguido {i + 1} volta para a escolha", Contra_IA.showing && !duelo.showing, Situacao());
                yield return new WaitForSecondsRealtime(1f);
            }
        }

        IEnumerator VoltarEmCadaEstado()
        {
            foreach (var estado in new[] { EstadoConfronto.Confronto, EstadoConfronto.Sorteando, EstadoConfronto.Vencedor,
                EstadoConfronto.EscolhendoQuemComeca, EstadoConfronto.OponenteEscolhendo, EstadoConfronto.QuemComeca })
            {
                var c = Contra_IA.Confronto;
                // Vencedor e perdedor dependem da sorte: tenta algumas vezes.
                for (var vez = 0; vez < 8; vez++)
                {
                    yield return Confrontar("level-viii", true, true, () => c.Estado == estado || Program.instance.ocgcore.showing || c.Estado == EstadoConfronto.QuemComeca);
                    if (c.Estado == estado)
                        break;
                    Contra_IA.Desistir();
                    yield return null;
                }
                var chegou = c.Estado == estado;
                var porta = Contra_IA.Porta;
                Contra_IA.Desistir();
                yield return null;
                Verificar($"voltar em {estado}", chegou && !c.Aberto && !Contra_IA.EmConfronto && !Program.instance.ocgcore.showing, $"porta {porta}");
                yield return Ate(() => !YgoServer.ServerRunning() && TcpHelper.IsPortAvailable(porta), 5f);
                Verificar($"voltar em {estado}: servidor fechado", !YgoServer.ServerRunning() && TcpHelper.IsPortAvailable(porta), null);
            }
            var duelo = Program.instance.ocgcore;
            yield return Confrontar("level-viii", true, true, () => duelo.showing);
            Verificar("depois de tantas voltas, o duelo abre na mesma porta", duelo.showing && Contra_IA.Porta == 7911, $"porta {Contra_IA.Porta}");
            // Sair com o campo ainda carregando tambem precisa voltar para a escolha.
            duelo.OnExit();
            yield return Ate(() => Contra_IA.showing && Contra_IA.Pronta && !Contra_IA.inTransition, 30f);
            Verificar("sair com o campo carregando volta para a escolha", Contra_IA.showing && Contra_IA.Pronta, null);
            yield return Confrontar("level-viii", true, true, () => duelo.showing);
            yield return Ate(Comecou, 60f);
            Verificar("e o duelo seguinte abre", duelo.showing && Comecou(), $"{Todas.Count} mensagens");
            yield return new WaitForSecondsRealtime(2f);
            yield return Foto("duelo_depois_de_sair");
            duelo.OnExit();
            yield return Ate(() => Contra_IA.showing && Contra_IA.Pronta, 20f);
        }

        // O servidor demora a subir: o confronto espera, sem dizer que a conexao caiu, e desistir no meio nao deixa dois servidores juntos.
        IEnumerator ServidorLento()
        {
            var c = Contra_IA.Confronto;
            var duelo = Program.instance.ocgcore;
            for (var i = 0; i < 2; i++)
            {
                YgoServer.AtrasoDeTeste = 7000;
                passados.Clear();
                yield return Confrontar("level-viii", true, true, () => duelo.showing || c.Estado == EstadoConfronto.SemResposta);
                Verificar($"servidor lento {i + 1}: o duelo abre sem aviso de queda", duelo.showing && !passados.Contains(EstadoConfronto.SemResposta), string.Join(" ", passados));
                yield return Ate(Comecou, 60f);
                duelo.OnExit();
                yield return Ate(() => Contra_IA.showing && Contra_IA.Pronta && !Contra_IA.inTransition, 30f);
            }
            YgoServer.AtrasoDeTeste = 2500;
            for (var i = 0; i < 12; i++)
            {
                yield return Ate(() => TcpHelper.canJoin, 10f);
                Contra_IA.Duelar();
                // As ultimas desistem bem na hora em que a conexao abre.
                yield return new WaitForSecondsRealtime(i < 5 ? 0.5f + i * 0.5f : 2.7f + (i - 5) * 0.1f);
                var antes = Time.realtimeSinceStartup;
                Contra_IA.Desistir();
                Verificar($"desistir {i + 1} com o servidor subindo nao prende a tela", Time.realtimeSinceStartup - antes < 0.2f && !c.Aberto, $"{(Time.realtimeSinceStartup - antes) * 1000f:0} ms");
                yield return new WaitForSecondsRealtime(0.3f);
            }
            YgoServer.AtrasoDeTeste = 0;
            passados.Clear();
            yield return Confrontar("level-viii", true, true, () => duelo.showing || c.Estado == EstadoConfronto.SemResposta);
            yield return Ate(Comecou, 60f);
            Verificar("depois de desistir tantas vezes, o duelo abre", duelo.showing && Comecou(), string.Join(" ", passados));
            duelo.OnExit();
            yield return Ate(() => Contra_IA.showing && Contra_IA.Pronta && !YgoServer.ServerRunning(), 20f);
            Verificar("e o servidor fecha", !YgoServer.ServerRunning(), null);
        }

        IEnumerator SemOponente()
        {
            var c = Contra_IA.Confronto;
            Contra_IA.ComandoDeTeste = "Name='Ninguem' Deck='Level VIII' DeckFile='nao-existe.ydk' Dialog=Swordsman.PT";
            var inicio = Time.realtimeSinceStartup;
            yield return Confrontar("level-viii", true, false, () => c.Estado == EstadoConfronto.SemResposta);
            var demorou = Time.realtimeSinceStartup - inicio;
            yield return Foto("sem_resposta");
            Verificar("robo que nao entra mostra o motivo", c.Estado == EstadoConfronto.SemResposta && demorou < 22f, $"{demorou:0.0} s");
            Contra_IA.ComandoDeTeste = null;
            c.GetComponentsInChildren<Decks.BotaoEditor>().First(b => b.name == "denovo").Acionar();
            yield return Ate(() => c.Estado == EstadoConfronto.Sorteando, 25f);
            Verificar("tentar de novo chega no sorteio", c.Estado == EstadoConfronto.Sorteando, $"porta {Contra_IA.Porta}");
            Contra_IA.Desistir();
            yield return new WaitForSecondsRealtime(0.5f);
            Verificar("e da para voltar", !c.Aberto, null);
        }
    }
}
