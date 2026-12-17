using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Windows.Forms;

internal static class Patch
{
    internal const string OriginalHash = "1095741496C42D2E9EC91C16A11AD4D646D93524CE411AB381F6C0CF16D36531";
    internal const string PatchedHash = "A846E69ABA6CAC5C656111A8C0FC0BA2FC421D76C6FA2E69FF1F1AC699BEB203";
    internal const int Offset = 0x16C70;
    private static readonly byte[] Bytes = new byte[] {
        0xE8,0x7B,0xE2,0xFE,0xFF,
        0xC7,0x00,0x94,0xAA,0x49,0x00,
        0x89,0x48,0x3C,0x89,0x48,0x40,
        0x89,0x48,0x44,0x89,0x48,0x48,
        0x49,0x89,0x48,0x30,0x89,0x48,0x34,0xC3,0x90
    };

    internal static string Hash(byte[] bytes)
    {
        using (SHA256 sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
    }

    private static string FileHash(string path)
    {
        return Hash(File.ReadAllBytes(path));
    }

    private static void CheckGameClosed()
    {
        Process[] processes = Process.GetProcessesByName("trybog");
        bool running = processes.Length > 0;
        foreach (Process p in processes) p.Dispose();
        if (running) throw new InvalidOperationException("Сначала закройте игру.");
    }

    private static void ReplaceVerified(string path, byte[] result, string inputHash, string outputHash)
    {
        if (Hash(result) != outputHash)
            throw new InvalidOperationException("Контрольная сумма результата не совпала. Изменения не внесены.");

        string temp = Path.Combine(Path.GetDirectoryName(path), "forestfix-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (FileStream f = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                f.Write(result, 0, result.Length);
                f.Flush(true);
            }
            if (FileHash(temp) != outputHash)
                throw new IOException("Не удалось проверить временный файл.");
            CheckGameClosed();
            if (FileHash(path) != inputHash)
                throw new IOException("Файл игры изменился во время проверки. Операция отменена.");
            // Replaces the executable only after verifying the candidate.
            File.Replace(temp, path, null);
            if (FileHash(path) != outputHash)
                throw new IOException("Не удалось подтвердить результат. Проверьте резервную копию.");
        }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
        }
    }

    internal static string Run(string path, bool restore)
    {
        CheckGameClosed();
        if (String.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Выберите файл trybog.exe.");
        path = Path.GetFullPath(path);
        if (!String.Equals(Path.GetFileName(path), "trybog.exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
            throw new ArgumentException("Укажите существующий файл trybog.exe.");

        byte[] current = File.ReadAllBytes(path);
        string currentHash = Hash(current);
        string backup = path + ".forestfix.bak";

        if (restore)
        {
            if (currentHash == OriginalHash) return "Оригинальная версия уже установлена.";
            if (currentHash != PatchedHash)
                throw new InvalidOperationException("Файл не соответствует версии с этим патчем. Изменения не внесены.");
            if (!File.Exists(backup))
                throw new FileNotFoundException("Резервная копия не найдена: " + backup);
            byte[] original = File.ReadAllBytes(backup);
            if (Hash(original) != OriginalHash)
                throw new InvalidOperationException("Резервная копия не соответствует оригиналу.");
            ReplaceVerified(path, original, PatchedHash, OriginalHash);
            return "Оригинальный файл восстановлен.";
        }

        if (currentHash == PatchedHash) return "Патч уже установлен.";
        if (currentHash != OriginalHash)
            throw new InvalidOperationException("Неподдерживаемая версия игры. Изменения не внесены.\r\nSHA256: " + currentHash);

        byte[] result = (byte[])current.Clone();
        Array.Copy(Bytes, 0, result, Offset, Bytes.Length);
        if (Hash(result) != PatchedHash)
            throw new InvalidOperationException("Контрольная сумма результата не совпала.");

        if (!File.Exists(backup))
        {
            using (FileStream f = new FileStream(backup, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                f.Write(current, 0, current.Length);
                f.Flush(true);
            }
        }
        if (FileHash(backup) != OriginalHash)
            throw new IOException("Существующая резервная копия не соответствует оригиналу. Изменения не внесены.");

        ReplaceVerified(path, result, OriginalHash, PatchedHash);
        return "Патч успешно установлен! Теперь можно запустить игру.\r\n\r\nРезервная копия: " + backup;
    }
}

internal sealed class MainForm : Form
{
    private readonly TextBox pathBox;
    private readonly Label status;

    internal MainForm()
    {
        Text = "Три богатыря — Forest Fix 1.1";
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Font;
        Font = new Font("Segoe UI", 10F);
        ClientSize = new Size(625, 290);
        MinimumSize = new Size(520, 285);
        MaximizeBox = false;

        Label header = new Label { Text = "Исправление вылета в лесу", Font = new Font("Segoe UI", 16F, FontStyle.Bold), AutoSize = true, Location = new Point(20, 20) };
        Label info = new Label { Text = "Выберите trybog.exe из папки игры. Перед установкой закройте игру.", AutoSize = true, Location = new Point(22, 62) };
        Label file = new Label { Text = "Исполняемый файл игры", AutoSize = true, Location = new Point(22, 102) };
        pathBox = new TextBox { Location = new Point(22, 128), Width = 475, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
        Button browse = new Button { Text = "Обзор…", Location = new Point(505, 126), Size = new Size(98, 30), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        browse.Click += delegate { Browse(); };
        Button install = new Button { Text = "Установить патч", Location = new Point(22, 174), Size = new Size(195, 40) };
        install.Click += delegate { RunPatch(false); };
        Button restore = new Button { Text = "Восстановить оригинал", Location = new Point(229, 174), Size = new Size(226, 40) };
        restore.Click += delegate { RunPatch(true); };
        status = new Label { Text = "Проверка SHA256 и резервное копирование выполняются автоматически.", AutoSize = false, Location = new Point(22, 228), Size = new Size(581, 46), Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top };
        Controls.AddRange(new Control[] { header, info, file, pathBox, browse, install, restore, status });
        string adjacent = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "trybog.exe");
        if (File.Exists(adjacent)) pathBox.Text = adjacent;
    }

    private void Browse()
    {
        using (OpenFileDialog dialog = new OpenFileDialog())
        {
            dialog.Title = "Выберите trybog.exe";
            dialog.Filter = "Исполняемый файл игры (trybog.exe)|trybog.exe";
            dialog.CheckFileExists = true;
            dialog.Multiselect = false;
            dialog.FileName = "trybog.exe";
            if (dialog.ShowDialog(this) == DialogResult.OK) pathBox.Text = dialog.FileName;
        }
    }

    private void RunPatch(bool restore)
    {
        if (String.IsNullOrWhiteSpace(pathBox.Text)) Browse();
        if (String.IsNullOrWhiteSpace(pathBox.Text)) return;
        try
        {
            string result = Patch.Run(pathBox.Text, restore);
            status.ForeColor = Color.DarkGreen;
            status.Text = result.Split(new string[] { "\r\n" }, StringSplitOptions.None)[0];
            MessageBox.Show(this, result, "Forest Fix", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            status.ForeColor = Color.Firebrick;
            status.Text = "Операция не завершена. Подробности в сообщении.";
            MessageBox.Show(this, ex.Message, "Forest Fix — ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }
}
