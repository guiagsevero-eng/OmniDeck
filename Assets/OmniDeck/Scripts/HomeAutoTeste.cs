using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MDPro3;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OmniDeck.UI
{
    /// <summary>Percorre a home sem mouse e grava evidencias. So existe quando o jogo abre com -testehome &lt;pasta&gt;.</summary>
    public class HomeAutoTeste : MonoBehaviour
    {
        string pasta;
        readonly StringBuilder relatorio = new StringBuilder();
        int erros;

        public static void IniciarSePedido()
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, "-testehome");
            if (i >= 0 && i + 1 < args.Length)
                Program.instance.gameObject.AddComponent<HomeAutoTeste>().pasta = args[i + 1];
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(pasta);
            Application.logMessageReceived += Registrar;
            var home = Program.instance.menu.Home;
            var limite = Time.realtimeSinceStartup + 25f;
            while ((!home.Arte.Pronta || home.Carrossel.Total < 2) && Time.realtimeSinceStartup < limite)
                yield return null;
            yield return new WaitForSecondsRealtime(1f);
            Linha($"tema {Tema.Atual.nome} matiz {Tema.Atual.matiz}; noticias {home.Carrossel.Total}; tela {Screen.width}x{Screen.height}");
            yield return Foto("home");

            yield return new WaitForSecondsRealtime(0.5f);
            Linha($"tela apos ajustar a borda {Screen.width}x{Screen.height}");
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-sofoto") >= 0)
            {
                Application.Quit();
                yield break;
            }

            // Desempenho com a tela parada.
            var quadros = Time.frameCount;
            var inicio = Time.realtimeSinceStartup;
            var coletas = GC.CollectionCount(0);
            var memoria = GC.GetTotalMemory(false);
            yield return new WaitForSecondsRealtime(4f);
            Linha($"parada: {(Time.frameCount - quadros) / (Time.realtimeSinceStartup - inicio):0} fps; {(GC.GetTotalMemory(false) - memoria) / (float)(Time.frameCount - quadros):0} bytes/quadro; coletas {GC.CollectionCount(0) - coletas}");

            // Teclado: do foco inicial, todo elemento focavel precisa ser alcancavel pelas setas.
            RoteadorHome.Simular = true;
            home.Focar();
            var focaveis = home.Elementos.Where(e => e.focavel && e.IsActive()).ToList();
            var fila = new Queue<ElementoHome>();
            var vistos = new HashSet<ElementoHome>();
            var primeiro = EventSystem.current.currentSelectedGameObject.GetComponent<ElementoHome>();
            Linha("foco inicial: " + primeiro.acao);
            fila.Enqueue(primeiro);
            vistos.Add(primeiro);
            while (fila.Count > 0)
            {
                var atual = fila.Dequeue();
                foreach (var direcao in new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down })
                {
                    EventSystem.current.SetSelectedGameObject(atual.gameObject);
                    var evento = new AxisEventData(EventSystem.current) { moveVector = direcao };
                    ExecuteEvents.Execute(atual.gameObject, evento, ExecuteEvents.moveHandler);
                    var novo = EventSystem.current.currentSelectedGameObject.GetComponent<ElementoHome>();
                    if (vistos.Add(novo))
                        fila.Enqueue(novo);
                }
            }
            Verificar("teclado alcanca todos", vistos.Count == focaveis.Count, $"{vistos.Count} de {focaveis.Count}");

            // Hover, pressionado e acao de cada elemento.
            var ponteiro = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            EventSystem.current.SetSelectedGameObject(null);
            foreach (var elemento in home.Elementos.Where(e => e.IsActive()).ToList())
            {
                var principal = elemento.tipo == ElementoHome.Tipo.Botao || elemento.tipo == ElementoHome.Tipo.Navegacao;
                if (principal)
                {
                    elemento.OnPointerEnter(ponteiro);
                    yield return new WaitForSecondsRealtime(0.25f);
                    yield return Foto("hover_" + elemento.name);
                    elemento.OnPointerDown(ponteiro);
                    yield return new WaitForSecondsRealtime(0.25f);
                    yield return Foto("pressionado_" + elemento.name);
                    elemento.OnPointerUp(ponteiro);
                    elemento.OnPointerExit(ponteiro);
                    EventSystem.current.SetSelectedGameObject(null);
                }
                ultima = null;
                ExecuteEvents.Execute(elemento.gameObject, ponteiro, ExecuteEvents.pointerClickHandler);
                if (elemento.tipo != ElementoHome.Tipo.Ponto)
                    Verificar("acao " + elemento.acao, ultima != null, ultima);
            }
            home.Focar();
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Foto("foco_teclado");

            // O brilho em volta dos botoes nao pode ser clicavel.
            var camera = home.GetComponentInParent<Canvas>().rootCanvas.worldCamera;
            foreach (var botao in home.Elementos.Where(e => e.tipo == ElementoHome.Tipo.Botao))
            {
                var retangulo = (RectTransform)botao.transform;
                var centro = RectTransformUtility.WorldToScreenPoint(camera, retangulo.TransformPoint(retangulo.rect.center));
                var canto = RectTransformUtility.WorldToScreenPoint(camera, retangulo.TransformPoint(retangulo.rect.min + new Vector2(12f, 60f)));
                Verificar("clique no centro de " + botao.name, Atingido(centro) == botao, Atingido(centro)?.name);
                Verificar("clique no brilho de " + botao.name, Atingido(canto) != botao, Atingido(canto)?.name ?? "nada");
            }

            // As noticias dao a volta completa.
            var ordem = new List<int> { home.Carrossel.Atual };
            for (var i = 0; i < home.Carrossel.Total; i++)
            {
                home.Carrossel.Ir(home.Carrossel.Atual + 1);
                ordem.Add(home.Carrossel.Atual);
                yield return new WaitForSecondsRealtime(0.7f);
                yield return Foto("noticia_" + (home.Carrossel.Atual + 1));
            }
            Verificar("noticias dao a volta", ordem.First() == ordem.Last() && ordem.Distinct().Count() == home.Carrossel.Total, string.Join(">", ordem.Select(i => i + 1)));

            // Navegacao de verdade: abre cada tela e volta.
            RoteadorHome.Simular = false;
            foreach (var (acao, tela) in new (string, MDPro3.UI.Servant)[] { ("abrir_modo_ia", Program.instance.contraIA), ("abrir_modo_online", Program.instance.online),
                ("abrir_decks", Program.instance.selectDeck), ("abrir_desafios", Program.instance.puzzle), ("abrir_replays", Program.instance.replay),
                ("abrir_colegas", Program.instance.mate), ("abrir_loja", Program.instance.loja), ("abrir_colecao", Program.instance.colecao),
                ("abrir_missoes", Program.instance.missoes), ("abrir_presentes", Program.instance.missoes), ("abrir_configuracoes", Program.instance.setting) })
            {
                home.Acionar(home.Elementos.First(e => e.acao == acao));
                yield return new WaitForSecondsRealtime(1.6f);
                Verificar("abre " + acao, tela.showing, null);
                yield return Foto("tela_" + acao);
                Program.instance.ExitCurrentServant();
                yield return new WaitForSecondsRealtime(1.4f);
                Verificar("volta de " + acao, Program.instance.menu.showing, null);
            }
            home.Acionar(home.Elementos.First(e => e.acao == "abrir_correio"));
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Foto("em_breve");

            // Cada elemento precisa estar desenhado: compara a tela com e sem a home.
            yield return new WaitForSecondsRealtime(2.5f);
            yield return new WaitForEndOfFrame();
            var com = ScreenCapture.CaptureScreenshotAsTexture();
            var alfa = home.gameObject.AddComponent<CanvasGroup>();
            alfa.alpha = 0f;
            yield return null;
            yield return new WaitForEndOfFrame();
            var sem = ScreenCapture.CaptureScreenshotAsTexture();
            Destroy(alfa);
            foreach (var elemento in home.Elementos.Where(e => e.IsActive()))
            {
                var r = (RectTransform)elemento.transform;
                var min = RectTransformUtility.WorldToScreenPoint(camera, r.TransformPoint(r.rect.min));
                var max = RectTransformUtility.WorldToScreenPoint(camera, r.TransformPoint(r.rect.max));
                float soma = 0f; var n = 0;
                for (var x = Mathf.Max(0, (int)min.x); x < Mathf.Min(com.width, max.x); x += 2)
                    for (var y = Mathf.Max(0, (int)min.y); y < Mathf.Min(com.height, max.y); y += 2, n++)
                        soma += Mathf.Abs(com.GetPixel(x, y).grayscale - sem.GetPixel(x, y).grayscale);
                Verificar("aparece " + elemento.name, n > 0 && soma / n > 0.01f, (soma / Mathf.Max(1, n)).ToString("0.000"));
            }
            Destroy(com);
            Destroy(sem);

            // Fluidez da arte: como era (pixel inteiro, 60 quadros soltos) e como ficou.
            Tema.Usar("Front0001");
            home.Arte.Carregar();
            yield return new WaitForSecondsRealtime(2f);
            foreach (var particulas in home.GetComponentsInChildren<ParticulasHome>())
                particulas.enabled = false;
            foreach (var raio in home.Arte.raios)
                raio.enabled = false;
            foreach (var novo in new[] { false, true })
            {
                home.Sincronizar = novo;
                QualitySettings.vSyncCount = novo ? 1 : 0;
                home.Arte.PixelInteiro(!novo);
                // Trecho do ciclo de 7 s em que a arte anda mais rapido.
                while (Mathf.Repeat(Time.unscaledTime, 7f) > 1f)
                    yield return null;
                yield return new WaitForSecondsRealtime(1f);
                yield return Medir(novo ? "fluidez agora" : "fluidez antes");
            }
            foreach (var particulas in home.GetComponentsInChildren<ParticulasHome>(true))
                particulas.enabled = true;
            foreach (var raio in home.Arte.raios)
                raio.enabled = true;

            // Outros temas na mesma sessao.
            foreach (var nome in new[] { "Front0060", "Front0038", "Front0001" })
            {
                if (!Tema.Usar(nome))
                    continue;
                home.Arte.Carregar();
                yield return new WaitForSecondsRealtime(2f);
                yield return Foto("tema_" + nome);
                home.Acionar(home.Elementos.First(e => e.acao == "abrir_configuracoes"));
                yield return new WaitForSecondsRealtime(1.5f);
                yield return Foto("tema_" + nome + "_config");
                Program.instance.ExitCurrentServant();
                yield return new WaitForSecondsRealtime(1.3f);
            }

            Verificar("sem erros no console", erros == 0, erros + " erro(s)");
            Linha("FIM");
            Application.Quit();
        }

        // Conta em quantos quadros a arte realmente mudou de lugar.
        IEnumerator Medir(string nome)
        {
            var area = new Rect(Screen.width * 0.6f, Screen.height * 0.66f, 200f, 140f);
            var copia = new Texture2D((int)area.width, (int)area.height, TextureFormat.RGB24, false);
            var fim = new WaitForEndOfFrame();
            int quadros = 0, mudou = 0, seguidos = 0, maior = 0;
            uint anterior = 0;
            var inicio = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - inicio < 1.5f)
            {
                yield return fim;
                copia.ReadPixels(area, 0, 0);
                uint soma = 2166136261;
                foreach (var b in copia.GetRawTextureData<byte>())
                    soma = (soma ^ b) * 16777619;
                quadros++;
                if (soma != anterior) { mudou++; seguidos = 0; }
                else maior = Mathf.Max(maior, ++seguidos);
                anterior = soma;
            }
            Destroy(copia);
            var tempo = Time.realtimeSinceStartup - inicio;
            Linha($"{nome}: {quadros / tempo:0} quadros/s, arte em nova posicao {mudou / tempo:0} vezes/s, maior parada {(maior + 1) * tempo / quadros * 1000f:0} ms");
        }

        string ultima;

        void Registrar(string mensagem, string pilha, LogType tipo)
        {
            if (mensagem.StartsWith("[Home] acao "))
                ultima = mensagem.Substring(12);
            if (tipo != LogType.Error && tipo != LogType.Exception)
                return;
            erros++;
            Linha("ERRO " + mensagem + " | " + pilha.Split('\n').FirstOrDefault());
        }

        static ElementoHome Atingido(Vector2 ponto)
        {
            var lista = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = ponto }, lista);
            return lista.Count == 0 ? null : lista[0].gameObject.GetComponentInParent<ElementoHome>();
        }

        IEnumerator Foto(string nome)
        {
            yield return new WaitForEndOfFrame();
            var textura = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(pasta, nome + ".jpg"), textura.EncodeToJPG(88));
            Destroy(textura);
        }

        void Verificar(string nome, bool certo, string detalhe) => Linha($"{(certo ? "OK   " : "FALHA")} {nome}{(string.IsNullOrEmpty(detalhe) ? "" : ": " + detalhe)}");

        void Linha(string texto)
        {
            relatorio.AppendLine(texto);
            File.WriteAllText(Path.Combine(pasta, "relatorio.txt"), relatorio.ToString());
        }
    }
}
