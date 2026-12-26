// Histórico do que foi copiado com Ctrl + C: textos, imagens e arquivos.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

class Copia
{
    public string Caminho, Tipo, Hash;
    public string Texto;    // texto copiado, ou um caminho de arquivo por linha
    public DateTime Data;
    public string[] Arquivos { get { return Texto.Split('\n'); } }
}

// Cada item é um arquivo criptografado, que só a conta do Windows que o criou consegue abrir.
class Copias
{
    public const string TipoTexto = ".texto", TipoArquivos = ".arquivos", TipoImagem = ".imagem";
    const string Formato = "yyyyMMdd_HHmmss_fff";
    const int MaximoDeLetras = 2000000;
    readonly string pasta;
    readonly int maximo;
    readonly List<Copia> itens = new List<Copia>(); // do mais recente para o mais antigo

    public Copias(string pasta, int maximo)
    {
        this.pasta = pasta;
        this.maximo = maximo;
        Directory.CreateDirectory(pasta);
        foreach (string f in Directory.GetFiles(pasta, "copia_*"))
        {
            string tipo = Path.GetExtension(f), nome = Path.GetFileNameWithoutExtension(f);
            DateTime data;
            if (tipo != TipoTexto && tipo != TipoArquivos && tipo != TipoImagem) continue;
            if (!DateTime.TryParseExact(nome.Substring(6), Formato, CultureInfo.InvariantCulture, DateTimeStyles.None, out data)) continue;
            try { itens.Add(Criar(f, tipo, Ler(f), data)); }
            catch (Exception) { } // danificado ou de outra conta: deixa o arquivo quieto
        }
        itens.Sort((a, b) => b.Data.CompareTo(a.Data));
    }

    public List<Copia> Listar() { return itens.ToList(); }

    public bool AdicionarTexto(string texto, DateTime agora, bool aoIniciar = false)
    {
        if (string.IsNullOrWhiteSpace(texto) || texto.Length > MaximoDeLetras) return false;
        return Guardar(TipoTexto, Encoding.UTF8.GetBytes(texto), agora, aoIniciar);
    }

    public bool AdicionarArquivos(IEnumerable<string> arquivos, DateTime agora, bool aoIniciar = false)
    {
        string lista = string.Join("\n", arquivos);
        return lista.Length > 0 && Guardar(TipoArquivos, Encoding.UTF8.GetBytes(lista), agora, aoIniciar);
    }

    public bool AdicionarImagem(Image imagem, DateTime agora, bool aoIniciar = false)
    {
        using (var ms = new MemoryStream())
        {
            imagem.Save(ms, ImageFormat.Png);
            return Guardar(TipoImagem, ms.ToArray(), agora, aoIniciar);
        }
    }

    // Copiar de novo a mesma coisa só a leva para o começo da fileira.
    bool Guardar(string tipo, byte[] bytes, DateTime agora, bool aoIniciar)
    {
        string hash = Resumo(tipo, bytes);
        Copia repetida = itens.FirstOrDefault(c => c.Hash == hash);
        if (repetida != null && aoIniciar) return false;

        string destino;
        while (File.Exists(destino = Path.Combine(pasta, "copia_" + agora.ToString(Formato, CultureInfo.InvariantCulture) + tipo)))
            agora = agora.AddMilliseconds(1);
        string temporario = destino + ".tmp";
        File.WriteAllBytes(temporario, ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser));
        File.Move(temporario, destino);

        if (repetida != null) Remover(repetida);
        itens.Insert(0, Criar(destino, tipo, bytes, agora));
        foreach (Copia velha in itens.Skip(maximo).ToList())
            try { Remover(velha); } catch (IOException) { }
        return true;
    }

    public void Remover(Copia c)
    {
        File.Delete(c.Caminho);
        itens.Remove(c);
    }

    public byte[] Bytes(Copia c) { return Ler(c.Caminho); }

    public Bitmap AbrirImagem(Copia c)
    {
        using (var ms = new MemoryStream(Bytes(c)))
        using (var img = Image.FromStream(ms)) return new Bitmap(img);
    }

    // Gerenciadores de senha marcam o que copiam para não entrar em históricos.
    public static bool EhSecreto(IDataObject dados)
    {
        string[] formatos = dados.GetFormats(false);
        if (formatos.Contains("ExcludeClipboardContentFromMonitorProcessing") || formatos.Contains("Clipboard Viewer Ignore")) return true;
        if (!formatos.Contains("CanIncludeInClipboardHistory")) return false;
        var ms = dados.GetData("CanIncludeInClipboardHistory") as MemoryStream;
        return ms == null || ms.ToArray().All(b => b == 0);
    }

    static Copia Criar(string caminho, string tipo, byte[] bytes, DateTime data)
    {
        return new Copia
        {
            Caminho = caminho, Tipo = tipo, Data = data, Hash = Resumo(tipo, bytes),
            Texto = tipo == TipoImagem ? "" : Encoding.UTF8.GetString(bytes)
        };
    }

    static byte[] Ler(string caminho) { return ProtectedData.Unprotect(File.ReadAllBytes(caminho), null, DataProtectionScope.CurrentUser); }

    static string Resumo(string tipo, byte[] bytes)
    {
        using (var sha = SHA256.Create()) return tipo + Convert.ToBase64String(sha.ComputeHash(bytes));
    }
}
