using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using MDPro3.YGOSharp;
using UnityEngine.EventSystems;
using UnityEngine.AddressableAssets;
using MDPro3.Net;
using MDPro3.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace MDPro3
{
    public class Program : MonoBehaviour
    {
        public bool controlBool;
        public bool controlBool2;

        [Header("Public References")]
        public Transform container_3D;
        public Transform container_2D;
        public CardRenderer cardRenderer;

        [Header("Manager")]
        public CameraManager camera_;
        public UIManager ui_;
        public BackgroundManager background_;
        public AudioManager audio_;
        public TextureManager texture_;
        public MessageManager message_;
        public TimelineManager timeline_;
        public NewsManager news_;

        [Header("Servants")]
        public Menu menu;
        public Solo solo;
        public Online online;
        public SelectPuzzle puzzle;
        public SelectReplay replay;
        public MonsterCutin cutin;
        public MateView mate;
        public SelectDeck selectDeck;
        public Setting setting;
        public Appearance appearance;
        public SelectCharacter character;
        public OcgCore ocgcore;
        public Room room;
        public EditDeck editDeck;
        public DeckEditor deckEditor;
        public OnlineDeckViewer onlineDeckViewer;

        [Header("SidePanels")]

        [HideInInspector]
        public Servant currentServant;
        [HideInInspector]
        public Servant currentSubServant;
        [HideInInspector] public OmniDeck.Economia.TelaLoja loja;
        [HideInInspector] public OmniDeck.Decks.TelaEditorDeck editorOmni;
        [HideInInspector] public OmniDeck.Confronto.TelaContraIA contraIA;
        [HideInInspector] public OmniDeck.Online.TelaOnline salas;
        [HideInInspector] public OmniDeck.Economia.TelaMissoes missoes;
        [HideInInspector] public OmniDeck.Perfil.TelaPerfil perfil;
        [HideInInspector] public OmniDeck.Perfil.TelaPersonagem personagem;
        [HideInInspector] public OmniDeck.Economia.TelaColecao colecao;
        [HideInInspector]
        public int depth;

        #region Const
        public static bool Running = true;
        public const string artPath = "Picture/Art/";
        public const string altArtPath = "Picture/Art2/";
        public const string cardPicPath = "Picture/CardGenerated/";
        public const string closeupPath = "Picture/Closeup/";
        public const string dataPath = "Data/";
        public const string localesPath = "Data/locales/";
        public const string configPath = "Data/config.conf";
        public const string lflistPath = "Data/Banlists/lflist_merged.conf";
        public static string deckPath = "Deck/"; // Conta.Iniciar aponta para a pasta da conta
        public const string expansionsPath = "Expansions/";
        public const string puzzlePath = "Puzzle/";
        public static string replayPath = "Replay/"; // idem
        public const string diyPath = "Picture/DIY/";
        public const string slash = "/";
        public const string ydkExpansion = ".ydk";
        public const string pngExpansion = ".png";
        public const string jpgExpansion = ".jpg";
        public const string yrpExpansion = ".yrp";
        public const string yrp3dExpansion = ".yrp3d";
        #endregion

        #region Initializement

        public static Program instance;
        public static Items items;

        List<Manager> managers = new List<Manager>();
        List<Servant> servants = new List<Servant>();

        void Initialize()
        {
            if (!Directory.Exists(dataPath))
                Directory.CreateDirectory(dataPath);
            Config.Initialize(configPath);

            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            if (items != null)
                InitializeRest();
            else
            {
                var handle = Addressables.LoadAssetAsync<Items>("Items");
                handle.Completed += (result) =>
                {
                    items = result.Result;
                    InitializeRest();
                };
            }
        }

        void InitializeRest()
        {
            OmniDeck.UI.Tema.Garantir();
            OmniDeck.UI.TemaVarredura.Iniciar(gameObject);
            ZipHelper.Initialize();
            items.Initialize();
            OmniDeck.Economia.Conta.Iniciar();
            BanlistManager.Initialize();
            InitializeAllManagers();
            OmniDeck.Economia.Conta.SepararArtes(); // precisa do banco de cartas, que os managers carregam
            InitializeAllServants();
            ReadParams();
            OmniDeck.UI.HomeAutoTeste.IniciarSePedido();
            OmniDeck.Economia.EconomiaAutoTeste.IniciarSePedido();

            //VoiceHelper.ExportAllCardsNotFound();
        }

        public static bool exitOnReturn = false;
        void ReadParams()
        {
            var args = Environment.GetCommandLineArgs();
            //args = new string[2]
            //{
            //    //"-r",
            //    //"TURN023"

            //    //"-s",
            //    //"6ace for win!"

            //    "-d",
            //    "LL铁兽",

            //    //"-n",
            //    //"赤子奈落",

            //    //"-h",
            //    //"mygo.superpre.pro",
            //    //"-p",
            //    //"888",
            //    //"-w",
            //    //"M#1008611",
            //    //"-j"
            //};

            string nick = null;
            string host = null;
            string port = null;
            string password = null;
            string deck = null;
            string replay = null;
            string puzzle = null;
            var join = false;
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i].ToLower() == "-n" && args.Length > i + 1)
                {
                    nick = args[++i];
                    if (!OmniDeck.Perfil.PerfilDoJogador.TemNome)
                        Config.Set("DuelPlayerName0", nick);
                    Config.Save();
                }

                if (args[i].ToLower() == "-h" && args.Length > i + 1) 
                    host = args[++i];
                if (args[i].ToLower() == "-p" && args.Length > i + 1) 
                    port = args[++i];
                if (args[i].ToLower() == "-w" && args.Length > i + 1)
                    password = args[++i];
                if (args[i].ToLower() == "-d" && args.Length > i + 1)
                    deck = args[++i];
                if (args[i].ToLower() == "-r" && args.Length > i + 1)
                    replay = args[++i];
                if (args[i].ToLower() == "-s" && args.Length > i + 1)
                    puzzle = args[++i];

                if (args[i].ToLower() == "-j")
                {
                    join = true;
                    Config.Set("DeckInUse", deck);
                    Config.Save();
                }
            }

            if (join)
            {
                online.KF_OnlineGame(nick, host, port, password);
                exitOnReturn = true;
            }
            else if (deck != null)
            {
                Config.Set("DeckInUse", deck);
                editorOmni.Abrir();
                exitOnReturn = true;
            }
            else if (replay != null)
            {
                this.replay.KF_Replay(replay);
                exitOnReturn = true;
            }
            else if (puzzle != null)
            {
                this.puzzle.StartPuzzle(puzzlePath + puzzle);
                exitOnReturn = true;
            }
        }

        public void InitializeForDataChange()
        {
            ZipHelper.Initialize();
            BanlistManager.Initialize();
            StringHelper.Initialize();
            CardsManager.Initialize();
        }

        private void InitializeAllManagers()
        {
            managers.Add(texture_);
            managers.Add(ui_);
            managers.Add(camera_);
            managers.Add(audio_);
            managers.Add(timeline_);
            managers.Add(background_);
            managers.Add(message_);

            foreach (Manager manager in managers)
                manager.Initialize();
        }
        private void InitializeAllServants()
        {
            servants.Add(setting);
            servants.Add(menu);
            servants.Add(solo);
            servants.Add(online);
            servants.Add(puzzle);
            servants.Add(replay);
            servants.Add(cutin);
            servants.Add(mate);
            servants.Add(selectDeck);
            servants.Add(appearance);
            servants.Add(character);
            servants.Add(ocgcore);
            servants.Add(room);
            servants.Add(editDeck);
            servants.Add(deckEditor);
            servants.Add(onlineDeckViewer);
            servants.Add(loja = OmniDeck.Economia.TelaBase.Criar<OmniDeck.Economia.TelaLoja>("Loja"));
            servants.Add(missoes = OmniDeck.Economia.TelaBase.Criar<OmniDeck.Economia.TelaMissoes>("Missoes"));
            servants.Add(colecao = OmniDeck.Economia.TelaBase.Criar<OmniDeck.Economia.TelaColecao>("Colecao"));
            servants.Add(editorOmni = OmniDeck.Decks.TelaEditorDeck.Criar());
            servants.Add(contraIA = OmniDeck.Confronto.TelaContraIA.Criar());
            servants.Add(personagem = OmniDeck.Economia.TelaBase.Criar<OmniDeck.Perfil.TelaPersonagem>("Personagem"));
            servants.Add(perfil = OmniDeck.Economia.TelaBase.Criar<OmniDeck.Perfil.TelaPerfil>("Perfil"));
            servants.Add(salas = OmniDeck.Economia.TelaBase.Criar<OmniDeck.Online.TelaOnline>("Salas"));
            foreach (Servant servant in servants)
                servant.Initialize();
        }

        #endregion

        #region MonoBehaviors

        public const string tempFolder = "TempFolder/";
        public const string rootWindows64 = "StandaloneWindows64/";
        public const string rootAndroid = "Android/";
        public static string root = rootWindows64;

        void Awake()
        {
#if UNITY_ANDROID
            root = rootAndroid;
#endif
            PrepararRecursos();
            instance = this;
            Initialize();
        }

        /// <summary>Acha a pasta de recursos e abre os pacotes comuns. A tela de entrada chama antes de existir Program.</summary>
        public static void PrepararRecursos()
        {
#if !UNITY_ANDROID && !UNITY_EDITOR
            root = FindResourceRoot();
#endif
            BuiltInBundles.Initialize();
        }

        // Pacotes ao lado dos dados do jogo ou na pasta local de recursos do projeto.
        static string FindResourceRoot()
        {
            var candidates = new[]
            {
                Path.Combine(Application.dataPath, rootWindows64),
                Path.Combine(Application.dataPath, "..", "..", "resources", rootWindows64)
            };
            foreach (var candidate in candidates)
                if (Directory.Exists(candidate))
                    return Path.GetFullPath(candidate).Replace('\\', '/');
            Debug.LogError("[OmniDeck] Pasta de recursos nao encontrada: " + string.Join(" | ", candidates));
            return candidates[0];
        }

        public float timeScale
        {
            get 
            { 
                return m_timeScale;
            }
            set 
            {
                m_timeScale = value;
                Time.timeScale = value;
            }
        }
        float m_timeScale = 1f;
