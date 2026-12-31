using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using OmniDeck.Decks;

class Banco : IBancoCartas
{
    readonly Dictionary<int, Carta> porId;
    public Banco(IEnumerable<Carta> cartas) { Todas = cartas.ToList(); porId = Todas.ToDictionary(c => c.Id); }
    public IReadOnlyList<Carta> Todas { get; }
    public Carta De(int id) => porId.TryGetValue(id, out var c) ? c : null;
}

class Tenho : Dictionary<int, int>, IColecao { public int Copias(int raiz) => TryGetValue(raiz, out var n) ? n : 0; }

static class Testes
{
    static int certos, erros;
    static void Ver(string nome, bool ok, string extra = "")
    {
        if (ok) certos++; else erros++;
        Console.WriteLine((ok ? "ok    " : "FALHA ") + nome + (extra == "" ? "" : "  " + extra));
    }

    static int Main(string[] args)
    {
        if (args[0] == "abertura")
        {
            TestesAbertura.Rodar(Ver);
            TestesRelatorio.Rodar(Ver);
            TestesArquivo.Rodar(Ver);
            Console.WriteLine($"{certos} certos, {erros} falhas");
            return erros;
        }
        var regras = JsonSerializer.Deserialize<RegrasDeck>(JsonDocument.Parse(File.ReadAllText(Path.Combine(args[0], "layout.json"))).RootElement.GetProperty("regras").GetRawText(), new JsonSerializerOptions { IncludeFields = true });
        Ver("regras lidas do layout.json", regras.principal.min == 40 && regras.principal.max == 60 && regras.adicional.max == 15 && regras.side.max == 15 && regras.desfazer == 100 && regras.mao == 5);
        // 1..30 principais, 31..40 do adicional, 101 e arte alternativa de 1, 41 magia, 42 proibida, 43 limitada, 44 semilimitada
        var cartas = Enumerable.Range(1, 60).Select(i => new Carta { Id = i, Raiz = i, Nome = "Carta " + i, Nivel = i % 12 + 1, Atk = i * 100, Def = i * 50, Atributo = i % 2 == 0 ? Atributo.Luz : Atributo.Trevas,
            Categoria = i == 41 ? Categoria.Magia : Categoria.Monstro, Subtipos = i > 30 && i <= 40 ? Subtipo.Fusao : Subtipo.Efeito, Raridade = "comum" }).ToList();
        cartas.Add(new Carta { Id = 101, Raiz = 1, Nome = "Carta 1", Subtipos = Subtipo.Efeito });
        var banco = new Banco(cartas);
        var lista = new ListaLimites("2026.10", "Outubro 2026", new Dictionary<int, int> { [42] = 0, [43] = 1, [44] = 2 });
        EditorDeck Novo(ListaLimites l = null) => new EditorDeck(new DeckAtual { Nome = "Teste" }, banco, regras, l ?? lista);

        var e = Novo();
        Ver("tres copias entram e a quarta e recusada", e.Adicionar(1, Zona.Principal) && e.Adicionar(1, Zona.Principal) && e.Adicionar(1, Zona.Side) && !e.Adicionar(1, Zona.Principal), e.MotivoRecusa(1, Zona.Side));
        Ver("arte alternativa soma no limite", !e.Adicionar(101, Zona.Principal) && e.Contar(101) == 3);
        Ver("carta proibida e recusada", !e.Adicionar(42, Zona.Principal), e.MotivoRecusa(42, Zona.Principal));
        Ver("limitada aceita uma", e.Adicionar(43, Zona.Principal) && !e.Adicionar(43, Zona.Side), e.MotivoRecusa(43, Zona.Side));
        Ver("semilimitada aceita duas", e.Adicionar(44, Zona.Principal) && e.Adicionar(44, Zona.Side) && !e.Adicionar(44, Zona.Side));
        Ver("Fusao nao entra no principal", !e.Adicionar(31, Zona.Principal), e.MotivoRecusa(31, Zona.Principal));
        Ver("monstro comum nao entra no adicional", !e.Adicionar(2, Zona.Adicional), e.MotivoRecusa(2, Zona.Adicional));
        Ver("Fusao entra no adicional e no side", e.Adicionar(31, Zona.Adicional) && e.Adicionar(31, Zona.Side));
        Ver("codigo desconhecido explica o motivo", !e.Adicionar(999, Zona.Principal), e.MotivoRecusa(999, Zona.Principal));
        Ver("sem lista, a proibida entra", Novo(new ListaLimites("livre", "Sem lista", null)).Adicionar(42, Zona.Principal));

        e = Novo();
        for (var i = 2; i <= 30; i++) for (var k = 0; k < 3; k++) e.Adicionar(i, Zona.Principal);
        Ver("principal para em 60", e.Deck.Principal.Count == 60, e.MotivoRecusa(30, Zona.Principal));
        for (var i = 31; i <= 40; i++) for (var k = 0; k < 3; k++) e.Adicionar(i, Zona.Adicional);
        Ver("adicional para em 15", e.Deck.Adicional.Count == 15, e.MotivoRecusa(40, Zona.Adicional));
        for (var i = 22; i <= 30; i++) for (var k = 0; k < 3; k++) e.Adicionar(i, Zona.Side);
        Ver("side para em 15", e.Deck.Side.Count == 15, e.MotivoRecusa(30, Zona.Side));

        // historico
        e = Novo();
        var fotos = new List<string> { Foto(e) };
        var sorte = new Random(7);
        while (fotos.Count < 141)
        {
            var id = sorte.Next(1, 41);
            var z = (Zona)sorte.Next(3);
            var fez = sorte.Next(5) switch { 0 => e.Remover(id, z), 1 => e.Mover(id, z, (Zona)sorte.Next(3), sorte.Next(10)), _ => e.Adicionar(id, z, sorte.Next(2) == 0 ? null : sorte.Next(60)) };
            if (fez) fotos.Add(Foto(e));
        }
        var igual = true;
        var passos = 0;
        while (e.PodeDesfazer) { e.Desfazer(); passos++; igual &= Foto(e) == fotos[140 - passos]; }
        Ver("desfazer volta exatos 100 passos", passos == 100 && igual, $"{passos} passos");
        while (e.PodeRefazer) { e.Refazer(); passos--; igual &= Foto(e) == fotos[140 - passos]; }
        Ver("refazer volta ao fim", passos == 0 && igual);
        e.Desfazer();
        e.Esvaziar();
        Ver("comando novo apaga o refazer", !e.PodeRefazer);

        e = Novo();
        foreach (var i in new[] { 5, 41, 7, 5, 12 }) e.Adicionar(i, Zona.Principal);
        e.Adicionar(35, Zona.Adicional);
        var antes = Foto(e);
        e.Organizar();
        var organizado = Foto(e);
        Ver("organizar: monstros por nivel, depois magias", string.Join(",", e.Deck.Principal) == "7,5,5,12,41", string.Join(",", e.Deck.Principal));
        e.Organizar(); e.Desfazer();
        Ver("organizar e um passo e repetir nao cria outro", Foto(e) == antes && organizado != antes);
        e.Esvaziar();
        Ver("esvaziar e um passo e volta", !e.Deck.Todas.Any());
        e.Desfazer();
        Ver("desfazer o esvaziar", Foto(e) == antes);
        e.Mover(5, Zona.Principal, Zona.Principal, 5, 0);
        Ver("arrastar a primeira copia para o fim", string.Join(",", e.Deck.Principal) == "5,41,7,12,5", string.Join(",", e.Deck.Principal));
        Ver("mover para a parte errada e recusado", !e.Mover(5, Zona.Principal, Zona.Adicional), e.MotivoRecusaMover(5, Zona.Principal, Zona.Adicional));

        // salvo, validacao e chance
        e = Novo();
        Ver("deck recem-aberto nao tem alteracoes", !e.TemAlteracoes);
        e.Adicionar(1, Zona.Principal);
        Ver("adicionar marca alteracao e desfazer tira", e.TemAlteracoes && Fazer(e.Desfazer) && !e.TemAlteracoes);
        e.AlternarIniciadora(1);
        Ver("iniciadora conta como alteracao", e.TemAlteracoes && Fazer(e.MarcarSalvo) && !e.TemAlteracoes);
        e.Renomear("Outro");
        Ver("nome conta como alteracao", e.TemAlteracoes);

        e = Novo(new ListaLimites("livre", "Sem lista", null));
        for (var i = 1; i <= 30 && e.Deck.Principal.Count < 39; i++) for (var k = 0; k < 3 && e.Deck.Principal.Count < 39; k++) e.Adicionar(i, Zona.Principal);
        var tenho = new Tenho();
        for (var i = 1; i <= 60; i++) tenho[i] = 3;
        var p = e.Validar(lista, tenho);
        Ver("39 cartas e erro", p.Count == 1 && p[0].Erro && p[0].Quantidade == 1, p[0].Texto);
        e.Adicionar(43, Zona.Principal);
        Ver("40 cartas e valido", e.Validar(lista, tenho).Count == 0);
        e.Adicionar(43, Zona.Side); e.Adicionar(42, Zona.Side); tenho[1] = 1;
        p = e.Validar(lista, tenho);
        Ver("limite e proibida sao erro, faltar copia e aviso", p.Count(x => x.Erro) == 2 && p.Count(x => !x.Erro) == 1 && !p[2].Erro, string.Join(" | ", p.Select(x => x.Texto)));
        e.Lista = lista; e.RemoverExcesso(43); e.RemoverExcesso(42);
        Ver("corrigir tira do side primeiro", e.Deck.Side.Count == 0 && e.Deck.Principal.Count == 40 && e.Validar(lista, tenho).All(x => !x.Erro));

        for (var i = 1; i <= 5; i++) e.AlternarIniciadora(i);
        double C(int n, int k) { double r = 1; for (var i = 0; i < k; i++) r = r * (n - i) / (i + 1); return r; }
        var exata = 1 - C(25, 5) / C(40, 5);
        Ver("chance com 15 iniciadoras em 40", Math.Abs(e.ChanceIniciadora(5) - exata) < 1e-12, $"{e.ChanceIniciadora(5):P2}");
        var saiu = 0;
        for (var t = 0; t < 200000; t++)
        {
            var mao = e.Deck.Principal.ToArray();
            for (var i = 0; i < 5; i++) { var j = sorte.Next(i, 40); (mao[i], mao[j]) = (mao[j], mao[i]); }
            if (mao.Take(5).Any(e.Iniciadora)) saiu++;
        }
        Ver("sorteio de 200 mil maos confirma a formula", Math.Abs(saiu / 200000.0 - exata) < 0.005, $"{saiu / 200000.0:P2}");
        Ver("deck com menos de 5 cartas da zero", Novo().ChanceIniciadora(5) == 0);

        Consulta(args, regras);
        Console.WriteLine($"{certos} certos, {erros} falhas");
        return erros == 0 ? 0 : 1;
    }

