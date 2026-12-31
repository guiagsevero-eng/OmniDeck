using System;
using System.Collections.Generic;
using System.Linq;

namespace OmniDeck.Decks
{
    /// <summary>O que o deck veste no duelo.</summary>
    public enum Acessorio { Caixa, Protetor, Campo, Cemiterio, Pedestal, Colega }

    /// <summary>O deck guarda cada copia na sua posicao, e a tela mostra uma por uma.</summary>
    public sealed class DeckAtual
    {
        public string Nome = string.Empty;
        public readonly List<int> Principal = new List<int>(), Adicional = new List<int>(), Side = new List<int>();
        public readonly HashSet<int> Iniciadoras = new HashSet<int>();
        /// <summary>Cartas que o jogador escolheu para a previa. Vazia, a previa e automatica.</summary>
        public readonly List<int> Capa = new List<int>();
        /// <summary>Codigo do item de cada Acessorio, na ordem do enum.</summary>
        public readonly int[] Aparencia = new int[6];

        public List<int> Da(Zona zona) => zona == Zona.Principal ? Principal : zona == Zona.Adicional ? Adicional : Side;
        public IEnumerable<int> Todas => Principal.Concat(Adicional).Concat(Side);
    }

    public enum TipoProblema { FaltamCartas, SobramCartas, ZonaErrada, AcimaDoLimite, Desconhecida, FaltaNaColecao }

    public sealed class Problema
    {
        public TipoProblema Tipo;
        public Zona Zona;
        public int CartaId, Quantidade, Limite;
        public string Texto;
        /// <summary>Erro impede jogar. Aviso nao impede nada.</summary>
        public bool Erro => Tipo != TipoProblema.FaltaNaColecao;
    }

    /// <summary>Estado do deck aberto, regras, historico e analise. Nao depende da Unity.</summary>
    public sealed class EditorDeck
    {
        static readonly Zona[] Zonas = { Zona.Principal, Zona.Adicional, Zona.Side };

        readonly IBancoCartas banco;
        readonly RegrasDeck regras;
        readonly Func<string, string[], string> traduzir;
        readonly List<int[][]> passado = new List<int[][]>(), futuro = new List<int[][]>();
        ListaLimites lista;
        int[][] cartasSalvas;
        string nomeSalvo;
        int[] capaSalva;
        HashSet<int> iniciadorasSalvas;
        int[] aparenciaSalva;

        public DeckAtual Deck { get; }
        public event Action Mudou;

        /// <param name="traduzir">Recebe a frase em pt-BR com [?] no lugar dos valores. Nulo usa a propria frase.</param>
        public EditorDeck(DeckAtual deck, IBancoCartas banco, RegrasDeck regras, ListaLimites lista, Func<string, string[], string> traduzir = null)
        {
            Deck = deck;
            this.banco = banco;
            this.regras = regras;
            this.lista = lista;
            this.traduzir = traduzir ?? Preencher;
            Guardar();
        }

        public ListaLimites Lista
        {
            get => lista;
            set { lista = value; Mudou?.Invoke(); }
        }

        public bool PodeDesfazer => passado.Count > 0;
        public bool PodeRefazer => futuro.Count > 0;
        public bool TemAlteracoes => Deck.Nome != nomeSalvo || !Iguais(Foto(), cartasSalvas) || !Deck.Iniciadoras.SetEquals(iniciadorasSalvas) || !Deck.Capa.SequenceEqual(capaSalva) || !Deck.Aparencia.SequenceEqual(aparenciaSalva);

        /// <summary>Chamar depois de gravar o arquivo com sucesso.</summary>
        public void MarcarSalvo()
        {
            Guardar();
            Mudou?.Invoke();
        }

        void Guardar()
        {
            cartasSalvas = Foto();
            nomeSalvo = Deck.Nome;
            iniciadorasSalvas = new HashSet<int>(Deck.Iniciadoras);
            aparenciaSalva = Deck.Aparencia.ToArray();
            capaSalva = Deck.Capa.ToArray();
        }

        // ---------------------------------------------------------------- consultas

        public Carta Ficha(int id) => banco.De(id);

        int Raiz(int id) => banco.De(id)?.Raiz ?? id;

        int Regra(int id) => banco.De(id)?.Regra ?? id;
        int ContarNoLimite(int cartaId)
        {
            var regra = Regra(cartaId);
            return Deck.Todas.Count(id => Regra(id) == regra);
        }

        public int Limite(int cartaId) => lista.Limite(Regra(cartaId), regras.maximoCopias);

