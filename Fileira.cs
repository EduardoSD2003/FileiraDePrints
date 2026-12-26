// Fileira de Prints: guarda os últimos prints copiados pelo Flameshot.
// Compile com compilar.cmd (usa o compilador C# 5 que já vem no Windows).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualBasic.FileIO;

// Arquivos da fileira. Só mexe em arquivos com o nome que ela mesma cria.
class Loja
{
    const string Formato = "yyyyMMdd_HHmmss_fff";
    readonly string pasta;
    readonly int maximo;

    public Loja(string pasta, int maximo)
    {
        this.pasta = pasta;
        this.maximo = maximo;
        Directory.CreateDirectory(pasta);
    }

    public string Pasta { get { return pasta; } }

    public static bool LerData(string caminho, out DateTime data)
    {
        data = DateTime.MinValue;
        string nome = Path.GetFileNameWithoutExtension(caminho);
        return nome.StartsWith("print_") && DateTime.TryParseExact(nome.Substring(6), Formato,
            CultureInfo.InvariantCulture, DateTimeStyles.None, out data);
    }

    // Do mais recente para o mais antigo.
    public List<string> Listar()
    {
        DateTime d;
        return Directory.GetFiles(pasta, "print_*.png")
            .Where(f => LerData(f, out d))
            .OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal).ToList();
    }

    // Devolve null quando é o mesmo print avisado duas vezes pelo Windows.
    public string Adicionar(Image imagem, DateTime agora, bool aoIniciar = false)
    {
        byte[] bytes;
        using (var ms = new MemoryStream()) { imagem.Save(ms, ImageFormat.Png); bytes = ms.ToArray(); }

        string ultimo = Listar().FirstOrDefault();
        DateTime data;
        if (ultimo != null && LerData(ultimo, out data) && (aoIniciar || Math.Abs((agora - data).TotalSeconds) < 3)
            && File.ReadAllBytes(ultimo).SequenceEqual(bytes)) return null;

        string destino;
        while (File.Exists(destino = Path.Combine(pasta,
            "print_" + agora.ToString(Formato, CultureInfo.InvariantCulture) + ".png")))
            agora = agora.AddMilliseconds(1);

        string temporario = destino + ".tmp";
        File.WriteAllBytes(temporario, bytes);
        File.Move(temporario, destino);

        foreach (string velho in Listar().Skip(maximo))
            try { File.Delete(velho); } catch (IOException) { }
        return destino;
    }

    public static Bitmap Abrir(string caminho)
    {
        using (var ms = new MemoryStream(File.ReadAllBytes(caminho)))
        using (var img = Image.FromStream(ms)) return new Bitmap(img);
    }
}

