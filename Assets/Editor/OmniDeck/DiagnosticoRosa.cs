using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace OmniDeck.EditorTools
{
    /// <summary>Lista em logs/rosa.txt os efeitos cujo material nao veio nos pacotes (aparecem como quadrado rosa).</summary>
    public static class DiagnosticoRosa
    {
        public static void Listar()
        {
            const string pasta = "D:/Games/OmniDeck/resources/StandaloneWindows64/MasterDuel/Built-in/";
            var s = new StringBuilder();
            var pacotes = new[] { "shaders", "materials", "sprites", "duel", "outduel" }.Select(n => AssetBundle.LoadFromFile(pasta + n)).ToList();
            foreach (var b in pacotes)
                foreach (var a in b.GetAllAssetNames().Where(a => a.EndsWith(".mat")))
                    s.AppendLine($"MAT {b.name} {a}");
            foreach (var b in pacotes)
                foreach (var a in b.GetAllAssetNames().Where(a => a.EndsWith(".prefab")))
                {
                    var p = b.LoadAsset<GameObject>(a);
                    if (p == null) { s.AppendLine("SEMPREFAB " + a); continue; }
                    foreach (var r in p.GetComponentsInChildren<Renderer>(true))
                    {
                        var ms = r.sharedMaterials;
                        if (!r.enabled || ms.Length > 0 && ms[0] != null && !a.Contains("phasebutton")) continue;
                        var lista = new SerializedObject(r).FindProperty("m_Materials");
                        var ids = Enumerable.Range(0, lista.arraySize).Select(i => lista.GetArrayElementAtIndex(i).objectReferenceInstanceIDValue);
                        var modo = r is ParticleSystemRenderer q ? q.renderMode.ToString() : "";
                        s.AppendLine($"{(ms.Length == 0 ? "ZERO" : ms[0] == null ? "NULO" : "ok")} {a} :: {r.name} [{r.GetType().Name} {modo}] ids {string.Join(",", ids)} mats {string.Join(",", ms.Select(m => m == null ? "null" : m.name))}");
                    }
                }
            File.WriteAllText("D:/Games/OmniDeck/logs/rosa.txt", s.ToString());
            foreach (var b in pacotes) b.Unload(true);
        }
    }
}
