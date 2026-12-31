using DG.Tweening;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.UI;
using MDPro3.YGOSharp;
using MDPro3.UI;
using MDPro3.Net;
using TMPro;
using UnityEngine.EventSystems;
using MDPro3.UI.PropertyOverrider;
using SFB;

namespace MDPro3
{
    public class SelectDeck : Servant
    {
        [Header("SelectDeck")]
        public TMP_InputField inputField;

        public SuperScrollView superScrollView;
        public Dictionary<string, Deck> decks = new Dictionary<string, Deck>();

        [HideInInspector] public SelectionToggle_Deck lastSelectedDeckItem;

        public enum Condition
        {
            ForEdit,
            ForDuel,
            ForSolo,
            MyCard
        }
        public static Condition condition = Condition.ForEdit;
        public void SwitchCondition(Condition condition)
        {
            SelectDeck.condition = condition;
            var btnOnline = Manager.GetElement("ButtonOnline");
            var title = Manager.GetElement<TextMeshProUGUI>("TextTitle");
            switch (condition)
            {
                case Condition.ForEdit:
                    returnServant = Program.instance.menu;
                    btnOnline.SetActive(true);
                    title.text = InterString.Get("编辑卡组");
                    break;
                case Condition.ForDuel:
                    returnServant = Program.instance.room;
                    btnOnline.SetActive(false);
                    title.text = InterString.Get("选择卡组");
                    break;
                case Condition.ForSolo:
                    returnServant = Program.instance.solo;
                    btnOnline.SetActive(false);
                    title.text = InterString.Get("选择卡组");
                    break;
                case Condition.MyCard:
                    returnServant = Program.instance.online;
                    btnOnline.SetActive(false);
                    title.text = InterString.Get("选择卡组");
                    break;
            }
        }

        #region Servant
        public override void Initialize()
        {
            showLine = true;
            depth = 3;
            base.Initialize();
            inputField.onEndEdit.AddListener(Print);
            botaoImportar = CriarBotao("ButtonOnline", "ButtonImportar", "Importar", OnImportar);
            botaoExportar = CriarBotao("ButtonOnline", "ButtonExportar", "Exportar", OnExportar);
            botaoExcluir = CriarBotao("ButtonDeleteConfirm", "ButtonExcluir", "Excluir", OnDelete); // vermelho
            Estreitar(Manager.GetElement("ButtonOnline"));
            SwitchCondition(Condition.ForEdit);
            transform.GetChild(0).gameObject.SetActive(false);
        }
        public override void OnExit()
        {
            if (Program.exitOnReturn)
                Program.GameQuit();
            else
                Program.instance.ShiftToServant(returnServant);
        }
        protected override void ApplyShowArrangement(int preDepth)
        {
            base.ApplyShowArrangement(preDepth);
            if (condition == Condition.ForEdit)
                _ = OmniDeck.Decks.TelaEditorDeck.Preparar();
            RefreshList();
            ShowDefaultButtons();
        }
        protected override void ApplyHideArrangement(int preDepth)
        {
            base.ApplyHideArrangement(preDepth);
            Config.Save();
            DOTween.To(v => { }, 0, 0, transitionTime * 0.9f).OnComplete(() =>
            {
                Manager.GetElement<SelectionToggle>("ButtonPickupCard").SetToggleOff();
                superScrollView.Clear();
            });
        }
        public override void PerFrameFunction()
        {
            if (!showing) return;
            if (NeedResponseInput())
            {

                if (UserInput.WasLeftStickPressed)
                    Manager.GetElement<SelectionToggle>("ButtonPickupCard").SwitchToggle();

                if (UserInput.WasGamepadButtonWestPressed)
                {
                    AudioManager.PlaySE("SE_MENU_SELECT_01");
                    if (Manager.GetElement("ButtonOnline").activeSelf)
                    {
                        OnOnlineDeckView();
                    }
                    else
                    {
                        OnDeleteConfirm();
                    }
                }
                if (UserInput.WasGamepadButtonNorthPressed)
                {
                    AudioManager.PlaySE("SE_MENU_SELECT_01");
                    inputField.ActivateInputField();
                }
                if (UserInput.WasRightShoulderPressed)
                {
                    if (Manager.GetElement("ButtonOnline").activeSelf)
                    {
                        AudioManager.PlaySE("SE_MENU_SELECT_01");
                        OnDelete();
                    }
                }
                if (UserInput.MouseRightDown || UserInput.WasCancelPressed)
                {
                    if (Manager.GetElement("ButtonOnline").activeSelf)
                        OnReturn();
                    else
                    {
                        AudioManager.PlaySE("SE_MENU_CANCEL");
                        OnDeleteCancel();
                    }
                }
            }
        }
        public override void SelectLastSelectable()
        {
            EventSystem.current.SetSelectedGameObject(lastSelectedDeckItem.gameObject);
        }
        protected override bool NeedResponseInput()
        {
            if (inputField.isFocused)
                return false;
            if(buttonLayoutSwitching) 
                return false;
            return base.NeedResponseInput();
        }
        #endregion

