using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace OmniDeck.Decks
{
    /// <summary>abertura.json: medidas em 1920 x 1080, y para baixo, tempos em ms. Nenhum desses numeros fica no codigo.</summary>
    public sealed class AberturaConfig
    {
        public sealed class DadosPacote { public float centroX, centroY, escala, spriteLargura, spriteAltura, entradaMs; }
        public sealed class DadosVoo { public float vx, vy, gravidade, giro, vidaMs; }
        public sealed class DadosRasgo
        {
            public float linhaY, inicioX, fimX, faixaAcima, faixaAbaixo, pontaFora, pontaDentro, saltoMaximo, completarEm, velocidadeMaxima,
                curvaComprimento, curvaAnguloMax, automaticoMs, papeisPorSegundo;
            public int colunas;
            public DadosVoo voo;
        }
        public sealed class DadosSaida { public float luzMs, subirMs, subirPx, corpoDescerMs, abrirLequeMs, intervaloMs; }
        public sealed class DadosCartas { public float largura, altura, espaco, centroY, escala, filaDeCimaY, filaPasso; public int porFila; }
        public sealed class DadosDestaque { public float centroX, centroY, irMs, voltarMs; }
        public sealed class DadosRepouso { public float escala, opacidade; }
        public sealed class DadosBotao { public float x, y, largura, altura; }
        public sealed class DadosPular
        {
            public DadosBotao botao;
            public float brilhoProcurada, pacoteEscala, pacotePasso, pacoteCentroY, filaMs, filaIntervaloMs, filaPausaMs, juntarMs, juntarIntervaloMs, juntarEscala, juntarPassoX, tremorMs, rasgoMs, cartaLargura, cartaAltura, passoX, passoY, topoY, voarMs, voarIntervaloMs, voarPausaMs,
                viradaMs, viradaIntervaloMs, altasIntervaloMs, melhorEsperaMs, brilhoTamanho;
            public string altasAPartirDe;
        }
        /// <summary>A cena da carta que o jogador procurava.</summary>
        public sealed class DadosProcurada
        {
            public float escala, escurecer, irMs, suspenseMs, viradaMs, brilhoTamanho, estouroIntervaloMs, pausaMs, pausaRepetidaMs, voltarMs, tremorPx, textoY,
                resumoEscurecer, resumoEscala, resumoEscalaGrade, resumoEscalaRepetida, resumoTexto;
            public int estouros;
            public string brilhoDe, cor, corFalta;
            public DadosParticulas particulas;
        }
        public sealed class DadosSeguranca { public float claraoMaximo, claraoIntervaloMs; }
        public sealed class DadosParticulas { public string sprite; public int quantidade; public float velocidade, vidaMs; public string[] cores; }
        public sealed class Raridade
        {
            public string id, cor, brilho;
            public float antecipacaoMs, viradaMs, pausaMs, brilhoTamanho, brilhoOpacidade, brilhoGirosPorMinuto, escurecer, zoom, clarao, tremorPx;
            public DadosParticulas particulas;
            public string[] peliculas;
        }

        public sealed class DadosEspecial { public float[][] giro, escala; public float totalMs; }
        public sealed class DadosSequencia
        {
            public float cortinaMs, giroGraus, giroAtrasoMs, giroMs, rotuloMs, filaIntervaloMs, filaGiroMs, filaSaiMs, filaSairMs, entraDoLadoMs, raioIntervaloMs, promocaoTrocaMs,
                corteMs, depoisDoCorteMs, descerMs, descerPx, disparoMs, disparoIntervaloMs, disparoAtrasoMs, recuoPx, pacoteSaiMs, subirMs, subirIntervaloMs, posicionarMs,
                abrirTodasMs, tremorGraus, tremorMs, tremorPausaMs, viradaMs, viradaTotalMs, saidaMs, saidaIntervaloMs;
            public float[] raiosMs;
            public float[][] promocaoEscala;
            public DadosEspecial super, ultra;
        }

        /// <summary>Brilho impresso sobre a carta. Desligado: por enquanto toda carta tem a frente comum.</summary>
        public bool peliculasLigadas;
        public DadosSequencia sequencia;
        public DadosPacote pacote;
        public DadosRasgo rasgo;
        public DadosSaida saida;
        public DadosCartas cartas;
        public DadosDestaque destaque;
        public DadosRepouso repouso;
        public DadosPular pular;
        public DadosProcurada procurada;
        public DadosSeguranca seguranca;
        public List<Raridade> raridades;

        public Raridade De(string id) => raridades.First(r => r.id == id);

        public static AberturaConfig Ler(string json) => JsonConvert.DeserializeObject<AberturaConfig>(json);
    }
}
