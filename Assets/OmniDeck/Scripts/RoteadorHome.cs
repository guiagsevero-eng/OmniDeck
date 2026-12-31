using System;
using System.Collections.Generic;
using MDPro3;
using UnityEngine;

namespace OmniDeck.UI
{
    /// <summary>Destino de cada acao do layout.json. Acao sem tela ainda avisa "Em breve": nenhum clique fica sem resposta.</summary>
    public class RoteadorHome
    {
        readonly Dictionary<string, Action> rotas;

        /// <summary>So registra a acao, sem abrir nada. Usado pelo teste automatico.</summary>
        public static bool Simular;

        public RoteadorHome(HomeTela tela)
        {
            var menu = Program.instance.menu;
            rotas = new Dictionary<string, Action>
            {
                { "abrir_modo_ia", menu.OnSolo },
                { "abrir_modo_online", menu.OnOnline },
                { "abrir_decks", menu.OnEditDeck },
                { "abrir_desafios", menu.OnPuzzle },
                { "abrir_replays", menu.OnReplay },
                { "abrir_colegas", menu.OnMate },
                { "abrir_configuracoes", menu.OnSetting },
                { "abrir_perfil", () => Abrir(Program.instance.personagem, 0) },
                { "abrir_loja", () => Abrir(Program.instance.loja, 0) },
                { "abrir_colecao", () => Abrir(Program.instance.colecao, 0) },
                { "abrir_missoes", () => Abrir(Program.instance.missoes, 0) },
                { "abrir_presentes", () => Abrir(Program.instance.missoes, Economia.Recompensas.Pronta ? Economia.TelaMissoes.AbaLogin : Economia.TelaMissoes.AbaPasse) },
                { "abrir_historico_moedas", () => Abrir(Program.instance.missoes, Economia.TelaMissoes.AbaExtrato) },
                { "noticia_anterior", () => tela.Carrossel.Ir(tela.Carrossel.Atual - 1) },
                { "noticia_proxima", () => tela.Carrossel.Ir(tela.Carrossel.Atual + 1) },
                { "janela_minimizar", JanelaWindows.Minimizar },
                { "janela_maximizar", JanelaWindows.Maximizar },
                { "janela_fechar", Fechar },
            };
        }

        public void Encaminhar(string acao)
        {
            var partes = acao.Split(new[] { ':' }, 2);
            var existe = rotas.TryGetValue(acao, out var rota);
            var link = partes[0] == "abrir_noticia" && partes.Length > 1 && partes[1].StartsWith("https://");
            Debug.Log($"[Home] acao {acao}{(existe || link ? string.Empty : " (em breve)")}");
            if (Simular)
                return;
            if (existe)
                rota();
            else if (link)
                Application.OpenURL(partes[1]);
            else
                MessageManager.Toast(InterString.Get("Em breve"));
        }

        static void Abrir(Economia.TelaBase tela, int aba)
        {
            if (Program.exitOnReturn)
                return;
            tela.IrPara(aba);
            Program.instance.ShiftToServant(tela);
        }

        static void Fechar()
        {
            if (Program.instance.ocgcore.showing || MDPro3.Net.PrereleaseUpdater.EmAndamento)
                Program.instance.menu.OnExit();
            else
                Program.GameQuit();
        }
    }
}