        /// <summary>Copias no deck, somando artes alternativas. Sem zona, conta as tres partes.</summary>
        public int Contar(int cartaId, Zona? zona = null)
        {
            var raiz = Raiz(cartaId);
            return (zona.HasValue ? Deck.Da(zona.Value) : Deck.Todas).Count(id => Raiz(id) == raiz);
        }

        /// <summary>Por que a carta nao entra, ou nulo. Nao ter a carta, em qualquer arte, nao impede: ela entra e conta como falta.</summary>
        public string MotivoRecusa(int cartaId, Zona zona)
        {
            var motivo = MotivoDaZona(cartaId, zona);
            if (motivo != null)
                return motivo;
            var carta = banco.De(cartaId);
            var limite = Limite(cartaId);
            if (limite == 0)
                return T("[?] está proibida nesta lista.", carta.Nome);
            if (ContarNoLimite(cartaId) >= limite)
                return limite == 1 ? T("O limite de [?] é 1 cópia.", carta.Nome) : T("O limite de [?] é [?] cópias.", carta.Nome, limite);
            return MotivoDeEspaco(zona);
        }

        string MotivoDaZona(int cartaId, Zona zona)
        {
            var carta = banco.De(cartaId);
            if (carta == null)
                return T("A carta [?] não existe no banco do jogo.", cartaId);
            if (zona == Zona.Side || zona == carta.ZonaPropria)
                return null;
            return carta.DoAdicional ? T("[?] vai no deck adicional.", carta.Nome) : T("[?] vai no deck principal.", carta.Nome);
        }

        string MotivoDeEspaco(Zona zona)
        {
            var maximo = regras.Da(zona).max;
            if (Deck.Da(zona).Count < maximo)
                return null;
            return zona == Zona.Principal ? T("O principal já tem [?] cartas.", maximo)
                : zona == Zona.Adicional ? T("O adicional já tem [?] cartas.", maximo) : T("O side já tem [?] cartas.", maximo);
        }

        /// <summary>Por que a carta nao pode sair de uma parte e ir para outra. Mudar de lugar nao gasta limite de copias.</summary>
        public string MotivoRecusaMover(int cartaId, Zona de, Zona para) => de == para ? null : MotivoDaZona(cartaId, para) ?? MotivoDeEspaco(para);

        // ---------------------------------------------------------------- comandos

        public bool Adicionar(int cartaId, Zona zona, int? posicao = null)
        {
            if (MotivoRecusa(cartaId, zona) != null)
                return false;
            return Comandar(() =>
            {
                var cartas = Deck.Da(zona);
                var igual = cartas.LastIndexOf(cartaId); // sem posicao, fica ao lado das outras copias
                cartas.Insert(Dentro(posicao ?? (igual < 0 ? cartas.Count : igual + 1), cartas.Count), cartaId);
            });
        }

        /// <param name="origem">Posicao exata da copia. Sem ela, sai a ultima.</param>
        public bool Remover(int cartaId, Zona zona, int? origem = null)
        {
            var indice = Achar(cartaId, zona, origem);
            return indice >= 0 && Comandar(() => Deck.Da(zona).RemoveAt(indice));
        }

        public bool Mover(int cartaId, Zona de, Zona para, int? posicao = null, int? origem = null)
        {
            var indice = Achar(cartaId, de, origem);
            if (indice < 0 || de == para && posicao == null || MotivoRecusaMover(cartaId, de, para) != null)
                return false;
            return Comandar(() =>
            {
                Deck.Da(de).RemoveAt(indice);
                var destino = Deck.Da(para);
                var lugar = posicao ?? destino.Count;
                if (de == para && lugar > indice)
                    lugar--; // a posicao foi medida antes de a carta sair
                destino.Insert(Dentro(lugar, destino.Count), cartaId);
            });
        }

        /// <summary>Troca a arte das copias iguais. E a mesma carta: nenhum limite muda.</summary>
        /// <param name="quantas">Quantas copias da arte nova o jogador ainda pode por no deck.</param>
        public bool TrocarArte(int de, int para, int quantas = int.MaxValue) => de != para && quantas > 0 && Raiz(de) == Raiz(para) && Comandar(() =>
        {
            foreach (var cartas in Zonas.Select(Deck.Da))
                for (var i = 0; i < cartas.Count && quantas > 0; i++)
                    if (cartas[i] == de)
                    {
                        cartas[i] = para;
                        quantas--;
                    }
            for (var i = 0; i < Deck.Capa.Count; i++)
                if (Deck.Capa[i] == de && !Zonas.Any(z => Deck.Da(z).Contains(de)))
                    Deck.Capa[i] = para;
        });

