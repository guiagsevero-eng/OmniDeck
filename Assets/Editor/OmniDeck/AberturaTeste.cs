using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OmniDeck.Decks;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace OmniDeck.EditorTools
{
    /// <summary>
    /// OmniDeck &gt; Testar abertura: roda a abertura em modo de jogo, em uma cena vazia, com cartas de exemplo.
    /// Nao gasta moeda, nao mexe na colecao e nao entra no jogo final.
    /// </summary>
    public sealed class AberturaTeste : EditorWindow
    {
        const string Chave = "OmniDeck.AberturaTeste.";
        static readonly string[] Quantos = { "1 pacote", "10 pacotes" };

        [MenuItem("OmniDeck/Testar abertura")]
        static void Janela() => GetWindow<AberturaTeste>("Testar abertura");

        static string Pasta { get => EditorPrefs.GetString(Chave + "pasta"); set => EditorPrefs.SetString(Chave + "pasta", value); }
        static int Quantidade { get => EditorPrefs.GetInt(Chave + "quantidade"); set => EditorPrefs.SetInt(Chave + "quantidade", value); }
        static int Forcada { get => EditorPrefs.GetInt(Chave + "forcada"); set => EditorPrefs.SetInt(Chave + "forcada", value); }
        static float Velocidade { get => EditorPrefs.GetFloat(Chave + "velocidade", 1f); set => EditorPrefs.SetFloat(Chave + "velocidade", value); }
        static bool Calmo { get => EditorPrefs.GetBool(Chave + "calmo"); set => EditorPrefs.SetBool(Chave + "calmo", value); }

        void OnGUI()
        {
            var pecas = AssetDatabase.LoadAssetAtPath<PecasEditor>(EditorDeckBuilder.Pecas);
            using (new EditorGUILayout.HorizontalScope())
            {
                Pasta = EditorGUILayout.TextField("Pacote editor-deck", Pasta);
                if (GUILayout.Button("...", GUILayout.Width(30f)))
                    Pasta = EditorUtility.OpenFolderPanel("Pasta com cartas_exemplo.json", Pasta, "");
            }
            Quantidade = EditorGUILayout.Popup("Quantidade", Quantidade, Quantos);
            Forcada = EditorGUILayout.Popup("Raridade da quinta carta", Forcada, pecas.Economia.raridades.Select(r => r.nome).Prepend("Sorteada").ToArray());
            Velocidade = EditorGUILayout.Slider("Velocidade", Velocidade, 0.1f, 3f);
            Calmo = EditorGUILayout.Toggle("Movimento reduzido", Calmo);
            var pronta = File.Exists(Path.Combine(Pasta ?? "", "cartas_exemplo.json"));
            if (!pronta)
                EditorGUILayout.HelpBox("Escolha a pasta do pacote omnideck-editor-deck. As cartas de exemplo ficam fora do projeto.", MessageType.Info);
            using (new EditorGUI.DisabledScope(!pronta))
            {
                if (GUILayout.Button("Abrir")) Pedir("abrir");
                if (GUILayout.Button("Ver os 10 brilhos")) Pedir("brilhos");
            }
        }

        static void Pedir(string modo)
        {
            SessionState.SetString(Chave + "modo", modo);
            if (EditorApplication.isPlaying)
            {
                Comecar();
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        static void Ouvir() => EditorApplication.playModeStateChanged += estado =>
        {
            if (estado == PlayModeStateChange.EnteredPlayMode && SessionState.GetString(Chave + "modo", "") != "")
                Comecar();
            if (estado == PlayModeStateChange.ExitingPlayMode)
                SessionState.EraseString(Chave + "modo");
        };

        static AberturaPacoteController tela;

        static AberturaPacoteController Cena()
        {
            if (tela != null)
                return tela;
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            var eventos = new GameObject("EventSystem").AddComponent<EventSystem>();
            eventos.gameObject.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            var raiz = Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(EditorDeckBuilder.PacotesPrefab));
            raiz.GetComponent<Canvas>().worldCamera = camera;
            return tela = raiz.GetComponent<PacotesTela>().abertura;
        }

        static void Comecar()
        {
            var modo = SessionState.GetString(Chave + "modo", "");
            var cena = Cena();
            if (modo == "medir")
            {
                Medir(cena);
                return;
            }
            var x = new EditorDeckCapture.Exemplo(Pasta);
            var economia = cena.pecas.Economia;
            var pacote = economia.pacotes[0];
            cena.Velocidade = Velocidade;
            cena.Calmo = Calmo;
            cena.Pediu += (acao, n) => { if (acao == "abrir") Sortear(n); else if (acao != "ver") cena.Fechar(); };
            if (modo == "brilhos")
                cena.Mostruario(pacote, AberturaCapture.Dez(x), x, x);
            else
                Sortear(Quantidade == 0 ? 1 : pacote.abrirVarios);

            void Sortear(int quantos)
            {
                var sorteio = new SorteioPacote(economia, x.Todas, SorteioPacote.AcasoSeguro);
                int semGarantia = 0;
                var pacotes = new List<PacoteAberto>();
                for (var i = 0; i < quantos; i++)
                {
                    var ids = sorteio.Abrir(pacote, ref semGarantia);
                    if (i == 0 && Forcada > 0)
                        ids[ids.Length - 1] = x.Todas.First(c => c.Raridade == economia.raridades[Forcada - 1].id).Id;
                    pacotes.Add(new PacoteAberto(ids.Select(id => new CartaRevelada(id, x.De(id).Raridade, x.Copias(id) == 0, x.Copias(id) + 1)).ToList()));
                }
                cena.Abrir(pacote, pacotes, x, x, 0, 999999);
            }
        }

        // ---------------------------------------------------------------- entrada de verdade e desempenho, sem tela

        /// <summary>Entra em modo de jogo e usa mouse, teclado e controle simulados pelo Input System. Rodar sem -quit.</summary>
        public static void Rodar()
        {
            Pasta = Environment.GetEnvironmentVariable("OMNIDECK_EDITOR_PACOTE");
            SessionState.SetString(Chave + "modo", "medir");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            EditorApplication.isPlaying = true;
        }

        static async void Medir(AberturaPacoteController cena)
        {
            var falhas = 0;
            void Ver(string nome, bool ok, string extra = "")
            {
                if (!ok) falhas++;
                Debug.Log($"[Home] {(ok ? "ok" : "FALHA")} {nome} {extra}");
            }
            var antesFundo = InputSystem.settings.backgroundBehavior;
            var antesEditor = InputSystem.settings.editorInputBehaviorInPlayMode;
            Mouse mouse = null;
            Keyboard teclado = null;
            Gamepad controle = null;
            try
            {
                Application.runInBackground = true;
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                mouse = InputSystem.AddDevice<Mouse>();
                teclado = InputSystem.AddDevice<Keyboard>();
                controle = InputSystem.AddDevice<Gamepad>();
                var x = new EditorDeckCapture.Exemplo(Pasta);
                var pacote = cena.pecas.Economia.pacotes[0];
                void Abrir(int quantos) => cena.Abrir(pacote, AberturaCapture.Pacotes(x, AberturaCapture.Linhas.Take(quantos)), x, x, 0, 11450);
                async Awaitable<bool> Ate(Func<bool> chegou, float segundos)
                {
                    for (var fim = Time.realtimeSinceStartup + segundos; !chegou() && Time.realtimeSinceStartup < fim;)
                        await Awaitable.NextFrameAsync();
                    return chegou();
                }
                async Awaitable Mover(float px, float py)
                {
                    var area = cena.PacoteAtual.Area;
                    var ponto = RectTransformUtility.WorldToScreenPoint(cena.GetComponentInParent<Canvas>().rootCanvas.worldCamera, area.TransformPoint(new Vector3(px - 250f, 360f - py)));
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = ponto });
                    await Awaitable.NextFrameAsync();
                }
                async Awaitable Apertar(Action baixar, Action soltar)
                {
                    baixar();
                    await Awaitable.NextFrameAsync();
                    await Awaitable.NextFrameAsync();
                    soltar();
                    await Awaitable.NextFrameAsync();
                }
                Awaitable Tecla(Key tecla) => Apertar(() => InputSystem.QueueStateEvent(teclado, new KeyboardState(tecla)), () => InputSystem.QueueStateEvent(teclado, new KeyboardState()));
                Awaitable Botao(GamepadButton b) => Apertar(() => InputSystem.QueueStateEvent(controle, new GamepadState(b)), () => InputSystem.QueueStateEvent(controle, new GamepadState()));

                foreach (var (nome, de, ate) in new[] { ("esquerda para direita", -60f, 520f), ("direita para esquerda", 560f, -20f) })
                {
                    Abrir(1);
                    await Ate(() => cena.EsperaToque, 6f);
                    await Mover(de, 118f);
                    for (var i = 0; i <= 20; i++)
                        await Mover(Mathf.Lerp(de, ate, i / 20f), 118f);
                    Ver("mouse sem clicar, " + nome, await Ate(() => cena.Estado >= EstadoAbertura.PackOpening, 5f), cena.Estado.ToString());
                }
                cena.Fechar();

                Abrir(1);
                await Ate(() => cena.EsperaToque, 6f);
                await Tecla(Key.Space);
                Ver("Espaco rasga", await Ate(() => cena.Estado >= EstadoAbertura.PackOpening, 5f), cena.Estado.ToString());
                await Tecla(Key.Escape);
                Ver("Esc pula", await Ate(() => cena.Estado >= EstadoAbertura.CardsEmerging, 3f), cena.Estado.ToString());
                Ver("termina no resumo", await Ate(() => cena.Estado == EstadoAbertura.Finished, 6f), cena.Estado.ToString());

                Abrir(10);
                await Ate(() => cena.EsperaToque, 6f);
                await Botao(GamepadButton.South);
                Ver("controle rasga", await Ate(() => cena.Estado >= EstadoAbertura.PackOpening, 5f), cena.Estado.ToString());

                // Um pacote inteiro e o pulo dos outros nove, medindo cada quadro
                var memoria = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
                var principal = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);
                foreach (var trecho in new[] { "virando", "pulando" })
                {
                    if (trecho == "pulando")
                    {
                        await Ate(() => cena.Estado == EstadoAbertura.ResultPresentation, 30f);
                        await Botao(GamepadButton.East);
                    }
                    var quadros = new List<(double ms, long bytes)>();
                    await Ate(() =>
                    {
                        quadros.Add((principal.LastValue / 1e6, memoria.LastValue));
                        if (trecho == "virando" && cena.Estado == EstadoAbertura.CardReveal) cena.AbrirTodas();
                        return cena.Estado == (trecho == "virando" ? EstadoAbertura.ResultPresentation : EstadoAbertura.Finished);
                    }, 40f);
                    var ms = quadros.Select(q => q.ms).OrderBy(v => v).ToList();
                    var bytes = quadros.Select(q => q.bytes).OrderBy(v => v).ToList();
                    Debug.Log($"[Home] {trecho}: {quadros.Count} quadros, linha principal mediana {ms[ms.Count / 2]:0.0} ms, 99% ate {ms[(int)(ms.Count * 0.99)]:0.0} ms; memoria por quadro mediana {bytes[bytes.Count / 2]} B, 90% ate {bytes[(int)(bytes.Count * 0.9)]} B");
                }
                Ver("controle pula ate o resumo", cena.Estado == EstadoAbertura.Finished && cena.Cartas.Count(c => c.Visivel && c.Aberta) == 50, cena.Estado.ToString());
                memoria.Dispose();
                principal.Dispose();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                falhas++;
            }
            finally
            {
                InputSystem.settings.backgroundBehavior = antesFundo;
                InputSystem.settings.editorInputBehaviorInPlayMode = antesEditor;
                foreach (var aparelho in new InputDevice[] { mouse, teclado, controle })
                    if (aparelho != null)
                        InputSystem.RemoveDevice(aparelho);
            }
            Debug.Log($"[Home] entrada de verdade: {falhas} falhas");
            SessionState.EraseString(Chave + "modo");
            if (Application.isBatchMode)
                EditorApplication.Exit(falhas);
        }
    }
}
