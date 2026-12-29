using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MDPro3.Net;
using UnityEngine;

namespace OmniDeck.UI
{
    public class Noticia
    {
        public Texture imagem;
        public string titulo;
        public string acao;
        /// <summary>Ponto da imagem que fica visivel no corte (0..1, origem no canto superior esquerdo).</summary>
        public Vector2 foco = new Vector2(0.5f, 0.5f);
        public bool propria; // textura criada por nos, que precisa ser destruida
    }

    public interface IFonteNoticias
    {
        Task<List<Noticia>> ObterAsync(int maximo);
    }

    /// <summary>Ultimas noticias do YGOPRODeck, com cache em disco.</summary>
    public class FonteYgoprodeck : IFonteNoticias
    {
        public async Task<List<Noticia>> ObterAsync(int maximo)
        {
            var noticias = new List<Noticia>();
            foreach (var item in await YgoprodeckNews.GetLatestAsync(maximo))
            {
                var imagem = await YgoprodeckNews.GetImageAsync(item);
                noticias.Add(new Noticia
                {
                    imagem = imagem, propria = imagem != null, titulo = item.title, acao = "abrir_noticia:" + item.url,
                    foco = new Vector2(item.focusX, item.focusY)
                });
            }
            return noticias;
        }
    }
}