        public void Organizar() => Comandar(() =>
        {
            foreach (var zona in Zonas)
            {
                var cartas = Deck.Da(zona);
                var ordem = cartas.Select(id => (id, carta: banco.De(id))).OrderBy(x => x.carta == null).ThenBy(x => x.carta?.Categoria)
                    .ThenBy(x => x.carta == null ? 0 : (int)(x.carta.Subtipos & Subtipo.DoAdicional)).ThenByDescending(x => x.carta?.Nivel)
                    .ThenBy(x => x.carta?.Nome, StringComparer.CurrentCultureIgnoreCase).ThenBy(x => x.id).Select(x => x.id).ToList();
                cartas.Clear();
                cartas.AddRange(ordem);
            }
        });

        public void Esvaziar() => Trocar(Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>());

        /// <summary>Troca todas as cartas de uma vez, em um passo do desfazer: importar arquivo ou recuperar rascunho.</summary>
        public void Trocar(IReadOnlyCollection<int> principal, IReadOnlyCollection<int> adicional, IReadOnlyCollection<int> side) => Comandar(() =>
        {
            foreach (var (zona, cartas) in new[] { (Zona.Principal, principal), (Zona.Adicional, adicional), (Zona.Side, side) })
            {
                Deck.Da(zona).Clear();
                Deck.Da(zona).AddRange(cartas);
            }
        });

        /// <summary>Tira as copias acima do limite, comecando pelo side.</summary>
        public void RemoverExcesso(int cartaId) => Comandar(() =>
        {
            var regra = Regra(cartaId);
            for (var sobra = ContarNoLimite(cartaId) - Limite(cartaId); sobra > 0; sobra--)
                foreach (var zona in new[] { Zona.Side, Zona.Adicional, Zona.Principal })
                {
                    var indice = Deck.Da(zona).FindLastIndex(id => Regra(id) == regra);
                    if (indice < 0)
                        continue;
                    Deck.Da(zona).RemoveAt(indice);
                    break;
                }
        });

        /// <summary>Marca fica no deck, mas nao entra no desfazer: nao muda nenhuma carta.</summary>
        public void AlternarIniciadora(int cartaId)
        {
            var raiz = Raiz(cartaId);
            if (!Deck.Iniciadoras.Remove(raiz))
                Deck.Iniciadoras.Add(raiz);
            Mudou?.Invoke();
        }

        public bool Iniciadora(int cartaId) => Deck.Iniciadoras.Contains(Raiz(cartaId));

        public bool NaCapa(int cartaId) => Deck.Capa.Any(id => Raiz(id) == Raiz(cartaId));

        /// <summary>Poe ou tira da previa do deck. Falso quando ela ja tem 3 cartas.</summary>
        public bool AlternarCapa(int cartaId)
        {
            var raiz = Raiz(cartaId);
            if (Deck.Capa.RemoveAll(id => Raiz(id) == raiz) == 0)
            {
                // Uma carta que saiu do deck nao ocupa vaga.
                Deck.Capa.RemoveAll(id => Contar(id) == 0);
                if (Deck.Capa.Count >= CapaDoDeck.Vagas)
                    return false;
                Deck.Capa.Add(cartaId);
            }
            Mudou?.Invoke();
            return true;
        }

        public void Renomear(string nome)
        {
            if (nome == Deck.Nome)
                return;
            Deck.Nome = nome;
            Mudou?.Invoke();
        }

        /// <summary>Como as iniciadoras, nao entra no desfazer.</summary>
        public void Vestir(Acessorio qual, int item)
        {
            if (Deck.Aparencia[(int)qual] == item)
                return;
            Deck.Aparencia[(int)qual] = item;
            Mudou?.Invoke();
        }

        public void Desfazer() => Voltar(passado, futuro);
        public void Refazer() => Voltar(futuro, passado);

        void Voltar(List<int[][]> de, List<int[][]> para)
        {
            if (de.Count == 0)
                return;
            para.Add(Foto());
            var foto = de[de.Count - 1];
            de.RemoveAt(de.Count - 1);
            for (var i = 0; i < Zonas.Length; i++)
            {
                Deck.Da(Zonas[i]).Clear();
                Deck.Da(Zonas[i]).AddRange(foto[i]);
            }
            Mudou?.Invoke();
        }

        bool Comandar(Action comando)
        {
            var antes = Foto();
            comando();
            if (Iguais(antes, Foto()))
                return false;
            passado.Add(antes);
            if (passado.Count > regras.desfazer)
                passado.RemoveAt(0);
            futuro.Clear();
            Mudou?.Invoke();
            return true;
        }

        int Achar(int cartaId, Zona zona, int? origem)
        {
            var cartas = Deck.Da(zona);
            return origem is int i && i >= 0 && i < cartas.Count && cartas[i] == cartaId ? i : cartas.LastIndexOf(cartaId);
        }