        public void SelectLastDeckItem()
        {
            UserInput.NextSelectionIsAxis = true;
            SelectLastSelectable();
        }

        public void RefreshList()
        {
            if (!showing)
                return;

            decks.Clear();
            ShowDefaultButtons();
            Manager.GetElement<SelectionToggle>("ButtonPickupCard").SetToggleOff();

            bool debug = false;

#if UNITY_EDITOR
            debug = true;
#endif

            if(condition == Condition.MyCard && debug)
            {
                foreach (var d in OnlineDeck.decks)
                {
                    if (d.isDelete)
                        continue;
                    if (decks.ContainsKey(d.deckName))
                    {
                        int avoid = 2;
                        while (decks.ContainsKey(d.deckName + $" ({avoid})"))
                            avoid++;
                        d.deckName += $" ({avoid})";
                    }
                    decks.Add(d.deckName, new Deck(d.deckYdk, d.deckId));
                }

                var configDeck = Config.Get("DeckInUse", "");
                if (decks.ContainsKey(configDeck))
                {
                    var deck = decks[configDeck];
                    decks.Remove(configDeck);
                    var newDecks = new Dictionary<string, Deck>();
                    newDecks[configDeck] = deck;
                    foreach(var d in decks)
                        newDecks.Add(d.Key, d.Value);
                    decks = newDecks;
                }
            }
            else
            {
                if (!Directory.Exists(Program.deckPath))
                    Directory.CreateDirectory(Program.deckPath);
                var files = Directory.GetFiles(Program.deckPath, "*.ydk");
                var lidos = files.Select(file => (nome: Path.GetFileNameWithoutExtension(file), deck: new Deck(file))).ToList();
                foreach (var (nome, deck) in OmniDeck.Decks.OrdemDosDecks.Ordenar(lidos, d => d.nome, d => OmniDeck.Economia.Colecao.Pendencia(d.deck) == null))
                    decks.Add(nome, deck);
            }
            Print(inputField.text);
        }

        /// <summary>Por que este deck ainda nao pode duelar. Nulo quando pode.</summary>
        public string Pendencia(string nome) => decks.TryGetValue(nome, out var deck) ? OmniDeck.Economia.Colecao.Pendencia(deck) : null;