partial class Fileira : Form
{
    [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetClipboardOwner();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string s);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string a, string b);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);

    static readonly int MsgAbrir = RegisterWindowMessage("FileiraDePrints.Abrir");
    static readonly Color Fundo = Color.FromArgb(28, 28, 32), Cartao = Color.FromArgb(42, 42, 48),
        Texto = Color.FromArgb(235, 235, 240), Fraco = Color.FromArgb(165, 165, 175);

    readonly Loja loja;
    readonly Dictionary<string, Image> miniaturas = new Dictionary<string, Image>();
    readonly FlowLayoutPanel painel = new FlowLayoutPanel();
    readonly Label vazio = new Label();
    readonly NotifyIcon bandeja = new NotifyIcon();
    readonly ToolTip dicas = new ToolTip();
    readonly System.Windows.Forms.Timer leitura = new System.Windows.Forms.Timer { Interval = 150 };
    readonly System.Windows.Forms.Timer esconder = new System.Windows.Forms.Timer { Interval = 600 };
    readonly float escala;
    int tentativas;
    bool podeMostrar, dialogoAberto, saindo, iniciando = true;
    DateTime escondidaEm = DateTime.MinValue;

    int E(int v) { return (int)Math.Round(v * escala); }

    Fileira(Loja loja, Copias copias)
    {
        this.loja = loja;
        this.copias = copias;
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) escala = g.DpiX / 96f;

        Text = "Fileira de Prints";
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        BackColor = Fundo;
        ForeColor = Texto;
        Font = new Font("Segoe UI", 9f);

        painel.Dock = DockStyle.Fill;
        painel.WrapContents = false;
        painel.AutoScroll = true;
        painel.Padding = new Padding(E(6), 0, E(6), 0);
        painel.HandleCreated += delegate { SetWindowTheme(painel.Handle, "DarkMode_Explorer", null); };
        vazio.Dock = DockStyle.Fill;
        vazio.TextAlign = ContentAlignment.MiddleCenter;
        vazio.ForeColor = Fraco;
        Controls.Add(painel);
        Controls.Add(vazio);
        Controls.Add(CriarTopo());

        KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Esconder(); };
        Deactivate += delegate { if (!dialogoAberto) Esconder(); };
        leitura.Tick += delegate { LerAreaDeTransferencia(); };
        esconder.Tick += delegate { esconder.Stop(); Esconder(); };

        var menu = new ContextMenuStrip();
        menu.Items.Add("Abrir fileira (Ctrl + Print)", null, delegate { Mostrar(); });
        menu.Items.Add("Abrir pasta dos prints", null, delegate { Process.Start("explorer.exe", "\"" + loja.Pasta + "\""); });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Sair", null, delegate { saindo = true; Close(); });
        bandeja.Text = "Fileira de Prints (Ctrl + Print)";
        bandeja.Icon = CriarIcone();
        bandeja.ContextMenuStrip = menu;
        bandeja.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Alternar(); };
        bandeja.Visible = true;
    }

    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; p.ExStyle |= 0x80; return p; } // fora do Alt+Tab
    }

    // Começa escondida, mas com janela criada para receber o atalho e os avisos.
    protected override void SetVisibleCore(bool visivel)
    {
        if (!podeMostrar) { if (!IsHandleCreated) CreateHandle(); visivel = false; }
        base.SetVisibleCore(visivel);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int redondo = 2;
        DwmSetWindowAttribute(Handle, 33, ref redondo, 4);
        AddClipboardFormatListener(Handle);
        leitura.Start(); // aproveita o print copiado antes de o programa abrir
        if (!RegisterHotKey(Handle, 1, 0x4002, 0x2C)) // Ctrl + Print, sem repetir
            bandeja.ShowBalloonTip(8000, "Fileira de Prints",
                "Outro programa está usando Ctrl + Print. Abra a fileira por este ícone.", ToolTipIcon.Warning);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && !saindo) { e.Cancel = true; Esconder(); return; }
        UnregisterHotKey(Handle, 1);
        bandeja.Visible = false;
        base.OnFormClosing(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x31D && !CopiaMinha()) { tentativas = 0; iniciando = false; leitura.Stop(); leitura.Start(); }
        else if (m.Msg == 0x312) Alternar();
        else if (m.Msg == MsgAbrir) Mostrar();
        base.WndProc(ref m);
    }

    void Avisar(string texto) { bandeja.ShowBalloonTip(6000, "Fileira de Prints", texto, ToolTipIcon.Warning); }

    void Alternar()
    {
        // Clicar no ícone tira o foco e já esconde a fileira; não reabrir nesse mesmo clique.
        if (Visible) Esconder();
        else if ((DateTime.Now - escondidaEm).TotalMilliseconds > 250) Mostrar();
    }

    void Esconder() { if (Visible) { escondidaEm = DateTime.Now; Hide(); } }

    void Mostrar()
    {
        if (dialogoAberto) return;
        esconder.Stop();
        Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
        int altura = E(260), margem = E(12);
        Bounds = new Rectangle(area.X + margem, area.Bottom - altura - margem, area.Width - 2 * margem, altura);
        MudarAba(emCopiados);
        podeMostrar = true;
        Show();
        Activate();
        SetForegroundWindow(Handle);
    }

    Button Botao(string texto, int posicao)
    {
        var b = new Button
        {
            Text = texto, FlatStyle = FlatStyle.Flat, ForeColor = Texto, BackColor = Color.FromArgb(58, 58, 66),
            Bounds = new Rectangle(E(4) + posicao * E(71), E(147), E(69), E(29)), Cursor = Cursors.Hand
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(82, 82, 94);
        return b;
    }

    static Icon CriarIcone()
    {
        using (var b = new Bitmap(32, 32))
        {
            using (Graphics g = Graphics.FromImage(b))
            using (var caneta = new Pen(Color.White, 2))
            using (var roxo = new SolidBrush(Color.FromArgb(150, 80, 220)))
            {
                g.FillRectangle(roxo, 9, 3, 20, 17);
                g.DrawRectangle(caneta, 9, 3, 20, 17);
                g.FillRectangle(roxo, 3, 11, 20, 17);
                g.DrawRectangle(caneta, 3, 11, 20, 17);
            }
            return Icon.FromHandle(b.GetHicon());
        }
    }

    [STAThread]
    static void Main(string[] args)
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if (args.Length == 0 && !new Instalador(Microsoft.Win32.Registry.CurrentUser).Verificar(Application.ExecutablePath)) return;
        bool primeira;
        using (new Mutex(true, "FileiraDePrints.Unica", out primeira))
        {
            // Já está aberta: só pede para ela aparecer.
            if (!primeira) { PostMessage((IntPtr)0xFFFF, MsgAbrir, IntPtr.Zero, IntPtr.Zero); return; }
            string pasta = args.Length > 0 ? args[0] : Application.StartupPath; // outra pasta: usado em testes
            Application.Run(new Fileira(new Loja(Path.Combine(pasta, "prints"), 50), new Copias(Path.Combine(pasta, "copiados"), 50)));
        }
    }
}
