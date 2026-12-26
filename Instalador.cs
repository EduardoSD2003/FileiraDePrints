// Primeira abertura em um computador: instala a fileira e o Flameshot, sempre com permissão.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

class Instalador
{
    const string Nome = "FileiraDePrints", Titulo = "Fileira de Prints";
    const string ChaveRun = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ChaveTeclado = @"Control Panel\Keyboard";
    readonly RegistryKey raiz;

    public Instalador(RegistryKey raiz) { this.raiz = raiz; }

    static string PastaPadrao
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Nome); }
    }

    static string ExeDoFlameshot
    {
        get
        {
            string pf = Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            return Path.Combine(pf, @"Flameshot\bin\flameshot.exe");
        }
    }

    // Caminho do programa que já inicia com o Windows, ou null.
    public string InstaladoEm()
    {
        using (RegistryKey k = raiz.OpenSubKey(ChaveRun))
        {
            string v = k == null ? null : k.GetValue(Nome) as string;
            v = v == null ? null : v.Trim().Trim('"');
            return !string.IsNullOrEmpty(v) && File.Exists(v) ? v : null;
        }
    }

    // Devolve false quando este processo deve terminar.
    public bool Verificar(string exeAtual)
    {
        string instalado = InstaladoEm();
        if (string.Equals(instalado, exeAtual, StringComparison.OrdinalIgnoreCase)) return true;

        bool temFlameshot = File.Exists(ExeDoFlameshot);
        string pergunta = (instalado == null ? "Instalar a Fileira de Prints neste computador?" : "Atualizar a Fileira de Prints já instalada?")
            + "\n\nSe você clicar em Sim:"
            + (temFlameshot ? "" : "\n•  o Flameshot, programa gratuito de captura de tela, será baixado da fonte oficial e instalado, com a aceitação dos termos dele (o Windows vai pedir permissão)")
            + "\n•  a tecla Print passará a abrir o Flameshot, no lugar da ferramenta do Windows"
            + "\n•  o Flameshot vai capturar direto a tela onde está o mouse"
            + "\n•  Ctrl + Print abrirá o histórico dos últimos 50 prints e dos últimos 50 itens copiados com Ctrl + C, guardado só neste computador"
            + "\n•  os dois programas vão iniciar com o Windows"
            + "\n\nNão: apenas abre a fileira agora, sem instalar nada.";
        DialogResult r = MessageBox.Show(pergunta, Titulo, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (r == DialogResult.No) return true;
        if (r != DialogResult.Yes) return false;

        try
        {
            if (!temFlameshot) temFlameshot = BaixarFlameshot();
            string destino = instalado ?? Path.Combine(PastaPadrao, Nome + ".exe");
            Copiar(exeAtual, destino);
            IniciarComWindows(Nome, destino);
            if (temFlameshot)
            {
                ConfigurarFlameshot(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"flameshot\flameshot.ini"));
                LiberarTeclaPrint();
                IniciarComWindows("Flameshot", ExeDoFlameshot);
                if (Process.GetProcessesByName("flameshot").Length == 0) Process.Start(ExeDoFlameshot);
            }
            Process.Start(destino);
            if (temFlameshot)
                MessageBox.Show("Tudo instalado.\n\nReinicie o computador para a tecla Print passar a abrir o Flameshot.\n\n"
                    + "Print: captura a tela. Selecione a área e copie com Ctrl + C.\nCtrl + Print: abre o histórico.", Titulo, MessageBoxButtons.OK, MessageBoxIcon.Information);
            else
            {
                MessageBox.Show("A fileira foi instalada, mas o Flameshot não.\n\nVou abrir o site oficial. Instale o Flameshot e depois abra de novo este arquivo que você baixou.", Titulo, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Process.Start("https://flameshot.org/#download");
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show("Não consegui terminar a instalação: " + ex.Message, Titulo, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        return false;
    }

    // Usa o winget, o instalador de programas do próprio Windows, que confere o arquivo oficial.
    static bool BaixarFlameshot()
    {
        string winget = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\winget.exe");
        try
        {
            var inicio = new ProcessStartInfo(winget, "install --id Flameshot.Flameshot --exact --source winget --accept-source-agreements --accept-package-agreements");
            inicio.UseShellExecute = false; // abre uma janela com o andamento
            using (Process p = Process.Start(inicio)) p.WaitForExit();
        }
        catch (System.ComponentModel.Win32Exception) { } // Windows sem winget
        return File.Exists(ExeDoFlameshot);
    }

    public static void Copiar(string origem, string destino)
    {
        foreach (Process p in Process.GetProcessesByName(Nome))
            using (p)
                try
                {
                    if (!string.Equals(p.MainModule.FileName, destino, StringComparison.OrdinalIgnoreCase)) continue;
                    p.Kill(); // versão antiga aberta impede a atualização
                    p.WaitForExit(5000);
                }
                catch (InvalidOperationException) { } // já fechou
        Directory.CreateDirectory(Path.GetDirectoryName(destino));
        File.Copy(origem, destino, true);
    }

    public void IniciarComWindows(string nome, string exe)
    {
        using (RegistryKey k = raiz.CreateSubKey(ChaveRun)) k.SetValue(nome, "\"" + exe + "\"");
    }

    public void LiberarTeclaPrint()
    {
        using (RegistryKey k = raiz.CreateSubKey(ChaveTeclado)) k.SetValue("PrintScreenKeyForSnippingEnabled", 0, RegistryValueKind.DWord);
    }

    // Acrescenta só a opção que falta, sem mexer nas outras preferências da pessoa.
    public static void ConfigurarFlameshot(string ini)
    {
        const string chave = "captureActiveMonitor=";
        Directory.CreateDirectory(Path.GetDirectoryName(ini));
        List<string> linhas = File.Exists(ini) ? File.ReadAllLines(ini).ToList() : new List<string>();
        int geral = linhas.FindIndex(l => l.Trim() == "[General]");
        if (geral < 0) { linhas.Insert(0, "[General]"); geral = 0; }
        int fim = linhas.FindIndex(geral + 1, l => l.StartsWith("["));
        if (fim < 0) fim = linhas.Count;
        int atual = linhas.FindIndex(geral + 1, fim - geral - 1, l => l.StartsWith(chave));
        if (atual >= 0) linhas[atual] = chave + "true";
        else linhas.Insert(geral + 1, chave + "true");
        File.WriteAllLines(ini, linhas, new UTF8Encoding(false));
    }
}