        public void Print(string search = "")
        {
            ExitDeleteDeck();

            superScrollView?.Clear();

            var handle = Addressables.LoadAssetAsync<GameObject>("ItemDeck");
            handle.Completed += (result) =>
            {
                var itemWidth = PropertyOverrider.NeedMobileLayout() ? 336f : 260f;
                var itemHeight = PropertyOverrider.NeedMobileLayout() ? 300f : 232f;
                var space = PropertyOverrider.NeedMobileLayout() ? 30f : 24f;
                var bottomPadding = (PropertyOverrider.NeedMobileLayout() ? 196f : 150f) - space;
                superScrollView = new SuperScrollView(
                    -1,
                    itemWidth + space,
                    itemHeight + space,
                    10,
                    bottomPadding,
                    result.Result,
                    ItemOnListRefresh,
                    Manager.GetElement<ScrollRect>("ScrollRect"));
                List<string[]> tasks = new() { new string[7] { string.Empty, "0", "0", "0", "0", "0", "0" } };
                foreach (var deck in decks)
                {
                    if (!deck.Key.Contains(search))
                        continue;
                    var task = new string[8]
                    {
                        deck.Key,
                        deck.Value.Case.ToString(),
                        "0", "0", "0",
                        deck.Value.Protector.ToString(),
                        "0",//For Delete
                        deck.Value.deckId
                    };
                    if (deck.Value.Pickup.Count > 0)
                        task[2] = deck.Value.Pickup[0].ToString();
                    if (deck.Value.Pickup.Count > 1)
                        task[3] = deck.Value.Pickup[1].ToString();
                    if (deck.Value.Pickup.Count > 2)
                        task[4] = deck.Value.Pickup[2].ToString();
                    tasks.Add(task);
                }
                superScrollView.Print(tasks);
                lastSelectedDeckItem = superScrollView.items[0].gameObject.GetComponent<SelectionToggle_Deck>();
                if (Cursor.lockState == CursorLockMode.Locked)
                    SelectLastSelectable();
                Manager.GetElement<TextMeshProUGUI>("TextDeckNumValue").text = (superScrollView.items.Count - 1).ToString();
            };
        }

        void ItemOnListRefresh(string[] task, GameObject item)
        {
            var handler = item.GetComponent<SelectionToggle_Deck>();
            handler.deckName = task[0];
            handler.deckCase = int.Parse(task[1]);
            handler.card0 = int.Parse(task[2]);
            handler.card1 = int.Parse(task[3]);
            handler.card2 = int.Parse(task[4]);
            handler.protector = task[5];
            handler.isOn = task[6] != "0";
            handler.Refresh();
        }

        public bool PickupShowing
        {
            get { return m_pickupShowing; }
            set
            {
                m_pickupShowing = value;
                DeckHover();
            }
        }
        private bool m_pickupShowing = false;
        public void DeckHover()
        {
            if (superScrollView == null)
                return;

            foreach (var item in superScrollView.items)
            {
                if(item.gameObject == null)
                    continue;
                var handler = item.gameObject.GetComponent<SelectionToggle_Deck>();

                if(PickupShowing)
                    handler.ShowPickup(true);
                else
                    handler.HidePickup(true);
            }
        }

        /// <summary>Abre o editor com um deck vazio. Nada e gravado ate o jogador salvar com um nome.</summary>
        public void DeckCreate()
        {
            ExitDeleteDeck();
            Program.instance.editorOmni.AbrirNovo();
        }

        #region Importar e exportar

        private static readonly ExtensionFilter[] ydk = { new ExtensionFilter("YDK", "ydk") };
        private SelectionButton botaoImportar, botaoExportar, botaoExcluir;
        private bool exportando, duplicando;

        // O tamanho de sempre foi feito para dois botoes. Com quatro, o ultimo saia da tela.
        private static void Estreitar(GameObject botao)
        {
            var medida = botao.AddComponent<LayoutElement>();
            (medida.minWidth, medida.preferredWidth, medida.layoutPriority) = (300f, 300f, 10);
        }

        // Botoes com texto, no mesmo desenho de um que ja existe ali.
        private SelectionButton CriarBotao(string de, string nome, string rotulo, UnityEngine.Events.UnityAction acao)
        {
            var modelo = Manager.GetElement(de);
            var objeto = Instantiate(modelo, modelo.transform.parent, false);
            objeto.name = nome;
            objeto.transform.SetSiblingIndex(Manager.GetElement("ButtonDelete").transform.GetSiblingIndex());
            var atalho = objeto.transform.Find("ShortcutIcon");
            if (atalho != null)
                Destroy(atalho.gameObject);
            var botao = objeto.GetComponent<SelectionButton>();
            objeto.GetComponent<Button>().onClick = new Button.ButtonClickedEvent();
            botao.SetClickEvent(acao);
            botao.SetButtonText(InterString.Get(rotulo));
            Estreitar(objeto);
            return botao;
        }

