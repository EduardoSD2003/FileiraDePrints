// As duas abas da fileira (Prints e Copiados), os cartões e o que cada botão faz.
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.VisualBasic.FileIO;

partial class Fileira
{
    readonly Copias copias;
    readonly Label dica = new Label();
    Button abaPrints, abaCopiados;
    bool emCopiados;

    // ---- Entrada: o que chega pela área de transferência ----

    static readonly int MeuPid = Process.GetCurrentProcess().Id;

    static bool CopiaMinha() { return PidDoDono() == MeuPid; }

    static int PidDoDono()
    {
        uint pid;
        GetWindowThreadProcessId(GetClipboardOwner(), out pid);
        return (int)pid;
    }

    static bool DonoEhFlameshot()
    {
        int pid = PidDoDono();
        if (pid == 0) return false;
        try { using (var p = Process.GetProcessById(pid)) return p.ProcessName.StartsWith("flameshot", StringComparison.OrdinalIgnoreCase); }
        catch (Exception) { return false; }
    }

    void LerAreaDeTransferencia()
    {
        leitura.Stop();
        try
        {
            if (CopiaMinha() || (iniciando && PidDoDono() == 0)) return; // sem dono: sobra de antes de abrir
            bool mudou = (DonoEhFlameshot() && Clipboard.ContainsImage()) ? GuardarPrint() : GuardarCopia();
            iniciando = false;
            if (mudou && Visible) Montar();
        }
        catch (ExternalException) { if (++tentativas < 8) leitura.Start(); } // ocupada por outro programa
        catch (Exception ex) { Avisar("Não consegui guardar o que foi copiado: " + ex.Message); }
    }

    bool GuardarPrint()
    {
        using (Image img = Clipboard.GetImage())
            return img != null && loja.Adicionar(img, DateTime.Now, iniciando) != null;
    }

    bool GuardarCopia()
    {
        IDataObject dados = Clipboard.GetDataObject();
        if (dados == null || Copias.EhSecreto(dados)) return false;
        if (Clipboard.ContainsFileDropList())
            return copias.AdicionarArquivos(Clipboard.GetFileDropList().Cast<string>(), DateTime.Now, iniciando);
        // Texto antes de imagem: o Excel, por exemplo, copia os dois juntos.
        if (Clipboard.ContainsText()) return copias.AdicionarTexto(Clipboard.GetText(), DateTime.Now, iniciando);
        if (!Clipboard.ContainsImage()) return false;
        using (Image img = Clipboard.GetImage())
            return img != null && copias.AdicionarImagem(img, DateTime.Now, iniciando);
    }

    // ---- Tela ----

    Control CriarTopo()
    {
        var topo = new Panel { Dock = DockStyle.Top, Height = E(38) };
        abaPrints = CriarAba("Prints", 0);
        abaCopiados = CriarAba("Copiados", 1);
        abaPrints.Click += delegate { MudarAba(false); };
        abaCopiados.Click += delegate { MudarAba(true); };
        dica.Text = "Clique em um item para copiar de novo. Esc fecha.";
        dica.ForeColor = Fraco;
        dica.TextAlign = ContentAlignment.MiddleLeft;
        dica.Bounds = new Rectangle(E(224), E(5), E(420), E(28));
        topo.Controls.AddRange(new Control[] { abaPrints, abaCopiados, dica });
        PintarAbas();
        return topo;
    }

    Button CriarAba(string texto, int posicao)
    {
        var b = new Button
        {
            Text = texto, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
            Bounds = new Rectangle(E(12) + posicao * E(102), E(5), E(98), E(28))
        };
        b.FlatAppearance.BorderSize = 0;
        return b;
    }

    void PintarAbas()
    {
        foreach (Button b in new[] { abaPrints, abaCopiados })
        {
            bool ativa = (b == abaCopiados) == emCopiados;
            b.BackColor = ativa ? Color.FromArgb(118, 62, 178) : Cartao;
            b.ForeColor = ativa ? Color.White : Fraco;
        }
    }

    void MudarAba(bool paraCopiados)
    {
        emCopiados = paraCopiados;
        PintarAbas();
        Montar();
        painel.AutoScrollPosition = Point.Empty;
    }

