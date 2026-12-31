using System;
using System.Collections.Generic;
using System.Linq;
using MDPro3;
using MDPro3.YGOSharp;
using UnityEngine;

namespace OmniDeck.Economia
{
    /// <summary>Quais itens de aparencia sao do jogador e quanto custam os outros. Papel de parede nao entra: e sorteado.</summary>
    public static class Cosmeticos
    {
        // Preco e quantos dos primeiros da lista ja vem liberados. So um de cada: sem ele nao da para montar o duelo.
        static readonly Dictionary<Items.ItemType, (int preco, int iniciais)> regras = new Dictionary<Items.ItemType, (int, int)>
        {
            { Items.ItemType.Protector, (300, 1) },
            { Items.ItemType.Mat, (1200, 1) },
            { Items.ItemType.Mate, (800, 1) },
            { Items.ItemType.Face, (200, 1) },
            { Items.ItemType.Frame, (300, 1) },
            { Items.ItemType.Case, (300, 1) },
            { Items.ItemType.Grave, (400, 1) },
            { Items.ItemType.Stand, (400, 1) },
        };

        static Dictionary<int, Items.ItemType> tipos;

        public static IEnumerable<Items.ItemType> Tipos => regras.Keys;

        public static List<Items.Item> Lista(Items.ItemType tipo) => tipo switch
        {
            Items.ItemType.Protector => Program.items.protectors,
            Items.ItemType.Mat => Program.items.mats,
            Items.ItemType.Mate => Program.items.mates,
            Items.ItemType.Face => Program.items.faces,
            Items.ItemType.Frame => Program.items.frames,
            Items.ItemType.Case => Program.items.cases,
            Items.ItemType.Grave => Program.items.graves,
            Items.ItemType.Stand => Program.items.stands,
            _ => Program.items.wallpapers
        };

        static Dictionary<int, Items.ItemType> PorId
        {
            get
            {
                if (tipos == null)
                {
                    tipos = new Dictionary<int, Items.ItemType>();
                    foreach (var tipo in regras.Keys)
                        foreach (var item in Lista(tipo))
                            tipos[item.id] = tipo;
                }
                return tipos;
            }
        }

        public static Items.ItemType TipoDe(int id) => PorId.TryGetValue(id, out var tipo) ? tipo : Items.ItemType.Unknown;

        /// <summary>O que nao esta a venda (papel de parede, "aleatorio", "nenhum", Colegas do Cross Duel) e livre.</summary>
        public static bool Possui(int id) => !PorId.ContainsKey(id) || Conta.Atual.itens.Contains(id);

        public static int Preco(int id) => PorId.TryGetValue(id, out var tipo) ? regras[tipo].preco : 0;

        public static List<Items.Item> Compraveis(Items.ItemType tipo) => Lista(tipo).Skip(regras[tipo].iniciais).ToList();

        /// <summary>Alguns itens nao tem nome nos dados do jogo; nesses casos vale o tipo e o numero.</summary>
        public static string Nome(int id)
        {
            var tipo = TipoDe(id);
            var lista = Lista(tipo);
            var i = lista.FindIndex(x => x.id == id);
            if (i < 0)
                return id.ToString();
            var nome = lista[i].name;
            return string.IsNullOrWhiteSpace(nome) || nome == Items.nullString ? $"{NomeDoTipo(tipo)} {i + 1}" : nome;
        }

        public static string NomeDoTipo(Items.ItemType tipo) => InterString.Get(tipo switch
        {
            Items.ItemType.Protector => "Protetores",
            Items.ItemType.Mat => "Campos",
            Items.ItemType.Mate => "Colegas",
            Items.ItemType.Face => "Ícones",
            Items.ItemType.Frame => "Molduras",
            Items.ItemType.Case => "Caixas de deck",
            Items.ItemType.Grave => "Cemitérios",
            _ => "Pedestais"
        });

        public static bool Comprar(int id)
        {
            if (Possui(id) || !Conta.Gastar(Preco(id), Nome(id)))
                return false;
            Conta.Atual.itens.Add(id);
            Conta.Alterar();
            return true;
        }

        public static void LiberarIniciais()
        {
            foreach (var regra in regras)
                foreach (var item in Lista(regra.Key).Take(regra.Value.iniciais))
                    Conta.Atual.itens.Add(item.id);
            foreach (var id in new[] { 1070001, 1080001, 1090001, 1100001, 1110001, 1000001 })
                Conta.Atual.itens.Add(id);
        }

        /// <summary>A aparencia escolhida fica na configuracao do computador: troca pelo padrao o que nao e desta conta.</summary>
        public static void AjustarAparencia()
        {
            foreach (var condicao in new[] { "Duel", "Watch", "Replay" })
                foreach (var tipo in new[] { ("Face", Items.ItemType.Face), ("Frame", Items.ItemType.Frame), ("Protector", Items.ItemType.Protector), ("Field", Items.ItemType.Mat), ("Grave", Items.ItemType.Grave), ("Stand", Items.ItemType.Stand), ("Mate", Items.ItemType.Mate) })
                    foreach (var jogador in new[] { "0", "1", "0Tag", "1Tag" })
                    {
                        // Config.Get grava o padrao quando a opcao nao existe: sem conferir antes, uma instalacao nova ficava com tudo vazio.
                        var chave = condicao + tipo.Item1 + jogador;
                        if (Config.Have(chave) && (!int.TryParse(Config.Get(chave, string.Empty), out var id) || !Possui(id)))
                            Config.Set(chave, Lista(tipo.Item2)[0].id.ToString());
                    }
        }

        public static Items.Item Sortear(List<Items.Item> lista)
        {
            var meus = lista.Where(i => Possui(i.id)).ToList();
            return meus.Count == 0 ? lista[0] : meus[UnityEngine.Random.Range(0, meus.Count)];
        }

        /// <summary>Deck importado pode citar item que nao e seu: no duelo vale o padrao. O arquivo do deck nao muda.</summary>
        public static void Ajustar(Deck deck)
        {
            if (!Possui(deck.Protector)) deck.Protector = 1070001;
            if (!Possui(deck.Case)) deck.Case = 1080001;
            if (!Possui(deck.Field)) deck.Field = 1090001;
            if (!Possui(deck.Grave)) deck.Grave = 1100001;
            if (!Possui(deck.Stand)) deck.Stand = 1110001;
            if (!Possui(deck.Mate)) deck.Mate = 1000001;
        }
    }
}
