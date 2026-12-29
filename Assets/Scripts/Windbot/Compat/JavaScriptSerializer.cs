using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;

// O WindBot registra a depuracao com o JSON do .NET Framework, que o Unity nao tem. Mesma interface, por cima do Newtonsoft.
namespace System.Web.Script.Serialization
{
    internal abstract class JavaScriptConverter
    {
        public abstract IEnumerable<Type> SupportedTypes { get; }
        public abstract object Deserialize(IDictionary<string, object> dictionary, Type type, JavaScriptSerializer serializer);
        public abstract IDictionary<string, object> Serialize(object obj, JavaScriptSerializer serializer);
    }

    internal sealed class JavaScriptSerializer
    {
        readonly JsonSerializerSettings ajustes = new JsonSerializerSettings();
        public int MaxJsonLength { get; set; } = 2097152;

        public void RegisterConverters(IEnumerable<JavaScriptConverter> converters)
        {
            foreach (var c in converters)
                ajustes.Converters.Add(new Ponte(c, this));
        }

        public string Serialize(object obj) => JsonConvert.SerializeObject(obj, ajustes);
        public void Serialize(object obj, StringBuilder output) => output.Append(Serialize(obj));

        sealed class Ponte : JsonConverter
        {
            readonly JavaScriptConverter conversor;
            readonly JavaScriptSerializer dono;
            readonly HashSet<Type> tipos;
            public Ponte(JavaScriptConverter conversor, JavaScriptSerializer dono) => (this.conversor, this.dono, tipos) = (conversor, dono, new HashSet<Type>(conversor.SupportedTypes));
            public override bool CanRead => false;
            public override bool CanConvert(Type tipo) => tipos.Contains(tipo);
            public override object ReadJson(JsonReader reader, Type tipo, object valor, JsonSerializer serializer) => throw new NotSupportedException();
            public override void WriteJson(JsonWriter writer, object valor, JsonSerializer serializer) => serializer.Serialize(writer, conversor.Serialize(valor, dono));
        }
    }
}
