using System;
using System.Collections.Generic;
using System.Linq;
using MDPro3;

namespace OmniDeck.Economia
{
    /// <summary>Trilha gratuita de um mes. No dia 1 comeca outra; premio alcancado e nao resgatado e entregue na virada.</summary>
    public static class Passe
    {
        public const int Etapas = 30;
        public const int PontosPorEtapa = 250;

        static string mesDosPremios;
        static Premio[] premios;

        public static int Etapa => Math.Min(Etapas, Conta.Atual.passePontos / PontosPorEtapa);
        public static bool Resgatada(int etapa) => Conta.Atual.passeResgatadas.Contains(etapa);
        public static bool Pronta(int etapa) => etapa >= 1 && etapa <= Etapa && !Resgatada(etapa);
        public static int Prontas() => Enumerable.Range(1, Etapas).Count(Pronta);

        public static Premio PremioDa(int etapa)
        {
            if (premios == null || mesDosPremios != Conta.Atual.passeMes)
            {
                mesDosPremios = Conta.Atual.passeMes;
                premios = Montar(mesDosPremios);
            }
            return premios[etapa - 1];
        }

        static Premio[] Montar(string mes)
        {
            var sorteio = new Random(int.TryParse(mes.Replace("-", string.Empty), out var semente) ? semente : 0);
            var tipos = new Dictionary<int, Items.ItemType>
            {
                { 5, Items.ItemType.Protector }, { 10, Items.ItemType.Mate }, { 15, Items.ItemType.Face },
                { 20, Items.ItemType.Case }, { 25, Items.ItemType.Frame }, { 30, Items.ItemType.Mat },
            };
            return Enumerable.Range(1, Etapas).Select(etapa =>
            {
                if (tipos.TryGetValue(etapa, out var tipo))
                {
                    var lista = Cosmeticos.Compraveis(tipo);
                    return new Premio(Premio.Tipo.Item, lista[sorteio.Next(lista.Count)].id);
                }
                return etapa % 3 == 0 ? new Premio(Premio.Tipo.Bilhetes, 1) : new Premio(Premio.Tipo.Moedas, 100);
            }).ToArray();
        }

        public static bool Resgatar(int etapa)
        {
            Missoes.Renovar();
            if (!Pronta(etapa))
                return false;
            Conta.Atual.passeResgatadas.Add(etapa);
            Conta.Entregar(PremioDa(etapa), InterString.Get("Passe: etapa [?]", etapa.ToString()));
            Conta.Alterar();
            return true;
        }

        public static void Renovar(DateTime agora)
        {
            var mes = agora.ToString("yyyy-MM");
            if (Conta.Atual.passeMes == mes)
                return;
            if (Conta.Atual.passeMes != string.Empty)
                foreach (var etapa in Enumerable.Range(1, Etapas).Where(Pronta).ToList())
                    Conta.Entregar(PremioDa(etapa), InterString.Get("Passe: etapa [?]", etapa.ToString()));
            Conta.Atual.passeMes = mes;
            Conta.Atual.passePontos = 0;
            Conta.Atual.passeResgatadas.Clear();
            Conta.Alterar();
        }
    }
}