    void Montar()
    {
        List<string> prints = loja.Listar();
        List<Copia> copiados = copias.Listar();
        painel.SuspendLayout();
        while (painel.Controls.Count > 0) painel.Controls[0].Dispose();
        foreach (string sumiu in miniaturas.Keys.Except(prints).Except(copiados.Select(c => c.Caminho)).ToList())
        {
            miniaturas[sumiu].Dispose();
            miniaturas.Remove(sumiu);
        }
        if (emCopiados) foreach (Copia c in copiados) Incluir(() => CartaoDeCopia(c));
        else foreach (string p in prints) Incluir(() => CartaoDePrint(p));
        painel.ResumeLayout();

        bool semItens = painel.Controls.Count == 0;
        vazio.Text = emCopiados ? "Nada copiado ainda. Copie algo com Ctrl + C."
            : "Nenhum print ainda. Aperte Print, selecione a área e copie.";
        vazio.Visible = semItens;
        painel.Visible = !semItens;
    }

    void Incluir(Func<Control> criar)
    {
        try { painel.Controls.Add(criar()); }
        catch (Exception) { } // item danificado não impede os outros
    }

    void Remontar()
    {
        // Depois do clique, porque o botão clicado também é destruído.
        BeginInvoke((Action)delegate
        {
            int rolagem = -painel.AutoScrollPosition.X;
            Montar();
            painel.AutoScrollPosition = new Point(rolagem, 0);
        });
    }

    Control CartaoDePrint(string caminho)
    {
        DateTime data;
        Loja.LerData(caminho, out data);
        return CriarCartao(VerImagem(caminho, () => Loja.Abrir(caminho)), data,
            () => PorImagem(File.ReadAllBytes(caminho)),
            "Salvar", () => SalvarImagem(File.ReadAllBytes(caminho), "Print", data),
            () => FileSystem.DeleteFile(caminho, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin), "Envia para a Lixeira");
    }

    Control CartaoDeCopia(Copia c)
    {
        Action excluir = () => copias.Remover(c);
        const string aviso = "Apaga de vez deste histórico";
        if (c.Tipo == Copias.TipoImagem)
            return CriarCartao(VerImagem(c.Caminho, () => copias.AbrirImagem(c)), c.Data,
                () => PorImagem(copias.Bytes(c)), "Salvar", () => SalvarImagem(copias.Bytes(c), "Imagem", c.Data), excluir, aviso);
        if (c.Tipo == Copias.TipoArquivos)
        {
            string titulo = c.Arquivos.Length == 1 ? "1 arquivo ou pasta" : c.Arquivos.Length + " arquivos ou pastas";
            string nomes = string.Join("\n", c.Arquivos.Take(8).Select(a => Path.GetFileName(a.TrimEnd('\\')) == "" ? a : Path.GetFileName(a.TrimEnd('\\'))));
            return CriarCartao(VerTexto(titulo + "\n\n" + nomes), c.Data, () => PorArquivos(c.Arquivos),
                "Ver pasta", () => AbrirPasta(c.Arquivos[0]), excluir, aviso);
        }
        return CriarCartao(VerTexto(c.Texto), c.Data, () => Clipboard.SetDataObject(c.Texto, true, 8, 60),
            "Salvar", () => SalvarTexto(c), excluir, aviso);
    }

    Control VerImagem(string chave, Func<Bitmap> abrir)
    {
        return new PictureBox { Image = Miniatura(chave, abrir), SizeMode = PictureBoxSizeMode.CenterImage, BackColor = Color.FromArgb(18, 18, 20) };
    }

    Control VerTexto(string texto)
    {
        string t = texto.Length > 600 ? texto.Substring(0, 600) : texto;
        return new Label
        {
            Text = t.Trim().Replace("\t", "    "), UseMnemonic = false, AutoEllipsis = true,
            BackColor = Color.FromArgb(18, 18, 20), ForeColor = Texto, Padding = new Padding(E(6))
        };
    }