        public void OnImportar()
        {
            if (buttonLayoutSwitching) return;
            var arquivo = InterString.Get("Arquivo .ydk");
            var lista = InterString.Get("Lista de nomes ou código");
            var copia = InterString.Get("Duplicar um deck meu");
            UIManager.ShowPopupSelection(new List<string> { InterString.Get("Importar deck"), string.Empty, arquivo, lista, copia }, () =>
            {
                var escolha = EventSystem.current.currentSelectedGameObject.GetComponent<SelectionButton>().GetButtonText();
                // Espera a janela sair antes de trocar de tela.
                DOTween.To(v => { }, 0, 0, transitionTime + 0.1f).OnComplete(() =>
                {
                    var editor = Program.instance.editorOmni;
                    if (escolha == copia)
                        OnDuplicar();
                    else if (escolha == lista)
                        editor.AbrirNovo(editor.PedirLista);
                    else
                        StandaloneFileBrowser.OpenFilePanelAsync(InterString.Get("Importar .ydk"), string.Empty, ydk, true, caminhos =>
                        {
                            caminhos = caminhos?.Where(c => !string.IsNullOrEmpty(c)).ToArray();
                            if (!showing || caminhos == null || caminhos.Length == 0)
                                return;
                            // Um abre no editor para conferir. Varios entram direto na lista.
                            if (caminhos.Length == 1)
                                editor.AbrirNovo(() => editor.Importar(caminhos[0]));
                            else
                                StartCoroutine(ImportarVarios(caminhos));
                        });
                });
            });
        }

        public IEnumerator ImportarVarios(string[] caminhos)
        {
            var banco = OmniDeck.Decks.BancoDoJogo.Obter();
            while (!banco.IsCompleted)
                yield return null;
            if (banco.IsFaulted)
            {
                Debug.LogException(banco.Exception);
                MessageManager.Toast(InterString.Get("Não foi possível ler as cartas do jogo."));
                yield break;
            }
            var feito = OmniDeck.Decks.PastaDeDecks.Importar(caminhos, banco.Result);
            RefreshList();
            var resumo = InterString.Get("[?] decks importados.", feito.Feitos.Count.ToString());
            if (feito.Recusados.Count + feito.Incompletos.Count == 0)
            {
                MessageManager.Toast(resumo);
                yield break;
            }
            string Lista(IEnumerable<string> linhas, int quantas) => string.Join("\r\n", linhas.Take(12)) + (quantas > 12 ? "\r\n..." : string.Empty);
            if (feito.Incompletos.Count > 0)
                resumo += "\r\n\r\n" + InterString.Get("Com cartas que o jogo não conhece:") + "\r\n" + Lista(feito.Incompletos.Select(i => $"{i.deck} ({i.quantos})"), feito.Incompletos.Count);
            if (feito.Recusados.Count > 0)
                resumo += "\r\n\r\n" + InterString.Get("Não são decks ou não abriram:") + "\r\n" + Lista(feito.Recusados, feito.Recusados.Count);
            UIManager.ShowPopupText(new List<string> { InterString.Get("Importar deck"), resumo });
        }

        public void OnExportar()
        {
            if (buttonLayoutSwitching) return;
            exportando = true;
            duplicando = false;
            SwitchButtonLayouts(false);
        }

        public void OnDuplicar()
        {
            if (buttonLayoutSwitching) return;
            exportando = false;
            duplicando = true;
            SwitchButtonLayouts(false);
        }

        private void Duplicar(List<string> nomes)
        {
            var feitos = OmniDeck.Decks.PastaDeDecks.Duplicar(nomes);
            MessageManager.Toast(feitos < nomes.Count ? InterString.Get("Não foi possível gravar nesse lugar.") : feitos == 1 ? InterString.Get("Deck duplicado.") : InterString.Get("[?] decks duplicados.", feitos.ToString()));
            RefreshList();
            if (showing)
                ExitDeleteDeck(true);
        }

