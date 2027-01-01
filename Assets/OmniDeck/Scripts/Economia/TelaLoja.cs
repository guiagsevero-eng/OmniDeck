using System;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using MDPro3;
using MDPro3.UI;
using MDPro3.YGOSharp;
using OmniDeck.Decks;
using OmniDeck.UI;
using TMPro;
using UnityEngine;

namespace OmniDeck.Economia
{
    /// <summary>O que aparece na estante de boosters.</summary>
    public sealed class FiltroBoosters
    {
        public string regiao = string.Empty, texto = string.Empty;
        public bool soDosDecks;
        /// <summary>A busca acabou de mudar: a estante refeita devolve o cursor ao campo.</summary>
        public bool digitando;

        public List<Booster> Aplicar(IEnumerable<int> faltamNosDecks)
        {
            IEnumerable<Booster> lista = Boosters.Todos;
            if (soDosDecks && faltamNosDecks != null)
            {
                var servem = new HashSet<Booster>(faltamNosDecks.SelectMany(Boosters.Com));
                lista = lista.Where(servem.Contains);
            }
            if (regiao.Length > 0)
                lista = lista.Where(b => b.regiao == regiao);
            // Codigo de uma carta mostra os boosters em que ela sai. Com menos de 5 numeros, e o ano ou o codigo do booster.
            var doCodigo = texto.Trim().Length >= 5 && int.TryParse(texto.Trim(), out var id) ? new HashSet<Booster>(Boosters.Com(Decks.Codigos.Atual(id))) : null;
            foreach (var palavra in texto.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                lista = lista.Where(b => Tem(b.nome, palavra) || b.outroNome != null && Tem(b.outroNome, palavra) || Tem(b.codigo, palavra) || b.data.Year.ToString() == palavra || doCodigo != null && doCodigo.Contains(b));
            return lista.ToList();
        }

        static bool Tem(string onde, string palavra) =>
            System.Globalization.CultureInfo.InvariantCulture.CompareInfo.IndexOf(onde, palavra, System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;
    }

    /// <summary>Troca Omnis por boosters e itens de aparencia.</summary>
    public class TelaLoja : TelaBase
    {
        const int PorFolha = 10;

        static readonly Items.ItemType[] tipos = Cosmeticos.Tipos.ToArray();

        // Raiz da carta que trouxe o jogador do editor. Zero quando ele entrou pela loja.
        int procurada;
        readonly FiltroBoosters filtro = new FiltroBoosters();
        Booster aberto;
        int folhaDoBooster, folhasDoBooster;
        Dictionary<int, int> pedidoDosDecks = new Dictionary<int, int>();

        bool DoEditor => procurada != 0;
        bool FaltaNosDecks(int raiz) => pedidoDosDecks.TryGetValue(raiz, out var pedem) && pedem > Colecao.Tenho(raiz);

        /// <summary>Abre o booster em que a carta mais sai. Ao fechar, volta para o editor de deck.</summary>
        public void AbrirPelaCarta(int id)
        {
            procurada = id;
            aberto = OndeSai()[0];
            returnServant = Program.instance.editorOmni;
            (filtro.regiao, filtro.texto, filtro.soDosDecks) = (string.Empty, string.Empty, false);
            IrPara(0, Boosters.Todos.IndexOf(aberto) / PorFolha);
            Program.instance.ShiftToServant(this);
        }

        // Boosters gratis que abrem sozinhos. Ao fechar, volta para os presentes.
        List<Boosters.Carta> presente;
        bool doPresente;

        /// <summary>Mostra a abertura de boosters que o jogador acabou de ganhar. As cartas ja estao guardadas.</summary>
        public void AbrirPresente(Booster booster, List<Boosters.Carta> cartas)
        {
            (aberto, presente, doPresente) = (booster, cartas, true);
            returnServant = Program.instance.missoes;
            IrPara(0);
            Program.instance.ShiftToServant(this);
        }

        List<Booster> OndeSai() => Colecao.Onde(procurada).OrderByDescending(b => Boosters.Chance(b, procurada)).ToList();

        protected override void ApplyShowArrangement(int preDepth)
        {
            pedidoDosDecks = Oficina.PedidoDosDecks();
            TelaEditorDeck.Preparar(); // a cena da abertura e a lista de cartas demoram na primeira vez
            base.ApplyShowArrangement(preDepth);
            if (presente != null)
            {
                Limpar();
                Encenar(aberto, presente);
                presente = null;
                return;
            }
            if (!DoEditor)
                return;
            // So o booster interessa: a pagina de tras nem carrega.
            Limpar();
            MostrarBooster(aberto);
        }

        public override void OnReturn()
        {
            // O botao de voltar do canto continua na tela durante a abertura: vale o mesmo que o Esc dela.
            if (abrindo)
                return;
            if (Cena != null)
            {
                Cena.Voltar();
                return;
            }
            if (!DoEditor && !doPresente || inTransition || camada == null)
            {
                base.OnReturn();
                return;
            }
            AudioManager.PlaySE("SE_MENU_CANCEL");
            OnExit();
        }

        public override void OnExit()
        {
            base.OnExit();
            returnServant = Program.instance.menu;
            procurada = 0;
            doPresente = false;
        }

        public override void Virar(int passo)
        {
            if (camada == null)
            {
                base.Virar(passo);
                return;
            }
            if (aberto == null || folhasDoBooster < 2)
                return;
            folhaDoBooster = (folhaDoBooster + passo + folhasDoBooster) % folhasDoBooster;
            MontarBooster(passo > 0 ? "Proxima" : "Anterior");
        }

        protected override string Titulo => "Loja";
        protected override IReadOnlyList<string> Abas => new[] { "Boosters", "Protetores", "Campos", "Colegas", "Ícones", "Molduras", "Caixas de deck", "Cemitérios", "Pedestais", "Personagens" };
        public const int AbaPersonagens = 9;

        protected override void MontarPagina()
        {
            if (aba == 0)
                MontarBoosters(pagina, filtro, ref folha, ref folhas, MostrarBooster, null, pedidoDosDecks.Keys.Where(FaltaNosDecks).ToHashSet());
            else if (aba == AbaPersonagens)
                MontarPersonagens();
            else
                MontarItens(tipos[aba - 1]);
        }

        public static void MontarBoosters(RectTransform pagina, FiltroBoosters filtro, ref int folha, ref int folhas, Action<Booster> escolher,
            Func<Booster, (int tenho, int total)> progresso, HashSet<int> faltamNosDecks = null)
        {
            var tela = pagina.GetComponentInParent<TelaBase>();
            var lista = filtro.Aplicar(faltamNosDecks);
            folhas = Mathf.Max(1, Mathf.CeilToInt(lista.Count / (float)PorFolha));
            folha = Mathf.Clamp(folha, 0, folhas - 1);
            var x = 0f;
            foreach (var (regiao, rotulo) in new[] { ("", "Todos"), ("TCG", "TCG"), ("OCG", "OCG") })
            {
                Kit.BotaoTexto(pagina, "Regiao_" + regiao, x, 0f, 120f, 50f, InterString.Get(rotulo), () => { filtro.regiao = regiao; tela.IrPara(tela.Aba); }, filtro.regiao == regiao);
                x += 130f;
            }
            if (faltamNosDecks != null && faltamNosDecks.Count > 0)
            {
                Kit.BotaoTexto(pagina, "SoDosDecks", x, 0f, 270f, 50f, InterString.Get("Para meus decks"), () => { filtro.soDosDecks = !filtro.soDosDecks; tela.IrPara(tela.Aba); }, filtro.soDosDecks);
                x += 280f;
            }
            var vez = 0;
            var busca = Kit.Campo(pagina, "Busca", x, 0f, L - x - 200f, 50f, filtro.texto, InterString.Get("Nome, código ou ano"), texto =>
            {
                filtro.texto = texto;
                var esta = ++vez;
                DOVirtual.DelayedCall(0.35f, () =>
                {
                    if (esta != vez || !pagina.gameObject.activeInHierarchy)
                        return;
                    filtro.digitando = true;
                    tela.IrPara(tela.Aba);
                }).SetLink(pagina.gameObject);
            });
            if (filtro.digitando)
            {
                filtro.digitando = false;
                busca.ActivateInputField();
                busca.caretPosition = filtro.texto.Length;
            }
            Kit.Texto(pagina, "Quantos", L - 190f, 0f, 190f, 50f, InterString.Get("[?] pacotes", lista.Count.ToString("N0")), 23f, HorizontalAlignmentOptions.Right, false, new Color(1f, 1f, 1f, 0.7f));
            if (lista.Count == 0)
                Kit.Texto(pagina, "Vazio", 0f, 330f, L, 80f, InterString.Get("Nenhum pacote com este filtro."), 30f, HorizontalAlignmentOptions.Center);
            var i = 0;
            foreach (var booster in lista.Skip(folha * PorFolha).Take(PorFolha))
            {
                var ladrilho = (RectTransform)Kit.Botao(pagina, "Booster_" + booster.id, i % 5 * 255.75f, 66f + i / 5 * 396f, 237f, 384f, () => escolher(booster)).transform;
                i++;
                tela.Capa(ladrilho, 10f, 12f, 217f, 236f, booster);
                Kit.Texto(ladrilho, "Nome", 12f, 252f, 213f, 56f, booster.nome, 22f, HorizontalAlignmentOptions.Center, true);
                if (progresso == null)
                {
                    Kit.Texto(ladrilho, "Codigo", 12f, 310f, 213f, 28f, booster.Ficha, 19f, HorizontalAlignmentOptions.Center, false, new Color(1f, 1f, 1f, 0.7f));
                    var faltam = faltamNosDecks == null ? 0 : booster.cartas.Select(c => Colecao.Raiz(c.id)).Distinct().Count(faltamNosDecks.Contains);
                    if (faltam > 0)
                        Kit.Texto(ladrilho, "Faltam", 10f, 344f, 217f, 32f, faltam == 1 ? InterString.Get("1 carta para seus decks") : InterString.Get("[?] cartas para seus decks", faltam.ToString()), 19f, HorizontalAlignmentOptions.Center, true, Kit.Dourado);
                    continue;
                }
                Kit.Texto(ladrilho, "Codigo", 14f, 310f, 120f, 28f, booster.Ficha, 17f, HorizontalAlignmentOptions.Left, false, new Color(1f, 1f, 1f, 0.7f));
                var (tenho, total) = progresso(booster);
                Kit.Texto(ladrilho, "Progresso", 134f, 310f, 90f, 28f, $"{tenho}/{total}", 21f, HorizontalAlignmentOptions.Right, true);
                Kit.Barra(ladrilho, 14f, 352f, 209f, 10f, tenho / (float)total);
            }
        }

        static RectTransform Ladrilho(RectTransform pagina, string nome, int i, Action acao) =>
            (RectTransform)Kit.Botao(pagina, nome, i % 5 * 255.75f, i / 5 * 428f, 237f, 410f, acao).transform;

        void MontarItens(Items.ItemType tipo)
        {
            // O que falta comprar aparece antes do que ja e seu.
            var lista = Cosmeticos.Lista(tipo).OrderBy(x => Cosmeticos.Possui(x.id)).ToList();
            folhas = Mathf.CeilToInt(lista.Count / (float)PorFolha);
            folha = Mathf.Clamp(folha, 0, folhas - 1);
            var i = 0;
            foreach (var item in lista.Skip(folha * PorFolha).Take(PorFolha))
            {
                var id = item.id;
                var meu = Cosmeticos.Possui(id);
                var ladrilho = Ladrilho(pagina, "Item_" + id, i++, () => Oferecer(id));
                ImagemDeItem(ladrilho, 14f, 14f, 209f, 250f, id);
                Kit.Texto(ladrilho, "Nome", 12f, 272f, 213f, 66f, Cosmeticos.Nome(id), 23f, HorizontalAlignmentOptions.Center);
                if (meu)
                    Kit.Texto(ladrilho, "Adquirido", 12f, 348f, 213f, 48f, InterString.Get("Adquirido"), 25f, HorizontalAlignmentOptions.Center, true, Kit.Tom(0.45f, 1f));
                else
                    Kit.Valor(ladrilho, 12f, 348f, 213f, 48f, Cosmeticos.Preco(id), 28f, PodePagar(Cosmeticos.Preco(id)));
            }
        }

        void MontarPersonagens()
        {
            var lista = Perfil.Personagens.Todos.OrderBy(p => Perfil.Personagens.Possui(p.id)).ToList();
            folhas = Mathf.CeilToInt(lista.Count / (float)PorFolha);
            folha = Mathf.Clamp(folha, 0, folhas - 1);
            var i = 0;
            foreach (var p in lista.Skip(folha * PorFolha).Take(PorFolha))
            {
                var ladrilho = Ladrilho(pagina, "Personagem_" + p.id, i++, () => OferecerPersonagem(p.id, Remontar));
                Perfil.TelaPersonagem.Figura(ladrilho, 14f, 10f, 209f, 251f, p.id);
                Kit.Texto(ladrilho, "Nome", 12f, 266f, 213f, 44f, p.nome, 23f, HorizontalAlignmentOptions.Center, true);
                Kit.Texto(ladrilho, "Serie", 12f, 312f, 213f, 30f, p.serie, 18f, HorizontalAlignmentOptions.Center, false, new Color(1f, 1f, 1f, 0.7f));
                if (Perfil.Personagens.Possui(p.id))
                    Kit.Texto(ladrilho, "Adquirido", 12f, 350f, 213f, 46f, InterString.Get("Adquirido"), 25f, HorizontalAlignmentOptions.Center, true, Kit.Tom(0.45f, 1f));
                else
                    Kit.Valor(ladrilho, 12f, 350f, 213f, 46f, Perfil.Personagens.Preco, 28f, PodePagar(Perfil.Personagens.Preco));
            }
        }

        public static void OferecerPersonagem(string id, Action aoComprar)
        {
            if (Perfil.Personagens.Possui(id))
                MessageManager.Toast(InterString.Get("Este personagem já é seu. Escolha-o no seu perfil, clicando no avatar da tela inicial."));
            else
                Vender(Perfil.Personagens.De(id).nome, Perfil.Personagens.Preco, () => Perfil.Personagens.Comprar(id), aoComprar);
        }

        internal static Color? PodePagar(int preco) => Conta.Atual.moedas >= preco ? (Color?)null : new Color(1f, 0.5f, 0.5f);

        void Oferecer(int id) => Oferecer(id, Remontar);

        /// <summary>Pergunta e compra. Usada tambem pela tela de aparencia.</summary>
        public static void Oferecer(int id, Action aoComprar)
        {
            if (Cosmeticos.Possui(id))
            {
                MessageManager.Toast(InterString.Get("Este item já é seu. Escolha-o na aparência do duelo ou do deck."));
                return;
            }
            Vender(Cosmeticos.Nome(id), Cosmeticos.Preco(id), () => Cosmeticos.Comprar(id), aoComprar);
        }

        /// <summary>Diz quanto falta. Na loja, leva para as missoes e a volta cai aqui de novo.</summary>
        static void SemSaldo(int preco)
        {
            var falta = InterString.Get("Faltam [?] Omnis. Complete missões para ganhar mais.", (preco - Conta.Atual.moedas).ToString("N0"));
            if (!Program.instance.loja.showing)
            {
                MessageManager.Toast(falta);
                return;
            }
            UIManager.ShowPopupYesOrNo(new List<string> { InterString.Get("Saldo insuficiente"), falta, InterString.Get("Ver missões"), InterString.Get("Cancelar") },
                () => Program.instance.missoes.AbrirDaLoja(), null);
        }

        static void Vender(string nome, int preco, Func<bool> comprar, Action aoComprar)
        {
            if (Conta.Atual.moedas < preco)
            {
                SemSaldo(preco);
                return;
            }
            UIManager.ShowPopupYesOrNo(new List<string>
            {
                InterString.Get("Comprar"),
                nome + "\r\n" + InterString.Get("[?] Omnis", preco.ToString("N0")),
                InterString.Get("确认"),
                InterString.Get("取消")
            }, () =>
            {
                if (comprar())
                    aoComprar?.Invoke();
            }, null);
        }

        public void MostrarBooster(Booster booster)
        {
            aberto = booster;
            folhaDoBooster = 0;
            MontarBooster(null);
        }

        const int ColunasDoBooster = 7, CartasPorFolha = 21;

        /// <summary>A capa e a compra a esquerda; a direita, as imagens de todas as cartas que podem vir.</summary>
        void MontarBooster(string foco)
        {
            var booster = aberto;
            var janela = AbrirCamada(1720f, 980f);
            Capa(janela, 40f, 28f, 360f, 312f, booster);
            Kit.Texto(janela, "Nome", 40f, 346f, 360f, 58f, booster.nome, 30f, HorizontalAlignmentOptions.Left, true);
            Kit.Texto(janela, "Resumo", 40f, 404f, 360f, 28f, booster.Ficha, 21f, HorizontalAlignmentOptions.Left, false, new Color(1f, 1f, 1f, 0.7f));
            var regras = Kit.Texto(janela, "Regras", 40f, 436f, 360f, 104f,
                Boosters.Regra(booster) + " " + InterString.Get("Cópia além de [m] vira [o] essências da raridade dela.")
                    .Replace("[m]", Boosters.MaximoDeCopias.ToString()).Replace("[o]", Boosters.EssenciasPorRepetida.ToString()),
                19f, HorizontalAlignmentOptions.Left, false, new Color(1f, 1f, 1f, 0.8f));
            regras.verticalAlignment = VerticalAlignmentOptions.Top;

            if (Boosters.TemUltra(booster))
            {
                var sem = Boosters.SemUltra(booster);
                Kit.Texto(janela, "Garantia", 40f, 852f, 360f, 26f, InterString.Get("Ultra ou melhor em até [?] boosters", (Boosters.Garantia - sem).ToString()), 19f, HorizontalAlignmentOptions.Left, true, Kit.Dourado);
                Kit.Barra(janela, 40f, 882f, 360f, 8f, sem / (float)Boosters.Garantia);
            }

            Comprar("Abrir1", 40f, 1, Boosters.PrecoUm);
            Comprar("Abrir10", 226f, 10, Boosters.PrecoDez);
            if (Conta.Atual.bilhetes > 0)
                Kit.BotaoTexto(janela, "Bilhete", 40f, 650f, 360f, 50f, InterString.Get("Usar 1 bilhete (você tem [?])", Conta.Atual.bilhetes.ToString("N0")), () =>
                {
                    if (!abrindo && Boosters.UsarBilhetes(booster, 1, out var cartas))
                        Encenar(booster, cartas);
                });
            Kit.BotaoTexto(janela, "Voltar", 40f, 900f, 360f, 56f, InterString.Get(DoEditor ? "Voltar ao deck" : "Voltar"), OnReturn);

            Kit.Texto(janela, "Total", 440f, 22f, 800f, 42f, InterString.Get("[?] cartas neste booster", booster.cartas.Count.ToString()), 29f, HorizontalAlignmentOptions.Left, true);
            Kit.Valor(janela, 1440f, 22f, 240f, 42f, Conta.Atual.moedas, 27f, Kit.Dourado);
            var dica = InterString.Get("Clique em uma carta para ver os detalhes.");
            if (DoEditor)
            {
                dica = InterString.Get("[c] sai em [p]% dos boosters daqui.").Replace("[c]", CardsManager.Get(procurada).Name).Replace("[p]", Boosters.Chance(booster, procurada).ToString("0.#"));
                var outros = OndeSai().Where(b => b != booster).Take(8).ToList();
                if (outros.Count > 0)
                    Kit.Texto(janela, "Tambem", 40f, 712f, 360f, 30f, InterString.Get("Também sai em:"), 21f, HorizontalAlignmentOptions.Left, true);
                for (var i = 0; i < outros.Count; i++)
                {
                    var outro = outros[i];
                    Kit.BotaoTexto(janela, "Outro_" + outro.id, 40f + i % 4 * 92f, 748f + i / 4 * 54f, 84f, 46f, outro.codigo, () => MostrarBooster(outro));
                }
            }
            Kit.Texto(janela, "Dica", 440f, 62f, 1240f, 32f, dica, 21f, HorizontalAlignmentOptions.Left, DoEditor, DoEditor ? Kit.Dourado : new Color(1f, 1f, 1f, 0.7f));

            // Quem o jogador procura vem antes, depois o que falta nos decks dele, depois as mais raras.
            var ordem = booster.cartas.OrderByDescending(c => DoEditor && c.id == procurada).ThenByDescending(c => FaltaNosDecks(Colecao.Raiz(c.id)))
                .ThenByDescending(c => c.raridade).ThenBy(c => c.id).ToList();
            var ids = ordem.Select(c => c.id).ToList();
            folhasDoBooster = Mathf.CeilToInt(ordem.Count / (float)CartasPorFolha);
            const float w = 146f, h = 213f;
            for (var i = 0; i < CartasPorFolha && folhaDoBooster * CartasPorFolha + i < ordem.Count; i++)
            {
                var lugar = folhaDoBooster * CartasPorFolha + i;
                var (id, raridade, impressas) = ordem[lugar];
                var raiz = Colecao.Raiz(id);
                var falta = FaltaNosDecks(raiz);
                var botao = Kit.Botao(janela, "Carta_" + id, 440f + i % ColunasDoBooster * 180f, 102f + i / ColunasDoBooster * 264f, w + 10f, h + 42f,
                    () => Program.instance.ui_.cardDetail.Show(CardsManager.Get(id), null, null, ids, lugar), DoEditor && id == procurada);
                ImagemDeCarta(botao.transform, 5f, 5f, w, h, id, true);
                var tenho = falta ? Colecao.Tenho(raiz) : Colecao.TenhoArte(id);
                // A faixa do sorteio e, menor, as raridades com que o produto real imprime a carta.
                var sigla = raridade + (impressas.Length == 0 || impressas == raridade.ToString() ? string.Empty : " <size=72%><color=#B9C4D6>" + impressas.Replace(",", " ") + "</color></size>");
                Kit.Texto(botao.transform, "Raridade", 12f, h + 7f, falta ? 60f : tenho > 0 ? 96f : 134f, 32f, sigla, 21f, HorizontalAlignmentOptions.Left, true, Kit.Cor(raridade));
                if (falta)
                    Kit.Texto(botao.transform, "Falta", 72f, h + 7f, 74f, 32f, InterString.Get("Deck [?]", tenho + "/" + pedidoDosDecks[raiz]), 19f, HorizontalAlignmentOptions.Right, true, Kit.Dourado);
                else if (tenho > 0)
                    Kit.Texto(botao.transform, "Copias", 108f, h + 7f, 38f, 32f, "x" + tenho, 21f, HorizontalAlignmentOptions.Right, true);
            }
            if (folhasDoBooster > 1)
            {
                Seta(janela, "Anterior", 870f, 906f, -1);
                Kit.Texto(janela, "Folha", 950f, 906f, 220f, 56f, $"{folhaDoBooster + 1} / {folhasDoBooster}", 28f, HorizontalAlignmentOptions.Center);
                Seta(janela, "Proxima", 1182f, 906f, 1);
            }
            FocarCamada(foco ?? "Abrir1");

            void Comprar(string nome, float x, int quantidade, int preco)
            {
                const float largura = 174f;
                var botao = Kit.Botao(janela, nome, x, 548f, largura, 92f, () =>
                {
                    if (abrindo)
                        return;
                    if (Boosters.Comprar(booster, quantidade, out var cartas))
                        Encenar(booster, cartas);
                    else
                        SemSaldo(preco);
                }, true);
                Kit.Texto(botao.transform, "Rotulo", 8f, 8f, largura - 16f, 38f, InterString.Get("Abrir [?]", quantidade.ToString()), 25f, HorizontalAlignmentOptions.Center, true);
                Kit.Valor(botao.transform, 8f, 44f, largura - 16f, 40f, preco, 25f, PodePagar(preco));
            }
        }

        // ---------------------------------------------------------------- abertura

        static readonly Dictionary<string, (string som, float volume)> sons = new Dictionary<string, (string, float)>
        {
            ["entrada"] = ("SE_MENU_SLIDE_04", 1f), ["raio"] = ("SE_ATTACK_A_LIGHT_SPECIAL_01", 0.6f), ["promocao"] = ("SE_SUMMON_ADVANCE", 0.8f), ["rasgo_inicio"] = ("SE_CARDBREAK_01", 0.7f), ["rasgo_fim"] = ("SE_CARD_XYZ_IN", 0.8f),
            ["cartas_saem"] = ("SE_CARD_XYZ_OUT", 0.9f), ["cartas_sobem"] = ("SE_CARD_MOVE_01", 1f), ["virar"] = ("SE_CARDVIEW_01", 0.9f), ["suspense"] = ("SE_DUEL_ACTIVE_POSSIBLE", 0.6f),
            ["revela_comum"] = ("SE_CARDVIEW_02", 0.5f), ["revela_rara"] = ("SE_LAND_NORMAL", 0.5f),
            ["revela_super"] = ("SE_LAND_ADVANCE_MIDDLE", 0.7f), ["revela_ultra"] = ("SE_LAND_ADVANCE_HIGH", 0.8f), ["revela_ultimate"] = ("SE_LAND_FUSION_MIDDLE", 0.9f), ["revela_secreta"] = ("SE_LAND_SYNCHRO_MIDDLE", 0.9f),
            ["revela_prismatica"] = ("SE_LAND_RITUAL_MIDDLE", 1f), ["revela_quarter_century"] = ("SE_LAND_XYZ_MIDDLE", 1f), ["revela_starlight"] = ("SE_LAND_PENDULUM_MIDDLE", 1f), ["revela_grand_master"] = ("SE_LAND_ADVANCE_HIGH", 1f),
            ["procurada"] = ("SE_DUEL_SPECIALWIN_CARD", 0.9f), ["pular"] = ("SE_MENU_S_DECIDE_01", 1f)
        };

        AberturaPacoteController cena;
        ContextoDoJogo contexto;
        Texture2D folhaDaCena;
        Booster naFolha;
        int essencias;
        bool abrindo;

        static int EmEssencia(List<Boosters.Carta> cartas) => cartas.Count(c => c.virouEssencia != null) * Boosters.EssenciasPorRepetida;

        /// <summary>A abertura na tela, ou nula.</summary>
        public AberturaPacoteController Cena => cena != null && cena.gameObject.activeSelf ? cena : null;

        // Com a abertura na tela, o teclado e a roda do mouse sao dela.
        protected override bool NeedResponseInput() => base.NeedResponseInput() && Cena == null && !abrindo;

        public override void PerFrameFunction()
        {
            base.PerFrameFunction();
            if (cena != null)
                cena.transform.localScale = palco.localScale;
        }

        /// <summary>Mostra pacotes que ja foram pagos e guardados. Se a cena falhar, as cartas aparecem na janela simples.</summary>
        async void Encenar(Booster booster, List<Boosters.Carta> cartas)
        {
            abrindo = true;
            try
            {
                var banco = await TelaEditorDeck.Preparar();
                while (TelaEditorDeck.Telas == null || doPresente && inTransition)
                    await Awaitable.NextFrameAsync();
                if (cena == null)
                    CriarCena();
                if (naFolha != booster)
                {
                    var arquivo = Boosters.Capa(booster, true);
                    var capa = arquivo == null ? null : await LerCapa(arquivo, false);
                    var nova = capa == null ? null : await FolhaDePacote.MontarAsync(capa);
                    if (capa != null)
                        Destroy(capa);
                    cena.Folha = nova;
                    if (folhaDaCena != null)
                        Destroy(folhaDaCena);
                    (folhaDaCena, naFolha) = (nova, booster);
                }
                if (!showing)
                    return;
                var quantos = cartas.Count / Boosters.CartasPorBooster;
                var pacote = new EconomiaCartas.Pacote
                {
                    id = booster.id, nome = booster.nome, cartas = Boosters.CartasPorBooster, abrirVarios = 10,
                    precoPadrao = quantos == 10 ? Boosters.PrecoDez / 10 : Boosters.PrecoUm
                };
                var abertos = Enumerable.Range(0, quantos).Select(n => new PacoteAberto(cartas.Skip(n * Boosters.CartasPorBooster).Take(Boosters.CartasPorBooster)
                    .Select(c => new CartaRevelada(c.id, c.impressa, c.nova, Conta.Atual.cartas.TryGetValue(c.id, out var tenho) ? tenho : 1, DoEditor && c.id == procurada, c.virouEssencia == null ? 0 : Boosters.EssenciasPorRepetida)).ToList())).ToList();
                essencias = EmEssencia(cartas);
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
                cena.Calmo = MovimentoReduzido.Ligado;
                cena.NomeProcurada = DoEditor ? CardsManager.Get(procurada).Name : string.Empty;
                cena.transform.SetAsLastSibling();
                cena.Abrir(pacote, abertos, banco, contexto, 0, Conta.Atual.moedas);
            }
            catch (Exception erro)
            {
                Debug.LogException(erro);
                if (cena != null)
                    cena.Fechar();
                if (showing)
                    Revelar(booster, cartas);
            }
            finally
            {
                abrindo = false;
            }
        }

        void CriarCena()
        {
            var rect = (RectTransform)Instantiate(TelaEditorDeck.Telas.abertura, palco.parent, false).transform;
            TelaEditorDeck.Esticar(rect);
            rect.localPosition = Vector3.zero;
            // A camera da interface so desenha a camada da tela que nos recebe.
            Tools.ChangeLayer(rect.gameObject, gameObject.layer);
            cena = rect.GetComponentInChildren<AberturaPacoteController>(true);
            TelaEditorDeck.Esticar((RectTransform)cena.transform);
            cena.transform.localPosition = Vector3.zero;
            var artes = gameObject.AddComponent<ArteDasCartas>();
            (artes.Antecipar, artes.Verso) = (true, TextureManager.Verso);
            contexto = new ContextoDoJogo(artes);
            cena.Tocar += (momento, forca) =>
            {
                if (sons.TryGetValue(momento, out var som))
                    AudioManager.PlaySE(som.som, som.volume * forca);
            };
            cena.Coberta = () => Program.instance.ui_.cardDetail.showing;
            cena.Pediu += (acao, quantos) =>
            {
                if (acao == "ver")
                {
                    var viradas = cena.Viradas.Select(c => c.Dados.CartaId).Distinct().ToList();
                    Program.instance.ui_.cardDetail.Show(CardsManager.Get(quantos), null, null, viradas, viradas.IndexOf(quantos));
                    return;
                }
                if (acao == "concluir")
                    FecharCena();
                else if (acao == "abrir" && !abrindo && Boosters.Comprar(aberto, quantos, out var cartas))
                    Encenar(aberto, cartas);
            };
        }

        void FecharCena()
        {
            cena.Fechar();
            gameObject.GetComponent<ArteDasCartas>().Limpar();
            if (essencias > 0)
                MessageManager.Toast(InterString.Get("Cartas repetidas viraram [?] essências.", essencias.ToString("N0")));
            if (doPresente)
            {
                OnExit();
                return;
            }
            pedidoDosDecks = Oficina.PedidoDosDecks();
            MontarBooster("Abrir1");
        }

        protected override void ApplyHideArrangement(int preDepth)
        {
            if (Cena != null)
                cena.Fechar();
            base.ApplyHideArrangement(preDepth);
        }

        void Revelar(Booster booster, List<Boosters.Carta> cartas)
        {
            folhasDoBooster = 0; // aqui a roda do mouse nao troca de pagina
            var poucas = cartas.Count <= Boosters.CartasPorBooster;
            var janela = AbrirCamada(1720f, 980f);
            Kit.Texto(janela, "Nome", 40f, 24f, 1100f, 56f, booster.nome, 34f, HorizontalAlignmentOptions.Left, true);
            var novas = cartas.Count(c => c.nova);
            var essencias = EmEssencia(cartas);
            Kit.Texto(janela, "Resumo", 1140f, 24f, 540f, 56f, InterString.Get("Novas: [?]", novas.ToString()) + (essencias > 0 ? $" · +{InterString.Get("[?] essências", essencias.ToString())}" : string.Empty), 27f, HorizontalAlignmentOptions.Right);

            // Ate 5 linhas: com 10 boosters, cada linha leva dois.
            var colunas = Boosters.CartasPorBooster * Mathf.CeilToInt(cartas.Count / (Boosters.CartasPorBooster * 5f));
            float w = poucas ? 164f : 78f, h = w / 0.686f, passoX = poucas ? 182f : 92f, passoY = 160f;
            var x0 = (1720f - passoX * colunas) / 2f + (passoX - w) / 2f;
            for (var i = 0; i < cartas.Count; i++)
            {
                var carta = cartas[i];
                var espaco = Kit.Caixa(janela, "Carta" + i, x0 + i % colunas * passoX, (poucas ? 330f : 108f) + i / colunas * passoY, w, h);
                var verso = Kit.Caixa(espaco, "Verso", 0f, 0f, w, h).gameObject.AddComponent<UnityEngine.UI.RawImage>();
                (verso.texture, verso.raycastTarget) = (TextureManager.Verso, false);
                var frente = Kit.Caixa(espaco, "Frente", w / 2f, h / 2f, w, h);
                frente.pivot = new Vector2(0.5f, 0.5f);
                frente.localScale = new Vector3(0f, 1f, 1f);
                var folga = poucas ? 7f : 4f;
                Kit.Imagem(frente, "Raridade", -folga, -folga, w + folga * 2f, h + folga * 2f, Kit.Cheio, Kit.Cor(carta.raridade));
                ImagemDeCarta(frente, 0f, 0f, w, h, carta.id, true, () =>
                    frente.DOScaleX(1f, 0.22f).SetEase(Ease.OutBack).SetLink(frente.gameObject));
                var altura = poucas ? 34f : 19f;
                Kit.Texto(frente, "Sigla", -20f, -altura - folga, w + 40f, altura, carta.raridade + (carta.nova ? " · " + InterString.Get("NOVA") : string.Empty), poucas ? 25f : 16f, HorizontalAlignmentOptions.Center, true, Kit.Cor(carta.raridade));
            }
            Kit.BotaoTexto(janela, "Outro", 520f, 896f, 330f, 60f, InterString.Get("Abrir outro"), () => MostrarBooster(booster));
            Kit.BotaoTexto(janela, "Continuar", 870f, 896f, 330f, 60f, InterString.Get(DoEditor ? "Voltar ao deck" : "Continuar"), OnReturn, true);
            FocarCamada();
        }
    }
}
