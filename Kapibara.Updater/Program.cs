using System.Diagnostics;
using System.IO;

if (args.Length < 4) return;

if (!int.TryParse(args[0], out int pid)) return;
string stagedDir = args[1];
string appDir = args[2];
string exePrincipal = args[3];

try
{
    var proc = Process.GetProcessById(pid);
    proc.WaitForExit(20000);
}
catch
{
    // El proceso principal ya cerró o no existe
}

Thread.Sleep(500);

HashSet<string> excluir = new(StringComparer.OrdinalIgnoreCase)
{
    "Kapibara.Updater.exe",
    "Kapibara.Updater.pdb",
    "Kapibara.Updater.deps.json",
    "Kapibara.Updater.runtimeconfig.json"
};

if (Directory.Exists(stagedDir))
{
    foreach (string src in Directory.EnumerateFiles(stagedDir, "*", SearchOption.AllDirectories))
    {
        string rel = Path.GetRelativePath(stagedDir, src);
        string nombre = Path.GetFileName(src);
        if (excluir.Contains(nombre)) continue;

        string dst = Path.Combine(appDir, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(dst)!);

        for (int intento = 0; intento < 10; intento++)
        {
            try
            {
                File.Copy(src, dst, overwrite: true);
                break;
            }
            catch (IOException)
            {
                Thread.Sleep(250);
            }
        }
    }
}

if (File.Exists(exePrincipal))
{
    Process.Start(new ProcessStartInfo
    {
        FileName = exePrincipal,
        WorkingDirectory = appDir,
        UseShellExecute = true
    });
}