        private void Exportar(List<string> nomes)
        {
            if (nomes.Count == 1)
                StandaloneFileBrowser.SaveFilePanelAsync(InterString.Get("Exportar .ydk"), string.Empty, nomes[0], ydk, caminho =>
                {
                    if (!string.IsNullOrEmpty(caminho))
                        GravarExportados(nomes, _ => caminho);
                });
            else
                StandaloneFileBrowser.OpenFolderPanelAsync(InterString.Get("Pasta para os decks"), string.Empty, false, pastas =>
                {
                    if (pastas == null || pastas.Length == 0 || string.IsNullOrEmpty(pastas[0]))
                        return;
                    GravarExportados(nomes, nome =>
                    {
                        // Na pasta escolhida pode haver outro arquivo com o nome: ele fica como esta.
                        var livre = Path.Combine(pastas[0], nome + Program.ydkExpansion);
                        for (var i = 2; File.Exists(livre); i++)
                            livre = Path.Combine(pastas[0], $"{nome} ({i}){Program.ydkExpansion}");
                        return livre;
                    });
                });
        }

        private void GravarExportados(List<string> nomes, Func<string, string> destino)
        {
            try
            {
                foreach (var nome in nomes)
                    OmniDeck.Decks.PastaDeDecks.Exportar(nome, destino(nome));
                MessageManager.Toast(nomes.Count == 1 ? InterString.Get("Deck exportado.") : InterString.Get("[?] decks exportados.", nomes.Count.ToString()));
            }
            catch (Exception erro) when (erro is IOException || erro is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Decks] exportar: " + erro.Message);
                MessageManager.Toast(InterString.Get("Não foi possível gravar nesse lugar."));
            }
            if (showing)
                ExitDeleteDeck(true);
        }

        #endregion

        public void OnOnlineDeckView()
        {
            Program.instance.ShiftToServant(Program.instance.onlineDeckViewer);
        }

        public void OnShowPickup()
        {
            PickupShowing = true;
        }

        public void OnHidePickup()
        {
            PickupShowing = false;
        }


        #region Delete Deck
        public void OnDelete()
        {
            if(buttonLayoutSwitching) return;
            exportando = duplicando = false;
            SwitchButtonLayouts(false);
        }
        public void OnDeleteCancel()
        {
            if (buttonLayoutSwitching) return;
            SwitchButtonLayouts(true);
            foreach (var item in superScrollView.items)
            {
                if (item.gameObject == null)
                    continue;
                item.gameObject.GetComponent<SelectionToggle_Deck>().HideToggle();
            }
        }
        public void OnDeleteConfirm()
        {
            if (buttonLayoutSwitching) return;

            var nomes = superScrollView.items.Skip(1).Where(item => item.args[6] != "0").Select(item => item.args[0]).ToList();
            if (nomes.Count == 0)
            {
                MessageManager.Toast(InterString.Get("Escolha um deck."));
                return;
            }
            if (duplicando)
            {
                Duplicar(nomes);
                return;
            }
            if (exportando)
            {
                Exportar(nomes);
                return;
            }
            UIManager.ShowPopupYesOrNo(new List<string>
            {
                nomes.Count == 1 ? InterString.Get("Excluir o deck?") : InterString.Get("Excluir [?] decks?", nomes.Count.ToString()),
                string.Join("\r\n", nomes.Take(8)) + (nomes.Count > 8 ? "\r\n..." : string.Empty) + "\r\n" + InterString.Get("Não dá para desfazer."),
                InterString.Get("Excluir"),
                InterString.Get("Cancelar")
            }, () => Excluir(nomes), null);
        }
        public void Excluir(List<string> nomes)
        {
            if (OmniDeck.Decks.PastaDeDecks.Excluir(nomes) < nomes.Count)
                MessageManager.Toast(InterString.Get("Não foi possível excluir todos os decks."));
            RefreshList();
        }
        private void ExitDeleteDeck(bool needSwitch = false)
        {
            if(superScrollView == null || superScrollView.items == null)
                return;

            foreach (var item in superScrollView.items)
                item.args[6] = "0";
            foreach (var item in superScrollView.items)
            {
                if (item.gameObject == null)
                    continue;
                item.gameObject.GetComponent<SelectionToggle_Deck>().HideToggle();
            }

            buttonLayoutSwitching = true;

            if(needSwitch)
            {
                var header = Manager.GetElement<RectTransform>("Header");
                var footer = Manager.GetElement<RectTransform>("Footer");
                UIManager.HideExitButton(0.2f);

                DOTween.Sequence()
                    .Append(header.DOAnchorPosY(PropertyOverrider.NeedMobileLayout() ? 130f : 120f, 0.2f).OnComplete(() =>
                    {
                        ShowDefaultButtons();
                        UIManager.ShowExitButton(0.3f, Ease.OutQuart);
                    }))
                    .Append(header.DOAnchorPosY(0f, 0.3f).SetEase(Ease.OutQuart));

                DOTween.Sequence()
                    .Append(footer.DOAnchorPosY(PropertyOverrider.NeedMobileLayout() ? -186f : -140f, 0.2f))
                    .Append(footer.DOAnchorPosY(0f, 0.3f).SetEase(Ease.OutQuart)).OnComplete(() =>
                    {
                        buttonLayoutSwitching = false;
                    });
            }
            else
            {
                ShowDefaultButtons();
                buttonLayoutSwitching = false;
            }
        }