#if UNITY_EDITOR
        public float timeScaleForEdit = 1;
#endif

        void Update()
        {
            TcpHelper.PerFrameFunction();
            foreach (Manager manager in managers) 
                manager.PerFrameFunction();
            foreach (Servant servant in servants) 
                servant.PerFrameFunction();

#if UNITY_EDITOR
            timeScale = timeScaleForEdit;
#endif
        }

        public void UnloadUnusedAssets()
        {
            if (gc == null)
            {
                gc = UnloadUnusedAssetsAsync();
                StartCoroutine(gc);
            }
        }
        IEnumerator gc;
        IEnumerator UnloadUnusedAssetsAsync()
        {
            var unload = Resources.UnloadUnusedAssets();
            while (!unload.isDone)
                yield return null;
            gc = null;
        }

        public static bool noAccess = false;

        #endregion

        #region Tools
        public static int TimePassed()
        {
            return (int)(Time.time * 1000f);
        }

        public void ShiftToServant(Servant servant)
        {
            currentServant = servant;
            foreach (var ser in servants)
                if (ser != servant)
                    ser.Hide(servant.depth);
            foreach (var ser in servants)
                if (ser == servant)
                    ser.Show(depth);
            depth = servant.depth;
        }
        public void ShowSubServant(Servant servant)
        {
            if (currentSubServant == null)
            {
                servant.Show(0);
                currentSubServant = servant;
            }
            else
            {
                currentSubServant.Hide(servant.depth);
                servant.Show(currentSubServant.depth);
                currentSubServant = servant;
            }
        }

        public void ExitCurrentServant()
        {
            if (currentSubServant != null)
                currentSubServant.OnReturn();
            else
            {
                if(currentServant == null)
                {
                    foreach(var servant in  servants)
                        if (servant.showing)
                        {
                            currentServant = servant;
                            break;
                        }
                }
                if (currentServant == null)
                {
                    foreach (var servant in servants)
                        if (servant.showing)
                        {
                            currentServant = servant;
                            break;
                        }
                    if(currentServant == null)
                        currentServant = online;
                }
                currentServant.OnReturn();
            }
        }

        public void ExitDuel()
        {
            currentSubServant.OnReturn();
            currentServant.OnReturn();
        }

        #endregion

        #region System
        private void OnApplicationQuit()
        {
            Running = false;
            Config.Save();
            ClearCache();
            try
            {
                TcpHelper.tcpClient.Close();
            }
            catch { }
            TcpHelper.tcpClient = null;
            YgoServer.StopServerAndWait(1000);
            OmniDeck.Online.Nuvem.Desligar();
            ZipHelper.Dispose();
            MyCard.CloseAthleticWatchListWebSocket();
        }

        private void ClearCache()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            AndroidJavaObject currentActivity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
            AndroidJavaObject cacheDir = currentActivity.Call<AndroidJavaObject>("getCacheDir");
            string cachePath = cacheDir.Call<string>("getAbsolutePath");
            Tools.ClearDirectoryRecursively(new DirectoryInfo(cachePath));
#else
            if (Directory.Exists(tempFolder))
                Directory.Delete(tempFolder, true);
#endif
        }

        public static void GameQuit()
        {
#if UNITY_EDITOR
            EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
        #endregion
    }
}
