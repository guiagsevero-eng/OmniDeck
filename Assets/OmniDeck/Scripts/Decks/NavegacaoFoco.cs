using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OmniDeck.Decks
{
    /// <summary>Foco de teclado e controle entre botoes desenhados pelo Pincel: anda para o vizinho mais proximo e desenha o aro.</summary>
    public sealed class NavegacaoFoco
    {
        readonly RectTransform palco;
        readonly Pincel p;
        readonly Func<IEnumerable<Transform>> areas;
        RectTransform aro;
        string nome;
        Vector2 centro, ultima;
        float proximo;

        public BotaoEditor Atual { get; private set; }
        /// <summary>O aro so aparece para quem esta no teclado ou no controle.</summary>
        public bool PorTeclado { get; private set; }

        /// <param name="areas">Onde procurar botoes agora: uma janela aberta tira o resto do alcance.</param>
        public NavegacaoFoco(Pincel pincel, RectTransform palco, Func<IEnumerable<Transform>> areas) => (p, this.palco, this.areas) = (pincel, palco, areas);

        public void Ir(BotaoEditor botao)
        {
            Atual = botao;
            Guardar();
        }

        void Guardar()
        {
            if (Atual != null)
                (nome, centro) = (Atual.name, Area(Atual).center);
        }

        List<BotaoEditor> Todos() => areas().Where(a => a != null).SelectMany(a => a.GetComponentsInChildren<BotaoEditor>(false)).Where(b => b.Ativo && b.name != "fora").ToList();

        Rect Area(BotaoEditor b)
        {
            var rect = (RectTransform)b.transform;
            Vector2 min = palco.InverseTransformPoint(rect.TransformPoint(rect.rect.min)), max = palco.InverseTransformPoint(rect.TransformPoint(rect.rect.max));
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>Le setas, direcional e analogico. Devolve a direcao quando e hora de andar.</summary>
        public Vector2 Direcao()
        {
            var teclado = Keyboard.current;
            var controle = Gamepad.current;
            if (PorTeclado && Mouse.current != null && Mouse.current.delta.ReadValue().sqrMagnitude > 4f)
                PorTeclado = false;
            var d = Vector2.zero;
            if (teclado != null)
                d = new Vector2((teclado.rightArrowKey.isPressed ? 1f : 0f) - (teclado.leftArrowKey.isPressed ? 1f : 0f), (teclado.upArrowKey.isPressed ? 1f : 0f) - (teclado.downArrowKey.isPressed ? 1f : 0f));
            if (d == Vector2.zero && controle != null)
                d = controle.dpad.ReadValue().sqrMagnitude > 0.2f ? controle.dpad.ReadValue() : controle.leftStick.ReadValue();
            d = d.magnitude < 0.5f ? Vector2.zero : Mathf.Abs(d.x) > Mathf.Abs(d.y) ? new Vector2(Mathf.Sign(d.x), 0f) : new Vector2(0f, Mathf.Sign(d.y));
            var agora = Time.unscaledTime;
            var nova = d != ultima;
            ultima = d;
            if (d == Vector2.zero || !nova && agora < proximo)
                return Vector2.zero;
            proximo = agora + (nova ? 0.35f : 0.09f);
            return d;
        }

        public static bool Confirmou =>
            Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame) || Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame;

        public void Ligar() => PorTeclado = true;

        public void Andar(Vector2 direcao)
        {
            var ligado = PorTeclado;
            PorTeclado = true;
            Refocar();
            // O primeiro toque so mostra onde o foco esta.
            if (!ligado || Atual == null)
                return;
            BotaoEditor melhor = null;
            var menor = float.MaxValue;
            var a = Area(Atual);
            foreach (var b in Todos())
            {
                if (b == Atual)
                    continue;
                var r = Area(b);
                var d = r.center - a.center;
                var avanco = Vector2.Dot(d, direcao);
                var lateral = Mathf.Abs(direcao.x) > 0.5f ? Mathf.Max(0f, Mathf.Abs(d.y) - (a.height + r.height) / 2f + 4f) : Mathf.Max(0f, Mathf.Abs(d.x) - (a.width + r.width) / 2f + 4f);
                var custo = avanco + lateral * 6f + (Mathf.Abs(d.x * direcao.y) + Mathf.Abs(d.y * direcao.x)) * 0.5f;
                if (avanco > 6f && custo < menor)
                    (menor, melhor) = (custo, b);
            }
            if (melhor != null)
                Ir(melhor);
        }

        // Uma pintura troca os botoes: o foco vai para o que tomou o lugar, pelo nome e pela posicao.
        void Refocar()
        {
            if (Atual != null && Atual.isActiveAndEnabled && areas().Any(a => a != null && Atual.transform.IsChildOf(a)))
                return;
            var todos = Todos();
            float Longe(BotaoEditor b) => (Area(b).center - centro).sqrMagnitude;
            Atual = todos.Where(b => b.name == nome).OrderBy(Longe).FirstOrDefault() ?? todos.OrderBy(Longe).FirstOrDefault();
            Guardar();
        }

        /// <summary>Uma vez por quadro, depois das mudancas da tela.</summary>
        public void Pintar()
        {
            if (PorTeclado)
                Refocar();
            var ligado = PorTeclado && Atual != null && Atual.isActiveAndEnabled;
            if (aro == null)
            {
                if (!ligado)
                    return;
                aro = p.Forma(palco, "foco", 0f, 0f, 60f, 60f, Color.clear, 8f, p.Do("destaque"), 3f).rectTransform;
                var frente = aro.gameObject.AddComponent<Canvas>();
                (frente.overrideSorting, frente.sortingOrder, frente.additionalShaderChannels) = (true, palco.GetComponentInParent<Canvas>().sortingOrder + 1, AdditionalCanvasShaderChannels.TexCoord1);
            }
            aro.gameObject.SetActive(ligado);
            if (!ligado)
                return;
            aro.SetAsLastSibling();
            var a = Area(Atual);
            aro.anchoredPosition = new Vector2(a.xMin + 960f - 5f, a.yMax - 540f + 5f);
            aro.sizeDelta = ((RectTransform)aro.GetChild(0)).sizeDelta = new Vector2(a.width + 10f, a.height + 10f);
        }
    }
}