    static bool Fazer(Action a) { a(); return true; }
    static string Foto(EditorDeck e) => string.Join(",", e.Deck.Principal) + "|" + string.Join(",", e.Deck.Adicional) + "|" + string.Join(",", e.Deck.Side);

    static void Consulta(string[] args, RegrasDeck regras)
    {
        var fichas = new[]
        {
            new Carta { Id = 1, Raiz = 1, Nome = "Dragão Ígneo", Texto = "Ataca.", Tipo = "Dragão", Arquetipos = new[] { "Ígneo" }, Nivel = 4, Atk = 1900, Def = 1500, Atributo = Atributo.Fogo, Subtipos = Subtipo.Efeito, Raridade = "ultra", Raridades = new[] { "super", "ultra" } },
            new Carta { Id = 2, Raiz = 2, Nome = "Abelha", Texto = "Busque 1 \"Dragão Ígneo\".", Tipo = "Inseto", Nivel = 4, Atk = 2100, Def = 0, Atributo = Atributo.Vento, Subtipos = Subtipo.Efeito | Subtipo.Regulador, Raridade = "comum" },
            new Carta { Id = 3, Raiz = 3, Nome = "Zênite", Texto = "Compre.", Categoria = Categoria.Magia, Subtipos = Subtipo.Rapida, Raridade = "rara" },
            new Carta { Id = 4, Raiz = 4, Nome = "Mistério", Texto = "ATK desconhecido.", Tipo = "Mago", Nivel = 10, Atributo = Atributo.Luz, Subtipos = Subtipo.Fusao, Raridade = "comum", Lancamento = 20200101 },
        };
        var consulta = new ColecaoConsulta(fichas);
        var dados = new DadosConsulta { Copias = new Dictionary<int, int> { [1] = 2 }, Favoritas = new HashSet<int> { 3 }, Recentes = new[] { 4, 1 }, Chegadas = new Dictionary<int, int> { [1] = 0, [3] = 1 } };
        string N2(string busca) => string.Join(",", consulta.Buscar(new FiltroColecao { Busca = busca }, dados).Select(c => c.Id));
        string B(string busca, Action<FiltroColecao> f = null) { var q = new FiltroColecao { Busca = busca, Ordem = OrdemColecao.Nome }; f?.Invoke(q); return string.Join(",", consulta.Buscar(q, dados).Select(c => c.Id)); }
        Ver("por nome", B("") == "2,1,4,3", B(""));
        dados.Copias = new Dictionary<int, int> { [1] = 2, [3] = 1 }; // so chega a carta que o jogador tem
        Ver("mais recentes: as que chegaram por ultimo, depois o lancamento", N2("") == "3,1,4,2" && new FiltroColecao().Ordem == OrdemColecao.MaisNovas, N2(""));
        dados.Copias = new Dictionary<int, int> { [1] = 2 };
        var saiu = Enumerable.Range(0, 3000).Select(i => RaridadeReal.Sortear("SE,UR", i / 3000.0)).GroupBy(r => r).ToDictionary(g => g.Key, g => g.Count());
        Ver("booster: a impressao menor sai mais", saiu["ultra"] == 2400 && saiu["secreta"] == 600 && RaridadeReal.Sortear("", 0.5) == "comum" && RaridadeReal.Sortear("C", 0.99) == "comum", string.Join(" ", saiu));
        Ver("filtro de raridade acha todas em que a carta saiu", B("", f => f.Raridades.Add("super")) == "1");
        Ver("busca sem acento, nome antes do texto", B("dragao igneo") == "1,2" && B("DRAGÃO") == "1,2", B("dragao igneo"));
        Ver("operadores com palavras", B("dragao atk>2000") == "2" && B("nv:4 atk<2000") == "1" && B("def<=1500") == "2,1" && B("def>=1500") == "1" && B("nv=10") == "4");
        Ver("ATK desconhecido fica fora das comparacoes", B("atk<9999") == "2,1");
        Ver("so as que tenho, favoritas e recentes", B("", f => f.SoTenho = true) == "1" && B("", f => f.Aba = AbaColecao.Favoritas) == "3" && B("", f => f.Aba = AbaColecao.Recentes) == "4,1");
        Ver("filtros combinam", B("", f => f.Atributos.Add(Atributo.Fogo)) == "1" && B("", f => f.Subtipos.Add(Subtipo.Regulador)) == "2" && B("", f => { f.Niveis.Add(4); f.Raridades.Add("comum"); }) == "2" && B("", f => f.Arquetipos.Add("Ígneo")) == "1");
        Ver("tipo Monstros deixa o adicional de fora", B("", f => f.Tipo = FiltroTipo.Monstro) == "2,1" && B("", f => f.Tipo = FiltroTipo.Adicional) == "4" && B("", f => f.Tipo = FiltroTipo.Magia) == "3");
        dados.NosDecks = new Dictionary<int, int> { [1] = 3, [3] = 1 };
        Ver("cartas dos decks salvos", B("", f => f.Decks = FiltroDecks.Usadas) == "1,3" && B("", f => f.Decks = FiltroDecks.Faltam) == "1,3" && B("atk>0", f => f.Decks = FiltroDecks.Faltam) == "1");
        dados.NosDecks = new Dictionary<int, int> { [1] = 2, [3] = 1 };
        Ver("quem ja tem as copias sai da lista do que falta", B("", f => f.Decks = FiltroDecks.Faltam) == "3");
        Previa();
        Ver("ordem por ATK", B("", f => f.Ordem = OrdemColecao.Atk) == "2,1,4,3");

        // Banco real exportado: id, alias, tipo, nivel, atk, def, atributo, nome, texto
        var reais = File.ReadLines(args[1]).Select(l => JsonDocument.Parse(l).RootElement).Select(j => new Carta { Id = j[0].GetInt32(), Raiz = j[0].GetInt32(), Nivel = j[3].GetInt32() & 255, Atk = j[4].GetInt32(), Def = j[5].GetInt32(),
            Categoria = (j[2].GetInt32() & 1) != 0 ? Categoria.Monstro : (j[2].GetInt32() & 2) != 0 ? Categoria.Magia : Categoria.Armadilha, Nome = j[7].GetString(), Texto = j[8].GetString(), Raridade = "comum" }).ToList();
        var t = Stopwatch.StartNew();
        var grande = new ColecaoConsulta(reais);
        Console.WriteLine($"      indice de {reais.Count} cartas em {t.ElapsedMilliseconds} ms");
        double pior = 0;
        foreach (var q in new[] { "", "d", "dragao", "destrua essa carta", "nv:4 atk>1800 guerreiro", "xyzabc", "invoque por invocacao especial 1 monstro do seu deck" })
        {
            var f = new FiltroColecao { Busca = q, Ordem = OrdemColecao.Atk };
            f.Niveis.UnionWith(q == "d" ? Enumerable.Range(1, 12) : Array.Empty<int>());
            grande.Buscar(f, dados);
            t.Restart();
            var n = 0;
            for (var i = 0; i < 10; i++) n = grande.Buscar(f, dados).Count;
            var ms = t.Elapsed.TotalMilliseconds / 10;
            pior = Math.Max(pior, ms);
            Console.WriteLine($"      \"{q}\": {n} cartas, {ms:0.0} ms");
        }
        Ver("busca no banco real em ate 50 ms (.NET, fora da Unity)", pior <= 50, $"pior {pior:0.0} ms");
    }