        int[][] Foto() => Zonas.Select(z => Deck.Da(z).ToArray()).ToArray();
        static bool Iguais(int[][] a, int[][] b) => a.Zip(b, (x, y) => x.SequenceEqual(y)).All(igual => igual);
        static int Dentro(int posicao, int quantas) => Math.Max(0, Math.Min(posicao, quantas));

        // ---------------------------------------------------------------- analise

        /// <summary>Erros primeiro, depois o que falta na colecao.</summary>
        public IReadOnlyList<Problema> Validar(ListaLimites limites, IColecao colecao)
        {
            var erros = new List<Problema>();
            var avisos = new List<Problema>();
            foreach (var zona in Zonas)
            {
                int n = Deck.Da(zona).Count, min = regras.Da(zona).min, max = regras.Da(zona).max;
                var nome = NomeDa(zona);
                if (n < min)
                    erros.Add(new Problema { Tipo = TipoProblema.FaltamCartas, Zona = zona, Quantidade = min - n, Limite = min,
                        Texto = min - n == 1 ? T("[?] com [?] cartas. Falta 1 para o mínimo de [?].", nome, n, min) : T("[?] com [?] cartas. Faltam [?] para o mínimo de [?].", nome, n, min - n, min) });
                if (n > max)
                    erros.Add(new Problema { Tipo = TipoProblema.SobramCartas, Zona = zona, Quantidade = n - max, Limite = max,
                        Texto = T("[?] com [?] cartas. O máximo é [?].", nome, n, max) });
                foreach (var id in Deck.Da(zona).Distinct())
                {
                    var carta = banco.De(id);
                    if (carta == null)
                        erros.Add(new Problema { Tipo = TipoProblema.Desconhecida, Zona = zona, CartaId = id, Quantidade = Deck.Da(zona).Count(x => x == id), Texto = MotivoDaZona(id, zona) });
                    else if (MotivoDaZona(id, zona) is string motivo)
                        erros.Add(new Problema { Tipo = TipoProblema.ZonaErrada, Zona = zona, CartaId = id, Quantidade = Deck.Da(zona).Count(x => x == id), Texto = motivo });
                }
            }
            foreach (var grupo in Deck.Todas.Where(id => banco.De(id) != null).GroupBy(Regra))
            {
                int n = grupo.Count(), limite = limites.Limite(grupo.Key, regras.maximoCopias);
                var nome = banco.De(grupo.First()).Nome;
                if (n > limite)
                    erros.Add(new Problema { Tipo = TipoProblema.AcimaDoLimite, CartaId = grupo.First(), Quantidade = n - limite, Limite = limite,
                        Texto = n == 1 ? T("[?]: 1 cópia, limite [?].", nome, limite) : T("[?]: [?] cópias, limite [?].", nome, n, limite) });
            }
            foreach (var grupo in Deck.Todas.Where(id => banco.De(id) != null).GroupBy(Raiz))
            {
                var falta = grupo.Count() - colecao.Copias(grupo.Key);
                var nome = banco.De(grupo.First()).Nome;
                if (falta > 0)
                    avisos.Add(new Problema { Tipo = TipoProblema.FaltaNaColecao, CartaId = grupo.First(), Quantidade = falta,
                        Texto = falta == 1 ? T("[?]: falta 1 cópia na coleção.", nome) : T("[?]: faltam [?] cópias na coleção.", nome, falta) });
            }
            return erros.Concat(avisos).ToList();
        }

        /// <summary>1 - C(n-k, mao) / C(n, mao), com n cartas no principal e k iniciadoras.</summary>
        public double ChanceIniciadora(int tamanhoMao)
        {
            int n = Deck.Principal.Count, k = Deck.Principal.Count(Iniciadora);
            if (n < tamanhoMao)
                return 0;
            var nenhuma = 1.0;
            for (var i = 0; i < tamanhoMao; i++)
                nenhuma *= Math.Max(0, n - k - i) / (double)(n - i);
            return 1 - nenhuma;
        }

        public string NomeDa(Zona zona) => T(zona == Zona.Principal ? "Principal" : zona == Zona.Adicional ? "Adicional" : "Side");

        string T(string frase, params object[] valores) => traduzir(frase, valores.Select(v => v.ToString()).ToArray());

        static string Preencher(string frase, string[] valores)
        {
            foreach (var valor in valores)
            {
                var i = frase.IndexOf("[?]", StringComparison.Ordinal);
                frase = frase.Substring(0, i) + valor + frase.Substring(i + 3);
            }
            return frase;
        }
    }
}
