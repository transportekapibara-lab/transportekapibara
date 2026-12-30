using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Transporte_Kapibara
{
    public class ConductorRow
    {
        public string Conductor { get; set; } = "";
        public string Estado { get; set; } = "";
        public string PerfilId { get; set; } = "-";
        public string Rol { get; set; } = "EMPLEADO";
        public int Viajes { get; set; }
        public double KmNumerico { get; set; }
        public string KmTotal { get; set; } = "";
        public string UltimaRuta { get; set; } = "";
        public string TiempoSinRutear { get; set; } = "";
        public int ViajesCarrera { get; set; }
        public bool MostrarBadgeCarrera { get; set; }
        public bool TieneCarrera => MostrarBadgeCarrera && ViajesCarrera > 0;
        public string CarreraBadgeTexto => ViajesCarrera > 0 ? $"CARRERA ×{ViajesCarrera}" : "";
        public double MaxVelCarrera { get; set; }
        public string RutaMaxCarrera { get; set; } = "";
        public string TiempoUltimaCarrera { get; set; } = "";
        public string ColumnaDerecha { get; set; } = "";
    }

    public class ClasificacionRow
    {
        public int Puesto { get; set; }
        public string PuestoTexto => Puesto <= 3 ? $"{Puesto}°" : $"#{Puesto}";
        public string Conductor { get; set; } = "";
        public string Rol { get; set; } = "EMPLEADO";
        public bool TieneCarrera { get; set; }
        public string CarreraBadgeTexto { get; set; } = "";
        public string Estado { get; set; } = "";
        public int Viajes { get; set; }
        public double KmNumerico { get; set; }
        public string KmTotal { get; set; } = "";
        public double PromKmNum { get; set; }
        public string PromKmViaje { get; set; } = "";
        public string UltimaRuta { get; set; } = "";
        public string ColumnaDerecha { get; set; } = "";
    }

    public class ViajeRow
    {
        public string Fecha { get; set; } = "";
        public string Hora { get; set; } = "";
        public string FechaHora => $"{Fecha} {Hora}".Trim();
        public string Nombre { get; set; } = "";
        public string Rol { get; set; } = "EMPLEADO";
        public bool ConductorTieneCarrera { get; set; }
        public string ConductorCarreraBadgeTexto { get; set; } = "";
        public string Desde { get; set; } = "";
        public string Hasta { get; set; } = "";
        public string Carga { get; set; } = "";
        public double Km { get; set; }
        public string KmTexto => $"{Km:N0} km".Replace(',', '.');
        public double VelMax { get; set; }
        public string VelTexto => $"{VelMax:0} km/h";
        public bool EsCarrera => VelMax > 100;
        public string TrucksBookId { get; set; } = "";
    }

    public class BaneadoRow
    {
        public string Conductor { get; set; } = "";
        public string Motivo { get; set; } = "Sin motivo";
        public string MotivoBadge => $"· {Motivo}";
        public string PerfilId { get; set; } = "";
        public string Rol { get; set; } = "BANEADO";
    }

    public partial class MainWindow : Window
    {
        private const string UrlDiscord = "https://discord.gg/K2fwUKmQ8D";
        private const string UrlWhatsApp = "https://chat.whatsapp.com/GWSBt10IkUwJebAAEG6DUX";
        private const string GitHubLatestReleaseApi =
            "https://api.github.com/repos/transportekapibara-lab/transportekapibara/releases/latest";
        private const string NombreAssetZip = "Transporte-Kapibara-win-x64.zip";
        private const string NombreUpdaterExe = "Kapibara.Updater.exe";
        private const string NombreExePrincipal = "Transporte Kapibara.exe";

        private static readonly HttpClient HttpUpdateClient = CreateHttpClient();
        private static readonly JsonSerializerOptions JsonPrettyOptions = new() { WriteIndented = true };

        private readonly List<ConductorRow> _todosConductores = [];
        private readonly List<ViajeRow> _todosViajes = [];
        private readonly List<string> _historialCambios = [];
        private readonly ObservableCollection<ConductorRow> _conductoresFiltrados = [];
        private readonly ObservableCollection<ViajeRow> _viajesFiltrados = [];
        private readonly ObservableCollection<ClasificacionRow> _clasificacionRows = [];
        private readonly ObservableCollection<BaneadoRow> _baneadosRows = [];

        private Dictionary<string, string> _perfilesGuardados = new(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, string> _rolesGuardados = new(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, CredencialPinDto> _credencialesPin = new(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, string> _motivosBaneo = new(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, string> _avataresGuardados = new(StringComparer.OrdinalIgnoreCase);
        private HashSet<string> _baneados = new(StringComparer.OrdinalIgnoreCase);

        private ConductorRow? _conductorFichaActual;
        private string _tabActual = "Conductores";
        private string _filtroVelocidad = "TODOS";
        private bool _pinVisible;
        private bool _sincronizandoPin;
        private bool _forzarFormularioLogin;
        private bool _actualizandoApp;

        private string _usuarioSesion = "";
        private string _rolSesion = "EMPLEADO";
        private bool _sesionActiva;
        private DateTime _expiraSesionUtc = DateTime.MinValue;

        private readonly string _carpetaApp = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Transporte_Kapibara");

        private string CarpetaAvatares => Path.Combine(_carpetaApp, "avatars");
        private string RutaRespaldoCsv => Path.Combine(_carpetaApp, "ultimo_viajes.csv");
        private string RutaPerfilesJson => Path.Combine(_carpetaApp, "perfiles_trucksbook.json");
        private string RutaEstadoExtraJson => Path.Combine(_carpetaApp, "roles_baneados.json");
        private string RutaCredencialesJson => Path.Combine(_carpetaApp, "credenciales_staff.json");
        private string RutaHistorialJson => Path.Combine(_carpetaApp, "historial_cambios.json");
        private string RutaSesionJson => Path.Combine(_carpetaApp, "sesion_staff.json");
        private string RutaAvataresJson => Path.Combine(_carpetaApp, "avatares_usuarios.json");

        private record EstadoExtraDto(
            Dictionary<string, string>? Roles,
            List<string>? Baneados,
            Dictionary<string, string>? MotivosBaneo = null);

        private record CredencialPinDto(string SaltBase64, string HashBase64);
        private record SesionPersistidaDto(string Usuario, string Rol, DateTime ExpiraUtc);

        public MainWindow()
        {
            InitializeComponent();
            AgregarBotonTelemetria();
            CargarRecursosVisuales();
            AgregarNotificaciones();
            var txtVersion = new TextBlock
            {
                Text = $"Versión {ObtenerVersionLocalApp().ToString(3)}",
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 10, 0, 0),
                FontSize = 12
            };
            txtVersion.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            Grid.SetRow(txtVersion, 4);
            var barra = (DockPanel)((StackPanel)TxtEstadoBarra.Parent).Parent;
            ((Grid)barra.Parent).Children.Add(txtVersion);
            CargarPerfilesPersistidos();
            CargarRolesYBaneados();
            CargarCredencialesPin();
            CargarHistorialCambios();
            CargarAvataresPersistidos();

            GridConductores.ItemsSource = _conductoresFiltrados;
            GridDetalleViajes.ItemsSource = _viajesFiltrados;
            GridClasificacion.ItemsSource = _clasificacionRows;
            GridBaneados.ItemsSource = _baneadosRows;

            if (File.Exists(RutaRespaldoCsv))
                CargarDesdeCsv(RutaRespaldoCsv, "Respaldo local");
            else
                CargarDatosBase();

            if (!IntentarCargarSesionPersistida())
            {
                _sesionActiva = false;
                _rolSesion = "EMPLEADO";
            }

            ActualizarBadgeSesion();
            ActualizarEstadoBotones();
            AplicarFiltrosYVista();
            RegistrarEventosClipTablas();
        }

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TransporteKapibara-Updater/1.0");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            return client;
        }

        private static Version ObtenerVersionLocalApp()
        {
            var asmVer = Assembly.GetExecutingAssembly().GetName().Version;
            if (asmVer != null) return asmVer;

            var exePath = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(exePath) && File.Exists(exePath))
            {
                var fvi = FileVersionInfo.GetVersionInfo(exePath);
                if (!string.IsNullOrWhiteSpace(fvi.FileVersion) && Version.TryParse(fvi.FileVersion, out var fv))
                    return fv;
            }
            return new Version(1, 0, 0, 0);
        }

        private static Version? ParsearVersionTag(string? tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return null;
            string limpio = tag.Trim().TrimStart('v', 'V');
            int idxGuion = limpio.IndexOf('-');
            if (idxGuion >= 0) limpio = limpio[..idxGuion];

            if (Version.TryParse(limpio, out var v)) return v;
            var partes = limpio.Split('.', StringSplitOptions.RemoveEmptyEntries);
            if (partes.Length == 3 && Version.TryParse($"{limpio}.0", out v)) return v;
            return null;
        }

        private static string NormalizarComparacionVersion(Version v) =>
            $"{Math.Max(0, v.Major)}.{Math.Max(0, v.Minor)}.{Math.Max(0, v.Build)}.{Math.Max(0, v.Revision)}";

        private static int CompararVersiones(Version local, Version remota)
        {
            var a = Version.Parse(NormalizarComparacionVersion(local));
            var b = Version.Parse(NormalizarComparacionVersion(remota));
            return a.CompareTo(b);
        }

        private async void BtnActualizarApp_Click(object sender, RoutedEventArgs e)
        {
            if (_actualizandoApp) return;
            _actualizandoApp = true;
            BtnActualizarApp.IsEnabled = false;
            PrgActualizacion.Visibility = Visibility.Visible;
            PrgActualizacion.IsIndeterminate = true;
            PrgActualizacion.Value = 0;
            TxtEstadoBarra.Text = "Consultando última versión en GitHub...";

            try
            {
                string json = await HttpUpdateClient.GetStringAsync(GitHubLatestReleaseApi);
                using JsonDocument doc = JsonDocument.Parse(json);
                JsonElement root = doc.RootElement;

                string tagName = root.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() ?? "" : "";
                Version? versionRemota = ParsearVersionTag(tagName);
                Version versionLocal = ObtenerVersionLocalApp();

                if (versionRemota == null)
                    throw new InvalidOperationException($"No se pudo interpretar la versión del release '{tagName}'.");

                if (CompararVersiones(versionLocal, versionRemota) >= 0)
                {
                    PrgActualizacion.IsIndeterminate = false;
                    PrgActualizacion.Value = 100;
                    await Task.Delay(300);
                    TxtEstadoBarra.Text = $"Ya tenés la última versión ({versionLocal}).";
                    MessageBox.Show(
                        $"Ya estás en la última versión instalada ({versionLocal}).",
                        "Actualizar",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    return;
                }

                string? downloadUrl = null;
                if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement asset in assets.EnumerateArray())
                    {
                        string nombre = asset.TryGetProperty("name", out var nProp) ? nProp.GetString() ?? "" : "";
                        if (string.Equals(nombre, NombreAssetZip, StringComparison.OrdinalIgnoreCase))
                        {
                            downloadUrl = asset.TryGetProperty("browser_download_url", out var uProp) ? uProp.GetString() : null;
                            break;
                        }
                    }
                }

                if (string.IsNullOrWhiteSpace(downloadUrl))
                    throw new InvalidOperationException($"No se encontró '{NombreAssetZip}' en el release {tagName}.");

                string appDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string updaterPath = Path.Combine(appDir, NombreUpdaterExe);
                string mainExePath = Path.Combine(appDir, NombreExePrincipal);

                if (!File.Exists(updaterPath))
                    throw new FileNotFoundException($"No se encontró {NombreUpdaterExe} junto a la aplicación.", updaterPath);

                string workDir = Path.Combine(Path.GetTempPath(), "KapibaraUpdate", Guid.NewGuid().ToString("N"));
                string zipPath = Path.Combine(workDir, NombreAssetZip);
                string stagedDir = Path.Combine(workDir, "staged");
                Directory.CreateDirectory(stagedDir);

                TxtEstadoBarra.Text = $"Descargando {tagName} ({NombreAssetZip})...";
                PrgActualizacion.IsIndeterminate = false;
                await DescargarArchivoConProgresoAsync(downloadUrl, zipPath);

                TxtEstadoBarra.Text = "Extrayendo actualización...";
                PrgActualizacion.IsIndeterminate = true;
                await Task.Run(() => ZipFile.ExtractToDirectory(zipPath, stagedDir, overwriteFiles: true));

                RegistrarCambio($"Inició actualización de {versionLocal} a {tagName} vía {NombreUpdaterExe}");
                TxtEstadoBarra.Text = "Lanzando actualizador y cerrando aplicación...";

                int pidActual = Environment.ProcessId;
                string argumentos = $"{pidActual} \"{stagedDir}\" \"{appDir}\" \"{mainExePath}\"";

                var psi = new ProcessStartInfo
                {
                    FileName = updaterPath,
                    Arguments = argumentos,
                    WorkingDirectory = appDir,
                    UseShellExecute = true
                };

                if (Process.Start(psi) == null)
                    throw new InvalidOperationException($"No se pudo iniciar {NombreUpdaterExe}.");

                Application.Current.Shutdown();
            }
            catch (Exception ex)
            {
                TxtEstadoBarra.Text = $"Error al actualizar: {ex.Message}";
                MessageBox.Show(
                    $"No se pudo completar la actualización:\n{ex.Message}",
                    "Error de actualización",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            finally
            {
                if (Application.Current != null)
                {
                    await Task.Delay(350);
                    PrgActualizacion.IsIndeterminate = false;
                    PrgActualizacion.Visibility = Visibility.Collapsed;
                    PrgActualizacion.Value = 0;
                    BtnActualizarApp.IsEnabled = true;
                }
                _actualizandoApp = false;
            }
        }

        private async Task DescargarArchivoConProgresoAsync(string url, string destino)
        {
            using HttpResponseMessage resp = await HttpUpdateClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            resp.EnsureSuccessStatusCode();

            long? totalBytes = resp.Content.Headers.ContentLength;
            await using Stream origen = await resp.Content.ReadAsStreamAsync();
            await using var salida = new FileStream(destino, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);

            byte[] buffer = new byte[81920];
            long leidos = 0;
            int n;

            while ((n = await origen.ReadAsync(buffer.AsMemory(0, buffer.Length))) > 0)
            {
                await salida.WriteAsync(buffer.AsMemory(0, n));
                leidos += n;

                if (totalBytes.HasValue && totalBytes.Value > 0)
                    PrgActualizacion.Value = Math.Clamp((double)leidos * 100.0 / totalBytes.Value, 0, 100);
            }

            PrgActualizacion.Value = 100;
        }

        private void CargarAvataresPersistidos()
        {
            _avataresGuardados = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(RutaAvataresJson)) return;
            try
            {
                var data = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(RutaAvataresJson, Encoding.UTF8));
                if (data == null) return;
                foreach (var kv in data)
                {
                    if (!string.IsNullOrWhiteSpace(kv.Value) && File.Exists(kv.Value))
                        _avataresGuardados[kv.Key] = kv.Value;
                }
            }
            catch { }
        }

        private void GuardarAvataresPersistidos()
        {
            Directory.CreateDirectory(_carpetaApp);
            File.WriteAllText(RutaAvataresJson, JsonSerializer.Serialize(_avataresGuardados, JsonPrettyOptions), Encoding.UTF8);
        }

        private static string SanitizarNombreArchivo(string nombre)
        {
            char[] invalidos = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(nombre.Length);
            foreach (char ch in nombre.Trim())
                sb.Append(invalidos.Contains(ch) ? '_' : ch);
            string res = sb.ToString();
            return string.IsNullOrWhiteSpace(res) ? "usuario" : res;
        }

        private static BitmapImage? CargarImagenSinBloqueo(string ruta)
        {
            if (string.IsNullOrWhiteSpace(ruta) || !File.Exists(ruta)) return null;
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(ruta, UriKind.Absolute);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        private static void ConfigurarGifLoop(MediaElement media, string ruta)
        {
            media.MediaEnded -= AvatarMedia_MediaEnded;
            media.MediaEnded += AvatarMedia_MediaEnded;
            media.Source = new Uri(ruta, UriKind.Absolute);
            media.Visibility = Visibility.Visible;
            media.Position = TimeSpan.Zero;
            media.Play();
        }

        private static void DetenerGifLoop(MediaElement media)
        {
            media.MediaEnded -= AvatarMedia_MediaEnded;
            media.Stop();
            media.Source = null;
            media.Visibility = Visibility.Collapsed;
        }

        private static void AvatarMedia_MediaEnded(object? sender, RoutedEventArgs e)
        {
            if (sender is MediaElement media)
            {
                media.Position = TimeSpan.Zero;
                media.Play();
            }
        }

        private void AplicarAvatarEnUi(string usuario)
        {
            string? ruta = (!string.IsNullOrWhiteSpace(usuario) &&
                            _avataresGuardados.TryGetValue(usuario, out var guardada) &&
                            File.Exists(guardada))
                ? guardada
                : null;

            bool esGif = ruta != null && Path.GetExtension(ruta).Equals(".gif", StringComparison.OrdinalIgnoreCase);

            if (ruta != null && esGif)
            {
                ImgHeaderAvatar.Source = null;
                ImgHeaderAvatar.Visibility = Visibility.Collapsed;
                PanelHeaderAvatarTrk.Visibility = Visibility.Collapsed;
                ConfigurarGifLoop(VidHeaderAvatar, ruta);

                ImgModalAvatar.Source = null;
                ImgModalAvatar.Visibility = Visibility.Collapsed;
                PanelModalAvatarTrk.Visibility = Visibility.Collapsed;
                ConfigurarGifLoop(VidModalAvatar, ruta);
                return;
            }

            DetenerGifLoop(VidHeaderAvatar);
            DetenerGifLoop(VidModalAvatar);

            BitmapImage? foto = ruta != null ? CargarImagenSinBloqueo(ruta) : null;
            if (foto != null)
            {
                ImgHeaderAvatar.Source = foto;
                ImgHeaderAvatar.Visibility = Visibility.Visible;
                PanelHeaderAvatarTrk.Visibility = Visibility.Collapsed;

                ImgModalAvatar.Source = foto;
                ImgModalAvatar.Visibility = Visibility.Visible;
                PanelModalAvatarTrk.Visibility = Visibility.Collapsed;
            }
            else
            {
                ImgHeaderAvatar.Source = null;
                ImgHeaderAvatar.Visibility = Visibility.Collapsed;
                PanelHeaderAvatarTrk.Visibility = Visibility.Visible;

                ImgModalAvatar.Source = null;
                ImgModalAvatar.Visibility = Visibility.Collapsed;
                PanelModalAvatarTrk.Visibility = Visibility.Visible;
            }
        }

        private void BtnCambiarAvatar_Click(object sender, RoutedEventArgs e)
        {
            if (!_sesionActiva || string.IsNullOrWhiteSpace(_usuarioSesion)) return;

            var dlg = new OpenFileDialog
            {
                Title = "Seleccionar foto o GIF de avatar",
                Filter = "Imágenes y GIF (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif|Todos (*.*)|*.*"
            };
            if (dlg.ShowDialog() != true) return;

            try
            {
                string ext = Path.GetExtension(dlg.FileName).ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(ext)) ext = ".png";

                if (ext != ".gif" && CargarImagenSinBloqueo(dlg.FileName) == null)
                {
                    MessageBox.Show("El archivo seleccionado no es una imagen válida (verificá que no sea un .webp renombrado).",
                        "Avatar", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                Directory.CreateDirectory(CarpetaAvatares);
                string baseSanitizado = SanitizarNombreArchivo(_usuarioSesion);
                foreach (var f in Directory.EnumerateFiles(CarpetaAvatares, $"{baseSanitizado}.*"))
                {
                    if (!f.Equals(dlg.FileName, StringComparison.OrdinalIgnoreCase)) try { File.Delete(f); } catch { }
                }

                string destino = Path.Combine(CarpetaAvatares, $"{baseSanitizado}{ext}");
                if (!destino.Equals(dlg.FileName, StringComparison.OrdinalIgnoreCase)) File.Copy(dlg.FileName, destino, true);
                _avataresGuardados[_usuarioSesion] = destino;
                GuardarAvataresPersistidos();

                AplicarAvatarEnUi(_usuarioSesion);
                RegistrarCambio($"Actualizó avatar de {_usuarioSesion} ({ext})");
                TxtEstadoBarra.Text = $"Avatar guardado para {_usuarioSesion}.";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"No se pudo guardar el avatar: {ex.Message}", "Avatar", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void BtnRestaurarAvatarTrk_Click(object sender, RoutedEventArgs e)
        {
            if (!_sesionActiva || string.IsNullOrWhiteSpace(_usuarioSesion)) return;

            if (_avataresGuardados.Remove(_usuarioSesion))
                GuardarAvataresPersistidos();

            try
            {
                if (Directory.Exists(CarpetaAvatares))
                {
                    string baseSanitizado = SanitizarNombreArchivo(_usuarioSesion);
                    foreach (var f in Directory.EnumerateFiles(CarpetaAvatares, $"{baseSanitizado}.*"))
                    {
                        try { File.Delete(f); } catch { }
                    }
                }
            }
            catch { }

            AplicarAvatarEnUi(_usuarioSesion);
            RegistrarCambio($"Restauró avatar predeterminado TRK para {_usuarioSesion}");
            TxtEstadoBarra.Text = $"Avatar TRK restaurado para {_usuarioSesion}.";
        }

        private void RegistrarEventosClipTablas()
        {
            Border[] tarjetas = [BorderConductores, BorderDetalle, BorderClasificacion, BorderBaneados];
            foreach (var b in tarjetas)
            {
                b.SizeChanged -= BorderTabla_SizeChanged;
                b.SizeChanged += BorderTabla_SizeChanged;
            }
            AplicarRecorteRedondeadoTablas();
        }

        private void BorderTabla_SizeChanged(object? sender, SizeChangedEventArgs e)
        {
            if (sender is Border b)
                AplicarClipRedondeado(b);
        }

        private static void AplicarClipRedondeado(Border? b)
        {
            if (b == null || b.ActualWidth <= 0 || b.ActualHeight <= 0) return;
            b.Clip = new RectangleGeometry(new Rect(0, 0, b.ActualWidth, b.ActualHeight), 12, 12);
        }

        private void AplicarRecorteRedondeadoTablas()
        {
            AplicarClipRedondeado(BorderConductores);
            AplicarClipRedondeado(BorderDetalle);
            AplicarClipRedondeado(BorderClasificacion);
            AplicarClipRedondeado(BorderBaneados);
        }

        private void BtnDiscord_Click(object sender, RoutedEventArgs e) =>
            Process.Start(new ProcessStartInfo(UrlDiscord) { UseShellExecute = true });

        private void BtnWhatsApp_Click(object sender, RoutedEventArgs e) =>
            Process.Start(new ProcessStartInfo(UrlWhatsApp) { UseShellExecute = true });

        private static string FormatearHaceTiempo(TimeSpan span)
        {
            if (span.TotalMinutes < 1) return "Hace instantes";
            if (span.TotalHours < 1) return $"Hace {Math.Max(1, (int)span.TotalMinutes)} min";
            if (span.TotalDays < 1)
            {
                int h = (int)span.TotalHours;
                return h == 1 ? "Hace 1 hora" : $"Hace {h} horas";
            }
            int d = (int)span.TotalDays;
            return d == 1 ? "Hace 1 día" : $"Hace {d} días";
        }

        private static bool TryParseFechaViaje(string fecha, string hora, out DateTime dt)
        {
            string combinado = $"{fecha} {hora}".Trim();
            string[] formatos =
            [
                "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss",
                "dd/MM/yyyy HH:mm", "dd/MM/yyyy HH:mm:ss",
                "MM/dd/yyyy HH:mm", "MM/dd/yyyy HH:mm:ss",
                "yyyy-MM-dd", "dd/MM/yyyy"
            ];

            if (DateTime.TryParseExact(combinado, formatos, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt) ||
                DateTime.TryParseExact(combinado, formatos, CultureInfo.CurrentCulture, DateTimeStyles.None, out dt) ||
                DateTime.TryParse(combinado, CultureInfo.CurrentCulture, DateTimeStyles.None, out dt) ||
                DateTime.TryParse(combinado, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
            {
                return true;
            }

            dt = DateTime.MinValue;
            return false;
        }

        private static bool EsRolStaff(string rol) => rol is "MODERADOR" or "ADMIN" or "ADMIN / CREADOR";
        private bool TienePermisoGestion() => _sesionActiva && EsRolStaff(_rolSesion);

        private bool IntentarCargarSesionPersistida()
        {
            if (!File.Exists(RutaSesionJson)) return false;
            try
            {
                var dto = JsonSerializer.Deserialize<SesionPersistidaDto>(File.ReadAllText(RutaSesionJson, Encoding.UTF8));
                if (dto == null || string.IsNullOrWhiteSpace(dto.Usuario)) return false;
                if (DateTime.UtcNow > dto.ExpiraUtc) return false;

                string rolActual = ObtenerRol(dto.Usuario);
                if (!PuedeEntrar(rolActual)) return false;

                _usuarioSesion = dto.Usuario;
                _rolSesion = rolActual;
                _expiraSesionUtc = dto.ExpiraUtc;
                _sesionActiva = true;
                return true;
            }
            catch { return false; }
        }

        private void GuardarSesionPersistida()
        {
            try
            {
                Directory.CreateDirectory(_carpetaApp);
                _expiraSesionUtc = DateTime.UtcNow.AddDays(7);
                var dto = new SesionPersistidaDto(_usuarioSesion, _rolSesion, _expiraSesionUtc);
                File.WriteAllText(RutaSesionJson, JsonSerializer.Serialize(dto, JsonPrettyOptions), Encoding.UTF8);
            }
            catch { }
        }

        private void BorrarSesionPersistida()
        {
            _expiraSesionUtc = DateTime.MinValue;
            try { if (File.Exists(RutaSesionJson)) File.Delete(RutaSesionJson); } catch { }
        }

        private void ActualizarPermisosUi()
        {
            bool esStaff = TienePermisoGestion();
            BtnCambios.IsEnabled = esStaff;
            BtnCambios.Opacity = esStaff ? 1.0 : 0.45;
        }

        private void ActualizarBadgeSesion()
        {
            if (!_sesionActiva)
            {
                TxtMiPerfilUsuario.Text = "MI PERFIL";
                TxtMiPerfil.Text = "SIN SESIÓN";
                TxtMiPerfil.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#94A3B8"));
                BadgeHeaderRol.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1E293B"));
                BadgeHeaderRol.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#475569"));
                AplicarAvatarEnUi("");
            }
            else
            {
                TxtMiPerfilUsuario.Text = $"@{_usuarioSesion}";
                TxtMiPerfil.Text = _rolSesion;
                string bg = _rolSesion == "MODERADOR" ? "#21183D" : "#5A151B";
                string bd = _rolSesion == "MODERADOR" ? "#5B3FA6" : "#B92B38";
                string fg = _rolSesion == "MODERADOR" ? "#C4B5FD" : "#FCA5A5";
                BadgeHeaderRol.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(bg));
                BadgeHeaderRol.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(bd));
                TxtMiPerfil.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(fg));
                AplicarAvatarEnUi(_usuarioSesion);
            }

            ActualizarPermisosUi();
        }

        private void CargarHistorialCambios()
        {
            if (!File.Exists(RutaHistorialJson)) return;
            try
            {
                var items = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(RutaHistorialJson, Encoding.UTF8));
                if (items != null)
                {
                    _historialCambios.Clear();
                    _historialCambios.AddRange(items);
                }
            }
            catch { }
        }

        private void RegistrarCambio(string detalle)
        {
            string autor = _sesionActiva ? $"{_usuarioSesion} [{_rolSesion}]" : "Sistema";
            string linea = $"{DateTime.Now:yyyy-MM-dd HH:mm} · {autor} · {detalle}";
            _historialCambios.Insert(0, linea);
            if (_historialCambios.Count > 300)
                _historialCambios.RemoveRange(300, _historialCambios.Count - 300);

            try
            {
                Directory.CreateDirectory(_carpetaApp);
                File.WriteAllText(RutaHistorialJson, JsonSerializer.Serialize(_historialCambios, JsonPrettyOptions), Encoding.UTF8);
            }
            catch { }
        }

        private void BtnCambios_Click(object sender, RoutedEventArgs e)
        {
            if (!TienePermisoGestion())
            {
                MessageBox.Show("Solo MODERADOR, ADMIN o ADMIN / CREADOR pueden ver el registro de cambios.", "Permisos", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            LstCambios.ItemsSource = null;
            LstCambios.ItemsSource = _historialCambios.Count == 0
                ? ["Sin modificaciones registradas todavía."]
                : _historialCambios;
            OverlayCambios.Visibility = Visibility.Visible;
        }

        private void BtnCerrarCambios_Click(object sender, RoutedEventArgs e) =>
            OverlayCambios.Visibility = Visibility.Collapsed;

        private void OverlayCambios_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) =>
            OverlayCambios.Visibility = Visibility.Collapsed;

        private void BtnLimpiarHistorial_Click(object sender, RoutedEventArgs e)
        {
            if (!TienePermisoGestion()) return;
            _historialCambios.Clear();
            if (File.Exists(RutaHistorialJson)) File.Delete(RutaHistorialJson);
            LstCambios.ItemsSource = (string[])["Historial limpiado."];
        }

        private void CargarCredencialesPin()
        {
            if (!File.Exists(RutaCredencialesJson)) return;
            try
            {
                var data = JsonSerializer.Deserialize<Dictionary<string, CredencialPinDto>>(
                    File.ReadAllText(RutaCredencialesJson, Encoding.UTF8));
                if (data != null)
                    _credencialesPin = new Dictionary<string, CredencialPinDto>(data, StringComparer.OrdinalIgnoreCase);
            }
            catch { }
        }

        private void GuardarCredencialesPin()
        {
            Directory.CreateDirectory(_carpetaApp);
            File.WriteAllText(
                RutaCredencialesJson,
                JsonSerializer.Serialize(_credencialesPin, JsonPrettyOptions),
                Encoding.UTF8);
        }

        private static CredencialPinDto CrearHashPin(string pin)
        {
            byte[] salt = RandomNumberGenerator.GetBytes(16);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(pin, salt, 100_000, HashAlgorithmName.SHA256, 32);
            return new CredencialPinDto(Convert.ToBase64String(salt), Convert.ToBase64String(hash));
        }

        private static bool VerificarPin(string pin, CredencialPinDto cred)
        {
            byte[] salt = Convert.FromBase64String(cred.SaltBase64);
            byte[] esperado = Convert.FromBase64String(cred.HashBase64);
            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(pin, salt, 100_000, HashAlgorithmName.SHA256, 32);
            return CryptographicOperations.FixedTimeEquals(actual, esperado);
        }

        private string ResolverUsuarioStaff(string entrada)
        {
            string limpio = (entrada ?? "").Trim();
            if (string.IsNullOrEmpty(limpio)) return "";

            if (_rolesGuardados.ContainsKey(limpio)) return limpio;

            var exactoConductor = _todosConductores.FirstOrDefault(c => string.Equals(c.Conductor, limpio, StringComparison.OrdinalIgnoreCase));
            if (exactoConductor != null) return exactoConductor.Conductor;

            var candidatos = _todosConductores
                .Select(c => c.Conductor)
                .Concat(_rolesGuardados.Keys)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(n => n.Contains(limpio, StringComparison.OrdinalIgnoreCase))
                .ToList();

            return candidatos.Count == 1 ? candidatos[0] : limpio;
        }

        private void SetPinVisible(bool visible)
        {
            _pinVisible = visible;
            _sincronizandoPin = true;
            if (visible)
            {
                TxtLoginPinVisible.Text = PwdLoginPin.Password;
                TxtLoginPinVisible.Visibility = Visibility.Visible;
                PwdLoginPin.Visibility = Visibility.Collapsed;
                BtnToggleVerPin.Content = "Ocultar";
            }
            else
            {
                PwdLoginPin.Password = TxtLoginPinVisible.Text;
                PwdLoginPin.Visibility = Visibility.Visible;
                TxtLoginPinVisible.Visibility = Visibility.Collapsed;
                BtnToggleVerPin.Content = "Ver";
            }
            _sincronizandoPin = false;
        }

        private void BtnToggleVerPin_Click(object sender, RoutedEventArgs e) =>
            SetPinVisible(!_pinVisible);

        private void PwdLoginPin_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (_sincronizandoPin) return;
            _sincronizandoPin = true;
            TxtLoginPinVisible.Text = PwdLoginPin.Password;
            _sincronizandoPin = false;
        }

        private void TxtLoginPinVisible_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_sincronizandoPin) return;
            _sincronizandoPin = true;
            PwdLoginPin.Password = TxtLoginPinVisible.Text;
            _sincronizandoPin = false;
        }

        private string ObtenerPinActual() =>
            _pinVisible ? TxtLoginPinVisible.Text : PwdLoginPin.Password;

        private void LimpiarCamposPin()
        {
            _sincronizandoPin = true;
            PwdLoginPin.Clear();
            TxtLoginPinVisible.Clear();
            PwdLoginPinConfirm.Clear();
            _sincronizandoPin = false;
            SetPinVisible(false);
        }

        private void ActualizarSugerenciasLogin(string filtro)
        {
            var candidatos = _rolesGuardados.Keys
                .Concat(_todosConductores.Select(c => c.Conductor))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(n => string.IsNullOrWhiteSpace(filtro) || n.Contains(filtro, StringComparison.OrdinalIgnoreCase))
                .Take(6)
                .ToList();

            LstSugerenciasLogin.ItemsSource = candidatos;
        }

        private void BtnSugerenciaLogin_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button { Content: string nombre })
            {
                TxtLoginUsuario.Text = nombre;
                TxtLoginUsuario.CaretIndex = nombre.Length;
            }
        }

        private void BtnSesionAbrirPerfilTb_Click(object sender, RoutedEventArgs e) =>
            AbrirPerfilUrl(ObtenerPerfil(_usuarioSesion));

        private void BtnSesionCopiarUrlTb_Click(object sender, RoutedEventArgs e)
        {
            string id = ObtenerPerfil(_usuarioSesion);
            if (!long.TryParse(id, out var num) || num <= 0)
            {
                MessageBox.Show("Tu usuario no tiene un ID de TrucksBook asignado.", "Mi Perfil", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            Clipboard.SetText($"https://trucksbook.eu/profile/{num}");
            TxtEstadoBarra.Text = $"URL copiada: https://trucksbook.eu/profile/{num}";
        }

        private void BtnSesionVerMisViajes_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_usuarioSesion)) return;
            TxtBuscar.Text = _usuarioSesion;
            _tabActual = "Detalle de viajes";
            OverlayLogin.Visibility = Visibility.Collapsed;
            ActualizarEstadoBotones();
            AplicarFiltrosYVista();
        }

        private void RefrescarModalLogin()
        {
            bool mostrarActiva = _sesionActiva && !_forzarFormularioLogin;
            PanelSesionActiva.Visibility = mostrarActiva ? Visibility.Visible : Visibility.Collapsed;
            PanelFormLogin.Visibility = mostrarActiva ? Visibility.Collapsed : Visibility.Visible;
            TxtLoginTitulo.Text = mostrarActiva ? $"MI PERFIL · @{_usuarioSesion}" : "LOGIN STAFF";

            if (mostrarActiva)
            {
                AplicarAvatarEnUi(_usuarioSesion);
                TxtSesionUsuario.Text = $"@{_usuarioSesion}";
                TxtSesionRolBadge.Text = $"ROL: {_rolSesion}";
                TxtSesionPerfilId.Text = ObtenerPerfil(_usuarioSesion);
                TxtSesionPermisos.Text = TienePermisoGestion()
                    ? "Permisos: Gestión completa, baneos y registro de cambios"
                    : "Permisos: Solo lectura";
                var restante = _expiraSesionUtc - DateTime.UtcNow;
                int dias = Math.Max(0, (int)Math.Ceiling(restante.TotalDays));
                TxtSesionExpira.Text = $"Activa · {dias} d";
                return;
            }

            RefrescarEstadoLoginPorUsuario();
        }

        private void RefrescarEstadoLoginPorUsuario()
        {
            string usuario = ResolverUsuarioStaff(TxtLoginUsuario.Text);
            string rol = string.IsNullOrEmpty(usuario) ? "EMPLEADO" : ObtenerRol(usuario);

            ActualizarSugerenciasLogin(TxtLoginUsuario.Text);

            TxtLoginRolAsignado.Text = rol;
            TxtLoginRolAsignado.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(rol switch
            {
                "EX-EMPLEADO" or "BANEADO" => "#F87171",
                "MODERADOR" => "#C4B5FD",
                "ADMIN" or "ADMIN / CREADOR" => "#FCA5A5",
                _ => "#34D399"
            }));

            bool esStaff = PuedeEntrar(rol);
            bool tienePin = !string.IsNullOrEmpty(usuario) && _credencialesPin.ContainsKey(usuario);

            LimpiarCamposPin();

            if (!esStaff)
            {
                PwdLoginPin.IsEnabled = false;
                TxtLoginPinVisible.IsEnabled = false;
                BtnToggleVerPin.IsEnabled = false;
                BtnRestablecerPin.IsEnabled = false;
                PanelConfirmarPin.Visibility = Visibility.Collapsed;
                BtnConfirmarLogin.IsEnabled = false;
                BtnConfirmarLogin.Content = "Sin acceso";
                LblLoginPin.Text = $"PIN no habilitado para {rol}";
                TxtLoginAviso.Text = "Este usuario no puede iniciar sesión en gestión de staff.";
            }
            else if (!tienePin)
            {
                PwdLoginPin.IsEnabled = true;
                TxtLoginPinVisible.IsEnabled = true;
                BtnToggleVerPin.IsEnabled = true;
                BtnRestablecerPin.IsEnabled = false;
                PanelConfirmarPin.Visibility = Visibility.Visible;
                BtnConfirmarLogin.IsEnabled = true;
                BtnConfirmarLogin.Content = "Crear PIN y entrar";
                LblLoginPin.Text = $"Crear PIN para {usuario}";
                TxtLoginAviso.Text = "Primera vez para este staff: crea un PIN (se guarda cifrado).";
            }
            else
            {
                PwdLoginPin.IsEnabled = true;
                TxtLoginPinVisible.IsEnabled = true;
                BtnToggleVerPin.IsEnabled = true;
                BtnRestablecerPin.IsEnabled = true;
                PanelConfirmarPin.Visibility = Visibility.Collapsed;
                BtnConfirmarLogin.IsEnabled = true;
                BtnConfirmarLogin.Content = "Iniciar sesión";
                LblLoginPin.Text = $"PIN de acceso ({usuario})";
                TxtLoginAviso.Text = "Ingresa tu PIN o usa 'Olvidaste tu PIN / Restablecer'.";
            }
        }

        private void TxtLoginUsuario_TextChanged(object sender, TextChangedEventArgs e) =>
            RefrescarEstadoLoginPorUsuario();

        private void BtnMiPerfilLogin_Click(object sender, RoutedEventArgs e)
        {
            _forzarFormularioLogin = false;
            TxtLoginUsuario.Text = string.IsNullOrWhiteSpace(_usuarioSesion) ? "iLuciano" : _usuarioSesion;
            RefrescarModalLogin();
            OverlayLogin.Visibility = Visibility.Visible;
        }

        private void BtnCambiarCuentaLogin_Click(object sender, RoutedEventArgs e)
        {
            _forzarFormularioLogin = true;
            TxtLoginUsuario.Text = "";
            RefrescarModalLogin();
        }

        private void BtnCambiarPinDesdeSesion_Click(object sender, RoutedEventArgs e)
        {
            if (!_sesionActiva || string.IsNullOrWhiteSpace(_usuarioSesion)) return;
            if (MessageBox.Show($"¿Cambiar o restablecer el PIN de {_usuarioSesion}? Deberás crear uno nuevo.",
                "Cambiar PIN", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            _credencialesPin.Remove(_usuarioSesion);
            GuardarCredencialesPin();
            RegistrarCambio($"Solicitó cambio de PIN para {_usuarioSesion}");
            _forzarFormularioLogin = true;
            TxtLoginUsuario.Text = _usuarioSesion;
            RefrescarModalLogin();
        }

        private void BtnCerrarLogin_Click(object sender, RoutedEventArgs e) =>
            OverlayLogin.Visibility = Visibility.Collapsed;

        private void OverlayLogin_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) =>
            OverlayLogin.Visibility = Visibility.Collapsed;

        private void BtnRestablecerPin_Click(object sender, RoutedEventArgs e)
        {
            string usuario = ResolverUsuarioStaff(TxtLoginUsuario.Text);
            if (string.IsNullOrWhiteSpace(usuario))
            {
                MessageBox.Show("Escribe primero el usuario de staff.", "Restablecer PIN", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string rol = ObtenerRol(usuario);
            if (!EsRolStaff(rol))
            {
                MessageBox.Show($"Solo MODERADOR, ADMIN o ADMIN / CREADOR tienen PIN ({rol}).", "Restablecer PIN", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (MessageBox.Show($"¿Restablecer el PIN de {usuario} ({rol}) para crear uno nuevo ahora?",
                "Restablecer PIN", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            _credencialesPin.Remove(usuario);
            GuardarCredencialesPin();
            RegistrarCambio($"Restableció el PIN de {usuario} ({rol})");
            RefrescarEstadoLoginPorUsuario();
            TxtEstadoBarra.Text = $"PIN restablecido para {usuario}. Crea el nuevo PIN para entrar.";
        }

        private void BtnConfirmarLogin_Click(object sender, RoutedEventArgs e)
        {
            string usuario = ResolverUsuarioStaff(TxtLoginUsuario.Text);
            if (string.IsNullOrWhiteSpace(usuario)) usuario = "Invitado";
            string rol = ObtenerRol(usuario);
            if (EsRolStaff(rol) && _teleSesion.Token == "")
            {
                MessageBox.Show("Para entrar como staff, primero iniciá sesión en Telemetría → Staff online.",
                    "Acceso restringido", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!PuedeEntrar(rol))
            {
                MessageBox.Show($"Acceso denegado: {rol} no puede iniciar sesión en gestión.", "Login", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string pin = ObtenerPinActual();
            if (pin.Length < 4)
            {
                MessageBox.Show("El PIN debe tener al menos 4 caracteres.", "Login", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            bool creoPin = false;
            if (!_credencialesPin.TryGetValue(usuario, out var cred))
            {
                if (PwdLoginPinConfirm.Password != pin)
                {
                    MessageBox.Show("Los PINes no coinciden.", "Login", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                _credencialesPin[usuario] = CrearHashPin(pin);
                GuardarCredencialesPin();
                creoPin = true;
            }
            else if (!VerificarPin(pin, cred))
            {
                MessageBox.Show("PIN incorrecto.", "Login", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            LimpiarCamposPin();

            _usuarioSesion = usuario;
            _rolSesion = rol;
            _sesionActiva = true;
            _forzarFormularioLogin = false;
            GuardarSesionPersistida();
            ActualizarBadgeSesion();
            OverlayLogin.Visibility = Visibility.Collapsed;
            RegistrarCambio(creoPin ? $"Creó PIN de staff para {usuario} ({rol}) e inició sesión" : $"Inició sesión como {usuario} ({rol})");
            TxtEstadoBarra.Text = $"Sesión iniciada como {_usuarioSesion} ({_rolSesion}).";
        }

        private void BtnCerrarSesionStaff_Click(object sender, RoutedEventArgs e)
        {
            LimpiarCamposPin();
            _sesionActiva = false;
            _rolSesion = "EMPLEADO";
            _forzarFormularioLogin = false;
            BorrarSesionPersistida();
            ActualizarBadgeSesion();
            OverlayLogin.Visibility = Visibility.Collapsed;
            TxtEstadoBarra.Text = "Sesión cerrada.";
        }

        private void CargarPerfilesPersistidos()
        {
            _perfilesGuardados = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Nicolas_Galma"] = "563424",
                ["Nico-Tucu"] = "616328",
                ["Adrian Muñoz"] = "612330",
                ["TR.K Rey"] = "539747",
                ["[TR.k] kapi-dj"] = "561896",
                ["La Kabra"] = "616400",
                ["Pertyy"] = "559719",
                ["SebaS1"] = "618582",
                ["iLuciano"] = "566595",
                ["javier ets2"] = "483299",
                ["Ezperxce"] = "592897",
                ["Ivan729"] = "613599",
                ["Elias Ivan"] = "584232",
                ["Maurii888"] = "612971",
                ["fuljaa14"] = "617909"
            };

            if (!File.Exists(RutaPerfilesJson)) return;
            try
            {
                var cargado = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(RutaPerfilesJson, Encoding.UTF8));
                if (cargado == null) return;
                foreach (var kv in cargado)
                    _perfilesGuardados[kv.Key] = string.IsNullOrWhiteSpace(kv.Value) ? "-" : kv.Value.Trim();
            }
            catch { }
        }

        private void GuardarPerfilesPersistidos()
        {
            Directory.CreateDirectory(_carpetaApp);
            File.WriteAllText(RutaPerfilesJson, JsonSerializer.Serialize(_perfilesGuardados, JsonPrettyOptions), Encoding.UTF8);
        }

        private void CargarRolesYBaneados()
        {
            if (!File.Exists(RutaEstadoExtraJson)) return;
            try
            {
                var dto = JsonSerializer.Deserialize<EstadoExtraDto>(File.ReadAllText(RutaEstadoExtraJson, Encoding.UTF8));
                if (dto?.Roles != null)
                    _rolesGuardados = new Dictionary<string, string>(dto.Roles, StringComparer.OrdinalIgnoreCase);
                if (dto?.Baneados != null)
                    _baneados = new HashSet<string>(dto.Baneados, StringComparer.OrdinalIgnoreCase);
                if (dto?.MotivosBaneo != null)
                    _motivosBaneo = new Dictionary<string, string>(dto.MotivosBaneo, StringComparer.OrdinalIgnoreCase);
            }
            catch { }
        }

        private void GuardarRolesYBaneados()
        {
            Directory.CreateDirectory(_carpetaApp);
            var dto = new EstadoExtraDto(_rolesGuardados, [.. _baneados.OrderBy(x => x)], _motivosBaneo);
            File.WriteAllText(RutaEstadoExtraJson, JsonSerializer.Serialize(dto, JsonPrettyOptions), Encoding.UTF8);
        }

        private void BtnConductorFicha_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button { Tag: ConductorRow fila })
                AbrirFichaConductor(fila);
        }

        private void BtnConductorFichaPorNombre_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn) return;
            string nombre = btn.Tag?.ToString() ?? "";
            var fila = _todosConductores.FirstOrDefault(c => string.Equals(c.Conductor, nombre, StringComparison.OrdinalIgnoreCase));
            if (fila != null) AbrirFichaConductor(fila);
        }

        private void AbrirFichaConductor(ConductorRow fila)
        {
            _conductorFichaActual = fila;
            TxtFichaNombre.Text = fila.Conductor;
            TxtFichaEstado.Text = $"{fila.Estado} · {fila.TiempoSinRutear}";
            TxtFichaEstado.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(fila.Estado == "Activo" ? "#4ADE80" : "#F87171"));
            TxtFichaResumen.Text = $"{fila.Viajes} viajes · {fila.KmTotal} · Carrera: {fila.ViajesCarrera}";
            TxtFichaPerfilId.Text = fila.PerfilId == "-" ? "" : fila.PerfilId;
            TxtFichaMotivoBan.Text = _motivosBaneo.TryGetValue(fila.Conductor, out var mot) ? mot : "";

            foreach (ComboBoxItem item in CmbFichaRol.Items)
            {
                if (string.Equals(item.Content?.ToString(), fila.Rol, StringComparison.OrdinalIgnoreCase))
                {
                    CmbFichaRol.SelectedItem = item;
                    break;
                }
            }

            bool puedeGestionar = TienePermisoGestion();
            CmbFichaRol.IsEnabled = puedeGestionar;
            TxtFichaPerfilId.IsReadOnly = !puedeGestionar;
            TxtFichaMotivoBan.IsReadOnly = !puedeGestionar;
            BtnGuardarFicha.IsEnabled = puedeGestionar;
            BtnQuitarFicha.IsEnabled = puedeGestionar;
            BtnBanearFicha.IsEnabled = puedeGestionar;

            bool estaBaneado = _baneados.Contains(fila.Conductor);
            BtnBanearFicha.Content = estaBaneado ? "Desbanear" : "Banear";
            BtnBanearFicha.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(estaBaneado ? "#14532D" : "#991B1B"));

            OverlayFichaConductor.Visibility = Visibility.Visible;
        }

        private void BtnCerrarFicha_Click(object sender, RoutedEventArgs e) =>
            OverlayFichaConductor.Visibility = Visibility.Collapsed;

        private void OverlayFicha_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) =>
            OverlayFichaConductor.Visibility = Visibility.Collapsed;

        private void FichaCard_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) =>
            e.Handled = true;

        private void BtnGuardarFichaPerfil_Click(object sender, RoutedEventArgs e)
        {
            if (!TienePermisoGestion() || _conductorFichaActual == null) return;

            string limpio = new string((TxtFichaPerfilId.Text ?? "").Where(char.IsDigit).ToArray());
            string valor = string.IsNullOrEmpty(limpio) ? "-" : limpio;
            string rolElegido = (CmbFichaRol.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "EMPLEADO";

            _perfilesGuardados[_conductorFichaActual.Conductor] = valor;
            _rolesGuardados[_conductorFichaActual.Conductor] = rolElegido;

            if (!string.IsNullOrWhiteSpace(TxtFichaMotivoBan.Text))
                _motivosBaneo[_conductorFichaActual.Conductor] = TxtFichaMotivoBan.Text.Trim();

            GuardarPerfilesPersistidos();
            GuardarRolesYBaneados();

            foreach (var c in _todosConductores.Where(x => string.Equals(x.Conductor, _conductorFichaActual.Conductor, StringComparison.OrdinalIgnoreCase)))
            {
                c.PerfilId = valor;
                c.Rol = rolElegido;
            }

            TxtFichaPerfilId.Text = valor == "-" ? "" : valor;
            RegistrarCambio($"Actualizó {_conductorFichaActual.Conductor} -> Rol: {rolElegido}, ID TB: {valor}");
            AplicarFiltrosYVista();
            TxtEstadoBarra.Text = $"Guardado {_conductorFichaActual.Conductor}: ID {valor} · Rol {rolElegido}";
        }

        private void BtnQuitarFichaPerfil_Click(object sender, RoutedEventArgs e)
        {
            if (!TienePermisoGestion() || _conductorFichaActual == null) return;
            _perfilesGuardados[_conductorFichaActual.Conductor] = "-";
            GuardarPerfilesPersistidos();

            foreach (var c in _todosConductores.Where(x => string.Equals(x.Conductor, _conductorFichaActual.Conductor, StringComparison.OrdinalIgnoreCase)))
                c.PerfilId = "-";

            TxtFichaPerfilId.Text = "";
            RegistrarCambio($"Quitó ID TrucksBook de {_conductorFichaActual.Conductor}");
            AplicarFiltrosYVista();
            TxtEstadoBarra.Text = $"ID quitado para {_conductorFichaActual.Conductor}";
        }

        private void BtnBanearFicha_Click(object sender, RoutedEventArgs e)
        {
            if (!TienePermisoGestion() || _conductorFichaActual == null) return;
            string nombre = _conductorFichaActual.Conductor;

            if (_baneados.Remove(nombre))
            {
                if (_rolesGuardados.TryGetValue(nombre, out var r) && r is "EX-EMPLEADO" or "BANEADO")
                    _rolesGuardados[nombre] = "EMPLEADO";
                RegistrarCambio($"Desbaneó a {nombre}");
                TxtEstadoBarra.Text = $"{nombre} desbaneado.";
            }
            else
            {
                _baneados.Add(nombre);
                _rolesGuardados[nombre] = "BANEADO";
                string motivo = string.IsNullOrWhiteSpace(TxtFichaMotivoBan.Text) ? "Sin motivo especificado" : TxtFichaMotivoBan.Text.Trim();
                _motivosBaneo[nombre] = motivo;
                RegistrarCambio($"Baneó a {nombre} (Motivo: {motivo})");
                TxtEstadoBarra.Text = $"{nombre} enviado a Baneados.";
            }

            GuardarRolesYBaneados();
            OverlayFichaConductor.Visibility = Visibility.Collapsed;
            AplicarFiltrosYVista();
        }

        private void BtnDesbanearFila_Click(object sender, RoutedEventArgs e)
        {
            if (!TienePermisoGestion())
            {
                MessageBox.Show("Solo MODERADOR, ADMIN o ADMIN / CREADOR pueden desbanear.", "Permisos", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (sender is not Button btn) return;
            string nombre = btn.Tag?.ToString() ?? "";
            if (string.IsNullOrWhiteSpace(nombre)) return;

            _baneados.Remove(nombre);
            if (_rolesGuardados.TryGetValue(nombre, out var r) && r is "EX-EMPLEADO" or "BANEADO")
                _rolesGuardados[nombre] = "EMPLEADO";

            GuardarRolesYBaneados();
            RegistrarCambio($"Desbaneó a {nombre}");
            AplicarFiltrosYVista();
            TxtEstadoBarra.Text = $"{nombre} desbaneado.";
        }

        private void BtnCopiarUrlFicha_Click(object sender, RoutedEventArgs e)
        {
            string limpio = new string((TxtFichaPerfilId.Text ?? "").Where(char.IsDigit).ToArray());
            if (!long.TryParse(limpio, out var num) || num <= 0) return;

            Clipboard.SetText($"https://trucksbook.eu/profile/{num}");
            TxtEstadoBarra.Text = $"URL copiada: https://trucksbook.eu/profile/{num}";
        }

        private void BtnAbrirFichaNavegador_Click(object sender, RoutedEventArgs e)
        {
            string limpio = new string((TxtFichaPerfilId.Text ?? "").Where(char.IsDigit).ToArray());
            AbrirPerfilUrl(limpio);
        }

        private void BtnVerViajesConductor_Click(object sender, RoutedEventArgs e)
        {
            if (_conductorFichaActual == null) return;
            TxtBuscar.Text = _conductorFichaActual.Conductor;
            _tabActual = "Detalle de viajes";
            OverlayFichaConductor.Visibility = Visibility.Collapsed;
            ActualizarEstadoBotones();
            AplicarFiltrosYVista();
        }

        private void BtnPerfilLink_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn)
                AbrirPerfilUrl(btn.Tag?.ToString() ?? "");
        }

        private static void AbrirPerfilUrl(string idTexto)
        {
            if (!long.TryParse(idTexto.Trim(), out var perfilNum) || perfilNum <= 0)
            {
                MessageBox.Show("Este conductor aún no tiene un ID de TrucksBook. Haz clic en su nombre para asignarlo.",
                    "Perfil TrucksBook", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            Process.Start(new ProcessStartInfo($"https://trucksbook.eu/profile/{perfilNum}") { UseShellExecute = true });
        }

        private void CargarRecursosVisuales()
        {
            var icoPath = Path.Combine(AppContext.BaseDirectory, "carpinchito.ico");
            if (File.Exists(icoPath))
            {
                try
                {
                    var icoFrame = BitmapFrame.Create(new Uri(icoPath, UriKind.Absolute));
                    icoFrame.Freeze();
                    Icon = icoFrame;
                }
                catch { }
            }

            var pngPath = Path.Combine(AppContext.BaseDirectory, "carpinchito.png");
            var bmp = CargarImagenSinBloqueo(pngPath);
            if (bmp != null)
                ImgHeaderCarpinchito.Source = bmp;
        }

        private void Window_SourceInitialized(object? sender, EventArgs e) =>
            AplicarPantallaCompletaMonitorPrincipal();

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            AplicarPantallaCompletaMonitorPrincipal();
            AplicarRecorteRedondeadoTablas();
        }

        private void AplicarPantallaCompletaMonitorPrincipal()
        {
            var area = SystemParameters.WorkArea;
            WindowState = WindowState.Normal;
            Left = area.Left;
            Top = area.Top;
            Width = area.Width;
            Height = area.Height;
            MinWidth = area.Width;
            MaxWidth = area.Width;
            MinHeight = area.Height;
            MaxHeight = area.Height;
        }

        private void TopBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) { }

        private void BtnTab_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn) return;
            _tabActual = btn.Content?.ToString() ?? "Conductores";
            ActualizarEstadoBotones();
            AplicarFiltrosYVista();
        }

        private void BtnFiltro_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn) return;
            _filtroVelocidad = btn.Content?.ToString() ?? "TODOS";
            ActualizarEstadoBotones();
            AplicarFiltrosYVista();
        }

        private void TxtBuscar_TextChanged(object sender, TextChangedEventArgs e) =>
            AplicarFiltrosYVista();

        private void ActualizarEstadoBotones()
        {
            BtnTabBaneados.Content = $"Baneados ({_baneados.Count})";

            var activeBg = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2563EB"));
            var idleBg = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0E192E"));

            Button[] tabs = [BtnTabConductores, BtnTabDetalle, BtnTabClasificacion, BtnTabBaneados];
            foreach (var b in tabs)
            {
                string label = b.Content?.ToString() ?? "";
                bool selected = (_tabActual.StartsWith("Baneados") && label.StartsWith("Baneados"))
                                || string.Equals(label, _tabActual, StringComparison.OrdinalIgnoreCase);
                b.Background = selected ? activeBg : idleBg;
            }

            Button[] filtros = [BtnFiltroTodos, BtnFiltroCarrera];
            foreach (var b in filtros)
                b.Background = string.Equals(b.Content?.ToString(), _filtroVelocidad, StringComparison.OrdinalIgnoreCase) ? activeBg : idleBg;
        }

        private void AplicarFiltrosYVista()
        {
            if (BorderConductores == null) return;

            try
            {
                BtnTabBaneados.Content = $"Baneados ({_baneados.Count})";
                string q = (TxtBuscar?.Text ?? "").Trim();
                bool esCarrera = _filtroVelocidad == "CARRERA";

                ColEstadoVelocidad.Header = esCarrera ? "ÚLTIMA CARRERA" : "TIEMPO SIN RUTEAR";
                ColClasifVelocidad.Header = esCarrera ? "ÚLTIMA CARRERA" : "TIEMPO SIN RUTEAR";

                BorderConductores.Visibility = Visibility.Collapsed;
                BorderDetalle.Visibility = Visibility.Collapsed;
                BorderClasificacion.Visibility = Visibility.Collapsed;
                BorderBaneados.Visibility = Visibility.Collapsed;

                var conteoCarreras = _todosConductores
                    .Where(c => c.ViajesCarrera > 0)
                    .GroupBy(c => c.Conductor, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.Max(x => x.ViajesCarrera), StringComparer.OrdinalIgnoreCase);

                IEnumerable<ViajeRow> viajesFiltrados = _todosViajes.Where(v => !_baneados.Contains(v.Nombre));
                if (esCarrera)
                    viajesFiltrados = viajesFiltrados.Where(v => v.EsCarrera);

                if (!string.IsNullOrEmpty(q))
                    viajesFiltrados = viajesFiltrados.Where(v =>
                        v.Nombre.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                        v.Desde.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                        v.Hasta.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                        v.Carga.Contains(q, StringComparison.OrdinalIgnoreCase));

                _viajesFiltrados.Clear();
                foreach (var v in viajesFiltrados.OrderByDescending(x => x.FechaHora))
                {
                    v.Rol = ObtenerRol(v.Nombre);
                    int cant = conteoCarreras.TryGetValue(v.Nombre, out var n) ? n : 0;
                    if (cant == 0 && v.EsCarrera) cant = 1;
                    v.ConductorTieneCarrera = esCarrera && cant > 0;
                    v.ConductorCarreraBadgeTexto = cant > 0 ? $"CARRERA ×{cant}" : "";
                    _viajesFiltrados.Add(v);
                }

                IEnumerable<ConductorRow> conductoresActivos = _todosConductores.Where(c => !_baneados.Contains(c.Conductor));
                if (esCarrera)
                    conductoresActivos = conductoresActivos.Where(c => c.ViajesCarrera > 0);

                if (!string.IsNullOrEmpty(q))
                    conductoresActivos = conductoresActivos.Where(c =>
                        c.Conductor.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                        c.PerfilId.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                        c.UltimaRuta.Contains(q, StringComparison.OrdinalIgnoreCase));

                var listaCond = conductoresActivos.OrderByDescending(c => c.KmNumerico).ToList();

                _conductoresFiltrados.Clear();
                foreach (var c in listaCond)
                {
                    c.Rol = ObtenerRol(c.Conductor);
                    c.MostrarBadgeCarrera = esCarrera;
                    c.ColumnaDerecha = esCarrera
                        ? (string.IsNullOrWhiteSpace(c.TiempoUltimaCarrera) ? c.TiempoSinRutear : c.TiempoUltimaCarrera)
                        : c.TiempoSinRutear;
                    _conductoresFiltrados.Add(c);
                }

                _clasificacionRows.Clear();
                int puesto = 1;
                foreach (var c in listaCond)
                {
                    double prom = c.Viajes > 0 ? c.KmNumerico / c.Viajes : 0;
                    _clasificacionRows.Add(new ClasificacionRow
                    {
                        Puesto = puesto++,
                        Conductor = c.Conductor,
                        Rol = c.Rol,
                        TieneCarrera = esCarrera && c.ViajesCarrera > 0,
                        CarreraBadgeTexto = c.ViajesCarrera > 0 ? $"CARRERA ×{c.ViajesCarrera}" : "",
                        Estado = c.Estado,
                        Viajes = c.Viajes,
                        KmNumerico = c.KmNumerico,
                        KmTotal = c.KmTotal,
                        PromKmNum = prom,
                        PromKmViaje = $"{prom:N0} km".Replace(',', '.'),
                        UltimaRuta = c.UltimaRuta,
                        ColumnaDerecha = esCarrera
                            ? (string.IsNullOrWhiteSpace(c.TiempoUltimaCarrera) ? c.TiempoSinRutear : c.TiempoUltimaCarrera)
                            : c.TiempoSinRutear
                    });
                }

                _baneadosRows.Clear();
                foreach (var nombre in _baneados.OrderBy(x => x))
                {
                    string motivo = _motivosBaneo.TryGetValue(nombre, out var m) && !string.IsNullOrWhiteSpace(m) ? m : "Sin motivo";
                    if (!string.IsNullOrEmpty(q) &&
                        !nombre.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                        !motivo.Contains(q, StringComparison.OrdinalIgnoreCase))
                        continue;

                    _baneadosRows.Add(new BaneadoRow
                    {
                        Conductor = nombre,
                        Motivo = motivo,
                        PerfilId = ObtenerPerfil(nombre),
                        Rol = "BANEADO"
                    });
                }

                if (_tabActual == "Detalle de viajes")
                    BorderDetalle.Visibility = Visibility.Visible;
                else if (_tabActual == "Clasificación")
                    BorderClasificacion.Visibility = Visibility.Visible;
                else if (_tabActual.StartsWith("Baneados"))
                    BorderBaneados.Visibility = Visibility.Visible;
                else
                    BorderConductores.Visibility = Visibility.Visible;

                AplicarRecorteRedondeadoTablas();

                GridConductores.Items.Refresh();
                GridDetalleViajes.Items.Refresh();
                GridClasificacion.Items.Refresh();
                GridBaneados.Items.Refresh();
            }
            catch (Exception ex)
            {
                BorderConductores.Visibility = Visibility.Visible;
                TxtEstadoBarra.Text = $"Error al renderizar vista: {ex.Message}";
                MessageBox.Show($"No se pudieron actualizar las tablas: {ex.Message}", "Error de vista", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CargarDatosBase()
        {
            _todosConductores.Clear();
            _todosViajes.Clear();

            var baseConductores = new List<ConductorRow>
            {
                new() { Conductor = "Nicolas_Galma", Estado = "Activo", PerfilId = ObtenerPerfil("Nicolas_Galma"), Rol = ObtenerRol("Nicolas_Galma"), Viajes = 76, KmNumerico = 118479, KmTotal = "118.479 km", UltimaRuta = "Plottier -> Mendoza · Hace 14 horas", TiempoSinRutear = "14 h", TiempoUltimaCarrera = "Hace 14 horas" },
                new() { Conductor = "Nico-Tucu", Estado = "Activo", PerfilId = ObtenerPerfil("Nico-Tucu"), Rol = ObtenerRol("Nico-Tucu"), Viajes = 66, KmNumerico = 97026, KmTotal = "97.026 km", UltimaRuta = "Salta -> Puertomadryn · Hace 13 horas", TiempoSinRutear = "13 h", ViajesCarrera = 6, MaxVelCarrera = 115, RutaMaxCarrera = "Jujuy -> Catriel", TiempoUltimaCarrera = "Hace 13 horas" },
                new() { Conductor = "iLuciano", Estado = "Activo", PerfilId = ObtenerPerfil("iLuciano"), Rol = ObtenerRol("iLuciano"), Viajes = 17, KmNumerico = 10277, KmTotal = "10.277 km", UltimaRuta = "Plottier -> Mendoza · Hace 14 horas", TiempoSinRutear = "14 h", TiempoUltimaCarrera = "Hace 14 horas" }
            };

            var baseViajes = new List<ViajeRow>
            {
                new() { Fecha = "2026-12-27", Hora = "03:34", Nombre = "Nicolas_Galma", Rol = ObtenerRol("Nicolas_Galma"), Desde = "Plottier", Hasta = "Mendoza", Carga = "Carga base", Km = 1184, VelMax = 90, TrucksBookId = "BASE-1" },
                new() { Fecha = "2026-12-27", Hora = "04:30", Nombre = "Nico-Tucu", Rol = ObtenerRol("Nico-Tucu"), Desde = "Salta", Hasta = "Puertomadryn", Carga = "Carga carrera", Km = 1420, VelMax = 115, TrucksBookId = "BASE-2" },
                new() { Fecha = "2026-12-27", Hora = "03:34", Nombre = "iLuciano", Rol = ObtenerRol("iLuciano"), Desde = "Plottier", Hasta = "Mendoza", Carga = "Carga base", Km = 1184, VelMax = 89, TrucksBookId = "BASE-3" }
            };

            _todosConductores.AddRange(baseConductores);
            _todosViajes.AddRange(baseViajes);

            TxtViajes.Text = "326";
            TxtReales.Text = "315";
            TxtCarrera.Text = "11";
            TxtKm.Text = "388.449 Km";
            TxtEstadoBarra.Text = "Mostrando datos base (importa un CSV para cargar el historial completo)";
        }

        private string ObtenerPerfil(string nombre) =>
            _perfilesGuardados.TryGetValue(nombre, out var id) && !string.IsNullOrWhiteSpace(id) ? id : "-";

        private string ObtenerRol(string nombre)
        {
            if (_baneados.Contains(nombre)) return "BANEADO";
            if (_rolesGuardados.TryGetValue(nombre, out var rol) && !string.IsNullOrWhiteSpace(rol))
            {
                if (string.Equals(rol, "CONDUCTOR", StringComparison.OrdinalIgnoreCase)) return "EMPLEADO";
                if (string.Equals(rol, "EX-EMPLEADO", StringComparison.OrdinalIgnoreCase)) return "BANEADO";
                return rol;
            }
            return "EMPLEADO";
        }

        private void LimpiarViajes()
        {
            _todosConductores.Clear();
            _todosViajes.Clear();
            _conductoresFiltrados.Clear();
            _viajesFiltrados.Clear();
            _clasificacionRows.Clear();
            TxtViajes.Text = "0";
            TxtReales.Text = "0";
            TxtCarrera.Text = "0";
            TxtKm.Text = "0 Km";
            RegistrarCambio("Limpió viajes y métricas");
            TxtEstadoBarra.Text = "Viajes y métricas limpiados.";
        }

        private void BtnLimpiarViajes_Click(object sender, RoutedEventArgs e)
        {
            if (_todosViajes.Count == 0 && _todosConductores.Count == 0)
            {
                LimpiarViajes();
                return;
            }
            if (MessageBox.Show("¿Limpiar todos los viajes y conductores cargados?", "Limpiar viajes", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                LimpiarViajes();
        }

        private void BtnImportarCsv_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "Archivos CSV (*.csv)|*.csv|Todos (*.*)|*.*" };
            if (dlg.ShowDialog() != true) return;

            try
            {
                if (ChkLimpiarAlImportar.IsChecked == true)
                    LimpiarViajes();

                CargarDesdeCsv(dlg.FileName, Path.GetFileName(dlg.FileName));

                Directory.CreateDirectory(_carpetaApp);
                File.Copy(dlg.FileName, RutaRespaldoCsv, overwrite: true);
                RegistrarCambio($"Importó CSV: {Path.GetFileName(dlg.FileName)}");
                AplicarFiltrosYVista();
            }
            catch (Exception ex)
            {
                TxtEstadoBarra.Text = $"Error al importar CSV: {ex.Message}";
                MessageBox.Show($"No se pudo importar el CSV: {ex.Message}", "Error CSV", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CargarDesdeCsv(string ruta, string etiquetaOrigen)
        {
            var lineas = File.ReadAllLines(ruta, Encoding.UTF8);
            if (lineas.Length <= 1) return;

            char sep = lineas[0].Contains(';') ? ';' : ',';
            var headers = SplitCsvLine(lineas[0], sep);

            int idxNombre = IndexOfHeader(headers, "Nombre");
            int idxDesde = IndexOfHeader(headers, "Desde");
            int idxHasta = IndexOfHeader(headers, "Hasta");
            int idxCarga = IndexOfHeader(headers, "Carga");
            int idxKm = IndexOfHeader(headers, "Distancia Aceptada");
            int idxVel = IndexOfHeader(headers, "Máxima velocidad alcanzada");
            int idxTbId = IndexOfHeader(headers, "TrucksBookID");
            int idxFecha = IndexOfHeader(headers, "Fecha");
            int idxHora = IndexOfHeader(headers, "Hora");

            if (idxNombre < 0) return;

            _todosViajes.Clear();
            _todosConductores.Clear();

            var grupos = new Dictionary<string, (int Viajes, int Carrera, double Km, DateTime UltimaFecha, string UltimaRutaBase, DateTime UltimaCarreraDt, double MaxVelCarrera, string RutaMaxCarrera)>(StringComparer.OrdinalIgnoreCase);
            int reales = 0, carrera = 0;
            double kmGlobales = 0;

            foreach (var linea in lineas.Skip(1).Where(l => !string.IsNullOrWhiteSpace(l)))
            {
                var cols = SplitCsvLine(linea, sep);
                string nombre = GetCol(cols, idxNombre);
                if (string.IsNullOrWhiteSpace(nombre)) continue;

                double km = ParseNumero(GetCol(cols, idxKm));
                double vel = ParseNumero(GetCol(cols, idxVel));
                string desde = GetCol(cols, idxDesde);
                string hasta = GetCol(cols, idxHasta);
                string fecha = GetCol(cols, idxFecha);
                string hora = GetCol(cols, idxHora);

                _todosViajes.Add(new ViajeRow
                {
                    Fecha = fecha,
                    Hora = hora,
                    Nombre = nombre,
                    Rol = ObtenerRol(nombre),
                    Desde = desde,
                    Hasta = hasta,
                    Carga = GetCol(cols, idxCarga),
                    Km = km,
                    VelMax = vel,
                    TrucksBookId = GetCol(cols, idxTbId)
                });

                TryParseFechaViaje(fecha, hora, out var dt);
                string rutaBase = $"{desde} -> {hasta}".Trim();

                bool esCarrera = vel > 100;
                kmGlobales += km;
                if (esCarrera) carrera++; else reales++;

                if (!grupos.TryGetValue(nombre, out var acc))
                {
                    grupos[nombre] = (
                        1,
                        esCarrera ? 1 : 0,
                        km,
                        dt,
                        rutaBase,
                        esCarrera ? dt : DateTime.MinValue,
                        esCarrera ? vel : 0,
                        esCarrera ? rutaBase : "");
                }
                else
                {
                    bool masReciente = dt >= acc.UltimaFecha;
                    bool carreraMasReciente = esCarrera && dt >= acc.UltimaCarreraDt;
                    bool nuevaMaxVel = esCarrera && vel > acc.MaxVelCarrera;
                    grupos[nombre] = (
                        acc.Viajes + 1,
                        acc.Carrera + (esCarrera ? 1 : 0),
                        acc.Km + km,
                        masReciente ? dt : acc.UltimaFecha,
                        masReciente ? rutaBase : acc.UltimaRutaBase,
                        carreraMasReciente ? dt : acc.UltimaCarreraDt,
                        nuevaMaxVel ? vel : acc.MaxVelCarrera,
                        nuevaMaxVel ? rutaBase : acc.RutaMaxCarrera
                    );
                }
            }

            if (grupos.Count == 0) return;

            DateTime referencia = grupos.Values.Max(g => g.UltimaFecha);
            if (referencia == DateTime.MinValue) referencia = DateTime.Now;

            foreach (var g in grupos.OrderByDescending(x => x.Value.Km))
            {
                var span = g.Value.UltimaFecha == DateTime.MinValue ? TimeSpan.Zero : referencia - g.Value.UltimaFecha;
                string sinRutear = span.TotalHours < 0
                    ? "0 h"
                    : ((int)span.TotalDays > 0 ? $"{(int)span.TotalDays} d {span.Hours} h" : $"{Math.Max(0, (int)span.TotalHours)} h");

                string haceUltimaRuta = g.Value.UltimaFecha == DateTime.MinValue
                    ? "Sin fecha"
                    : FormatearHaceTiempo(span.TotalHours < 0 ? TimeSpan.Zero : span);

                string haceCarrera = g.Value.UltimaCarreraDt == DateTime.MinValue
                    ? sinRutear
                    : FormatearHaceTiempo(referencia - g.Value.UltimaCarreraDt < TimeSpan.Zero ? TimeSpan.Zero : referencia - g.Value.UltimaCarreraDt);

                _todosConductores.Add(new ConductorRow
                {
                    Conductor = g.Key,
                    Estado = span.TotalHours <= 24 ? "Activo" : "Inactivo",
                    PerfilId = ObtenerPerfil(g.Key),
                    Rol = ObtenerRol(g.Key),
                    Viajes = g.Value.Viajes,
                    ViajesCarrera = g.Value.Carrera,
                    MaxVelCarrera = g.Value.MaxVelCarrera,
                    RutaMaxCarrera = g.Value.RutaMaxCarrera,
                    TiempoUltimaCarrera = haceCarrera,
                    KmNumerico = g.Value.Km,
                    KmTotal = $"{g.Value.Km:N0} km".Replace(',', '.'),
                    UltimaRuta = $"{g.Value.UltimaRutaBase} · {haceUltimaRuta}",
                    TiempoSinRutear = sinRutear
                });
            }

            TxtViajes.Text = (reales + carrera).ToString();
            TxtReales.Text = reales.ToString();
            TxtCarrera.Text = carrera.ToString();
            TxtKm.Text = $"{kmGlobales:N0} Km".Replace(',', '.');
            TxtEstadoBarra.Text = $"{_todosConductores.Count} conductores · {_todosViajes.Count} viajes ({etiquetaOrigen})";
        }

        private void BtnExportarCsv_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog { Filter = "Archivos CSV (*.csv)|*.csv", FileName = "trucksbook_208698_conductores.csv" };
            if (dlg.ShowDialog() != true) return;

            var sb = new StringBuilder();
            sb.AppendLine("CONDUCTOR;ROL;ESTADO;PERFIL_TRUCKSBOOK;VIAJES;KM_TOTAL;ULTIMA_RUTA;TIEMPO_SIN_RUTEAR");
            foreach (var c in _conductoresFiltrados)
                sb.AppendLine($"{Esc(c.Conductor)};{Esc(c.Rol)};{Esc(c.Estado)};{Esc(c.PerfilId)};{c.Viajes};{Esc(c.KmTotal)};{Esc(c.UltimaRuta)};{Esc(c.TiempoSinRutear)}");

            File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
            TxtEstadoBarra.Text = $"Exportado a {dlg.FileName}";
        }

        private void BtnCerrarSesion_Click(object sender, RoutedEventArgs e) => Application.Current.Shutdown();

        private static int IndexOfHeader(List<string> headers, string name) =>
            headers.FindIndex(h => string.Equals(h.Trim(), name, StringComparison.OrdinalIgnoreCase));

        private static string GetCol(List<string> cols, int idx) => idx >= 0 && idx < cols.Count ? cols[idx].Trim() : "";

        private static double ParseNumero(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return 0;
            string limpio = raw.Replace(" ", "").Replace(".", "").Replace(',', '.');
            return double.TryParse(limpio, NumberStyles.Any, CultureInfo.InvariantCulture, out var val) ? val : 0;
        }

        private static List<string> SplitCsvLine(string line, char sep)
        {
            var res = new List<string>();
            var sb = new StringBuilder();
            bool enComillas = false;
            foreach (char c in line)
            {
                if (c == '"') { enComillas = !enComillas; continue; }
                if (c == sep && !enComillas) { res.Add(sb.ToString()); sb.Clear(); continue; }
                sb.Append(c);
            }
            res.Add(sb.ToString());
            return res;
        }

        private static string Esc(string valor) => $"\"{valor.Replace("\"", "\"\"")}\"";
    }
}