        private bool buttonLayoutSwitching;
        private void SwitchButtonLayouts(bool showDefault)
        {
            buttonLayoutSwitching = true;

            var header = Manager.GetElement<RectTransform>("Header");
            var footer = Manager.GetElement<RectTransform>("Footer");
            UIManager.HideExitButton(0.2f);

            DOTween.Sequence()
                .Append(header.DOAnchorPosY(PropertyOverrider.NeedMobileLayout() ? 130f : 120f, 0.2f).OnComplete(() =>
                {
                    if (showDefault)
                        ShowDefaultButtons();
                    else
                        ShowDeleteButtons();
                    UIManager.ShowExitButton(0.3f, Ease.OutQuart);
                    if (!showDefault)
                        foreach (var item in superScrollView.items)
                        {
                            if (item.gameObject == null)
                                continue;
                            item.gameObject.GetComponent<SelectionToggle_Deck>().ShowToggle();
                        }
                }))
                .Append(header.DOAnchorPosY(0f, 0.3f).SetEase(Ease.OutQuart));

            DOTween.Sequence()
                .Append(footer.DOAnchorPosY(PropertyOverrider.NeedMobileLayout() ? -186f : -140f, 0.2f))
                .Append(footer.DOAnchorPosY(0f, 0.3f).SetEase(Ease.OutQuart)).OnComplete(() =>
                {
                    buttonLayoutSwitching = false;
                });
        }
        private void ShowDefaultButtons()
        {
            // Na escolha de deck para jogar ficam so os botoes de sempre.
            var editando = condition == Condition.ForEdit;
            foreach (var botao in new[] { botaoImportar, botaoExportar, botaoExcluir })
                botao.gameObject.SetActive(editando);
            Manager.GetElement("ButtonDelete").SetActive(!editando);
            Manager.GetElement("ButtonDeleteCancel").SetActive(false);
            Manager.GetElement("ButtonOnline").SetActive(true);
            Manager.GetElement("ButtonDeleteConfirm").SetActive(false);
            inputField.gameObject.SetActive(true);
        }
        private void ShowDeleteButtons()
        {
            foreach (var botao in new[] { botaoImportar, botaoExportar, botaoExcluir })
                botao.gameObject.SetActive(false);
            Manager.GetElement<SelectionButton>("ButtonDeleteConfirm").SetButtonText(InterString.Get(duplicando ? "Duplicar" : exportando ? "Exportar" : "Excluir"));
            Manager.GetElement("ButtonDelete").SetActive(false);
            Manager.GetElement("ButtonDeleteCancel").SetActive(true);
            Manager.GetElement("ButtonOnline").SetActive(false);
            Manager.GetElement("ButtonDeleteConfirm").SetActive(true);
            inputField.gameObject.SetActive(false);
        }

        #endregion
    }
}