    static void Previa()
    {
        // 1 a 6: tema A (4 a 6 no adicional). 11 a 14: tema B (14 no adicional). 21 a 23: tema C. 31: sem tema. 41 e 42: apoio.
        Carta C(int id) => id is >= 1 and <= 6 ? N(id, "A", id >= 4) : id is >= 11 and <= 14 ? N(id, "B", id == 14) : id is >= 21 and <= 23 ? N(id, "C", false) : id is 41 or 42 ? N(id, "Apoio", false)
            : id == 31 ? N(id, null, false) : id == 51 ? new Carta { Id = 51, Raiz = 51, Categoria = Categoria.Magia, Arquetipos = new[] { "A" } } : null;
        Carta N(int id, string tema, bool extra) => new Carta { Id = id, Raiz = id, Arquetipos = tema == null ? Array.Empty<string>() : new[] { tema }, Subtipos = extra ? Subtipo.Fusao : Subtipo.Efeito };
        int[] V(params int[] ids) => ids.SelectMany(id => Enumerable.Repeat(id, 3)).ToArray();
        int[] E(int[] principal, int[] extra, params int[] escolhidas) => CapaDoDeck.Escolher(principal, extra, escolhidas, C);
        string Temas(int[] capa) => string.Concat(capa.Select(id => id == 0 ? "-" : C(id).Arquetipos.FirstOrDefault() ?? "?").OrderBy(t => t));
        var um = E(V(1, 2, 3, 41, 51), new[] { 4, 5, 6 });
        Ver("um arquetipo: 3 monstros do adicional", um.OrderBy(i => i).SequenceEqual(new[] { 4, 5, 6 }), string.Join(",", um));
        Ver("sem adicional, monstros do principal", E(V(51, 1, 2, 3), Array.Empty<int>()).OrderBy(i => i).SequenceEqual(new[] { 1, 2, 3 }));
        var dois = Enumerable.Range(0, 30).Select(n => E(V(1, 2, 3, 11, 12, 13).Concat(Enumerable.Repeat(31, n)).ToArray(), new[] { 4, 5, 14 })).ToList();
        Ver("dois arquetipos: 2 de um e 1 do outro", dois.All(c => Temas(c) is "AAB" or "ABB") && dois.Select(Temas).Distinct().Count() == 2, string.Join(" ", dois.Select(Temas).Distinct()));
        Ver("tres arquetipos: 1 de cada", Temas(E(V(1, 2, 11, 12, 21, 22), new[] { 4, 14 })) == "ABC");
        Ver("o mesmo deck da sempre a mesma previa", E(V(1, 2, 11, 12), new[] { 4, 14 }).SequenceEqual(E(V(1, 2, 11, 12), new[] { 4, 14 })));
        Ver("as escolhidas valem e as vagas sao automaticas", E(V(1, 2, 3), new[] { 4, 5, 6 }, 1, 31) is var c1 && c1[0] == 1 && c1.Skip(1).All(i => i is >= 4 and <= 6) && E(V(1, 2, 3), new[] { 4 }, 3, 1, 2).SequenceEqual(new[] { 3, 1, 2 }), string.Join(",", E(V(1, 2, 3), new[] { 4, 5, 6 }, 1, 31)));
        Ver("deck sem tema e deck vazio", E(new[] { 31 }, new[] { 4 }).SequenceEqual(new[] { 4, 31, 0 }) && E(Array.Empty<int>(), Array.Empty<int>()).SequenceEqual(new int[3]));
        Ver("tema so do adicional nao conta", CapaDoDeck.Predominantes(V(11, 12, 13).Concat(V(4, 5, 6)).Select(C)).SequenceEqual(new[] { "B" }));
        Ver("sem tema, vem as de mais copias", E(V(31), new[] { 14, 4, 4, 4 }).Take(2).SequenceEqual(new[] { 4, 14 }));
        var deck = new DeckAtual { Nome = "x" };
        deck.Principal.AddRange(new[] { 1, 2, 3, 11 });
        var editor = new EditorDeck(deck, new Fichas(C), new RegrasDeck(), new ListaLimites("a", "a", null));
        Ver("escolher conta como mudanca e para em 3", editor.AlternarCapa(1) && editor.AlternarCapa(2) && editor.AlternarCapa(3) && !editor.AlternarCapa(11) && editor.TemAlteracoes && editor.NaCapa(2));
        deck.Principal.Remove(2);
        Ver("carta que saiu do deck nao ocupa vaga", editor.AlternarCapa(11) && deck.Capa.SequenceEqual(new[] { 1, 3, 11 }) && RascunhoDeck.De(deck, null).capa.Count == 3);
        editor.MarcarSalvo();
        Ver("e salvar encerra", !editor.TemAlteracoes && editor.AlternarCapa(1) && editor.TemAlteracoes);
    }

    sealed class Fichas : IBancoCartas
    {
        readonly Func<int, Carta> de;
        public Fichas(Func<int, Carta> de) => this.de = de;
        public IReadOnlyList<Carta> Todas => Array.Empty<Carta>();
        public Carta De(int id) => de(id);
    }
}