    Image Miniatura(string chave, Func<Bitmap> abrir)
    {
        Image pronta;
        if (miniaturas.TryGetValue(chave, out pronta)) return pronta;
        using (Bitmap b = abrir())
        {
            double f = Math.Min(1.0, Math.Min(E(220) / (double)b.Width, E(124) / (double)b.Height));
            var mini = new Bitmap(Math.Max(1, (int)(b.Width * f)), Math.Max(1, (int)(b.Height * f)));
            using (Graphics g = Graphics.FromImage(mini))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(b, 0, 0, mini.Width, mini.Height);
            }
            return miniaturas[chave] = mini;
        }
    }

    Control CriarCartao(Control conteudo, DateTime data, Action copiar, string nomeExtra, Action extra, Action excluir, string avisoExcluir)
    {
        int largura = E(220);
        conteudo.Bounds = new Rectangle(0, 0, largura, E(124));
        conteudo.Cursor = Cursors.Hand;
        string dia = data.Date == DateTime.Today ? "Hoje" : data.Date == DateTime.Today.AddDays(-1) ? "Ontem" : data.ToString("dd/MM/yyyy");
        var hora = new Label
        {
            Text = dia + ", " + data.ToString("HH:mm"), ForeColor = Fraco, TextAlign = ContentAlignment.MiddleLeft,
            Bounds = new Rectangle(E(6), E(125), largura - E(12), E(20))
        };
        Button bCopiar = Botao("Copiar", 0), bExtra = Botao(nomeExtra, 1), bExcluir = Botao("Excluir", 2);
        EventHandler aoCopiar = delegate
        {
            if (!Tentar("copiar", copiar)) return;
            bCopiar.Text = "Copiado!";
            esconder.Stop();
            esconder.Start();
        };
        bCopiar.Click += aoCopiar;
        conteudo.Click += aoCopiar;
        bExtra.Click += delegate { Tentar(nomeExtra.ToLower(), extra); };
        bExcluir.Click += delegate { Tentar("excluir", excluir); Remontar(); };
        dicas.SetToolTip(bExcluir, avisoExcluir);

        var cartao = new Panel { Size = new Size(largura, E(180)), BackColor = Cartao, Margin = new Padding(E(6), E(4), E(6), E(4)) };
        cartao.Controls.AddRange(new Control[] { bCopiar, bExtra, bExcluir, conteudo, hora });
        return cartao;
    }

    // ---- Ações ----

    bool Tentar(string oQue, Action acao)
    {
        try { acao(); return true; }
        catch (Exception ex) { Avisar("Não consegui " + oQue + ": " + ex.Message); return false; }
    }

    static void PorImagem(byte[] bytes)
    {
        using (var ms = new MemoryStream(bytes))
        using (var img = Image.FromStream(ms))
        using (var b = new Bitmap(img))
        using (var png = new MemoryStream(bytes))
        {
            var dados = new DataObject();
            dados.SetData(DataFormats.Bitmap, true, b);
            dados.SetData("PNG", false, png);
            Clipboard.SetDataObject(dados, true, 8, 60);
        }
    }

    static void PorArquivos(string[] arquivos)
    {
        string[] existem = arquivos.Where(a => File.Exists(a) || Directory.Exists(a)).ToArray();
        if (existem.Length == 0) throw new IOException("o arquivo foi movido ou apagado.");
        var lista = new StringCollection();
        lista.AddRange(existem);
        var dados = new DataObject();
        dados.SetFileDropList(lista);
        Clipboard.SetDataObject(dados, true, 8, 60);
    }

    static void AbrirPasta(string arquivo)
    {
        if (!File.Exists(arquivo) && !Directory.Exists(arquivo)) throw new IOException("o arquivo foi movido ou apagado.");
        Process.Start("explorer.exe", "/select,\"" + arquivo + "\"");
    }

    void SalvarImagem(byte[] bytes, string nome, DateTime data)
    {
        SalvarComo("Imagem PNG|*.png|Imagem JPG|*.jpg", nome, data, Environment.SpecialFolder.MyPictures, destino =>
        {
            if (Path.GetExtension(destino).ToLowerInvariant() != ".jpg") { File.WriteAllBytes(destino, bytes); return; }
            using (var ms = new MemoryStream(bytes))
            using (var img = Image.FromStream(ms)) img.Save(destino, ImageFormat.Jpeg);
        });
    }

    void SalvarTexto(Copia c)
    {
        SalvarComo("Texto|*.txt", "Texto", c.Data, Environment.SpecialFolder.MyDocuments,
            destino => File.WriteAllText(destino, c.Texto, new UTF8Encoding(true)));
    }

    void SalvarComo(string filtro, string nome, DateTime data, Environment.SpecialFolder pasta, Action<string> gravar)
    {
        dialogoAberto = true;
        try
        {
            using (var d = new SaveFileDialog())
            {
                d.Title = "Salvar da fileira";
                d.Filter = filtro;
                d.FileName = nome + " " + data.ToString("yyyy-MM-dd HH-mm-ss");
                d.InitialDirectory = Environment.GetFolderPath(pasta);
                if (d.ShowDialog(this) == DialogResult.OK) gravar(d.FileName);
            }
        }
        finally { dialogoAberto = false; Activate(); }
    }
}
