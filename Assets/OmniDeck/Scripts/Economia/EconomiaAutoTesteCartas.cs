using System.Collections;
using System.IO;
using System.Linq;
using MDPro3;
using MDPro3.YGOSharp;
using MDPro3.YGOSharp.OCGWrapper.Enums;
using OmniDeck.Cartas;
using UnityEngine;

namespace OmniDeck.Economia
{
    public partial class EconomiaAutoTeste
    {
        /// <summary>Cartas desenhadas inteiras, para comparar com as oficiais, e a medida do texto de todas as cartas.</summary>
        IEnumerator CartasDesenhadas()
        {
            var ids = new[] { 79473793, 89631139, 17658803, 90448279, 84013237, 1861629, 44508094, 6855503, 99357565, 17132130, 16178681, 64414267, 26841274, 83965310, 10000, 27204311, 100275005, 100276003, 101308015, 101308050, 101308046, 100278010 };
            foreach (var id in ids)
            {
                if (CardsManager.Get(id, true).Id == 0)
                {
                    Linha("nao existe no banco: " + id);
                    continue;
                }
                var leitura = TextureManager.LoadCardAsync(id);
                while (!leitura.IsCompleted)
                    yield return null;
                File.WriteAllBytes(Path.Combine(pasta, id + ".png"), leitura.Result.EncodeToPNG());
            }

            var partes = Program.instance.cardRenderer.GetComponentsInChildren<TextoDeCarta>(true);
            Verificar("texto oficial criado", partes.Length == 3, partes.Length.ToString());
            var texto = partes.First(p => p.name == "TextoOficial");
            var (quantas, pequenas, menor, qual, naoCabem) = (0, 0, 99f, 0, 0);
            var relogio = Time.realtimeSinceStartup;
            foreach (var carta in CardsManager._cardsForRender.Values.ToList())
            {
                if (carta.Id == 0 || string.IsNullOrEmpty(carta.Desc) || carta.HasType(CardType.Pendulum))
                    continue;
                var monstro = carta.HasType(CardType.Monster);
                texto.rectTransform.sizeDelta = new Vector2(590f, monstro ? 131f : 185f);
                texto.text = TextoDeCarta.Corrido(carta.Desc, carta);
                var (corpo, _, coube) = texto.Medida();
                quantas++;
                if (!coube)
                {
                    naoCabem++;
                    Linha("nao cabe: " + carta.Id + " " + carta.Name);
                }
                if (corpo < 13f)
                    pequenas++;
                if (corpo < menor)
                    (menor, qual) = (corpo, carta.Id);
                if (quantas % 200 == 0)
                    yield return null;
            }
            var arquivo = Program.localesPath + "pt-PT/pre-lancamento.json";
            if (File.Exists(arquivo))
            {
                var pre = (Newtonsoft.Json.Linq.JObject)Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(arquivo))["cartas"];
                // Com senha de carta (8 digitos), o texto e o do cards.cdb em portugues, que vale mais.
                var doBanco = pre.Properties().Count(c => int.Parse(c.Name) < 100000000);
                var naTela = pre.Properties().Count(c => int.Parse(c.Name) >= 100000000 && CardsManager._cardsForRender.TryGetValue(int.Parse(c.Name), out var carta) && carta.Desc == (string)c.Value["texto"]);
                Verificar("pre-lancamento com o texto traduzido", naTela + doBanco == pre.Count, $"{naTela} do arquivo e {doBanco} do banco, de {pre.Count}");
            }
            Verificar("todo texto cabe na caixa", quantas > 10000 && naoCabem == 0, $"{quantas} cartas, {naoCabem} nao cabem, {pequenas} com letra abaixo de 13, menor {menor:0.0} em {qual}, {Time.realtimeSinceStartup - relogio:0} s");
        }
    }
}
