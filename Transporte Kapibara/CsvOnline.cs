using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Transporte_Kapibara
{
    // El staff publica su CSV y las demás PC lo descargan solas
    public partial class MainWindow
    {
        private void AgregarCsvOnline()
        {
            var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            http.DefaultRequestHeaders.Add("apikey", TeleClave);
            string marca = Path.Combine(_carpetaApp, "csv_online_fecha.txt");
            string LeerLocal() => File.Exists(RutaRespaldoCsv) ? File.ReadAllText(RutaRespaldoCsv, Encoding.UTF8) : "";
            string conocido = LeerLocal();
            bool ocupado = false;

            async Task Sincronizar()
            {
                if (ocupado) return;
                ocupado = true;
                try
                {
                    string local = LeerLocal();
                    // Publicar: hay sesión staff y se importó un CSV nuevo (con kilómetros)
                    if (_teleSesion.Token != "" && local != conocido && _todosViajes.Sum(v => v.Km) > 0)
                    {
                        string ahora = DateTimeOffset.UtcNow.ToString("o");
                        await TeleEnviar(http, HttpMethod.Post, "/rest/v1/csv_compartido?on_conflict=id",
                            new { id = 1, contenido = local, actualizado = ahora }, _teleSesion.Token, "resolution=merge-duplicates");
                        conocido = local;
                        TxtEstadoBarra.Text = "CSV publicado para todo el equipo.";
                        return;
                    }

                    using var json = JsonDocument.Parse(await TeleEnviar(http, HttpMethod.Get, "/rest/v1/csv_compartido?select=actualizado&id=eq.1"));
                    if (json.RootElement.GetArrayLength() == 0)
                    {
                        if (local != "") conocido = ""; // todavía no hay ninguno: el staff publica el suyo
                        return;
                    }
                    var fecha = json.RootElement[0].GetProperty("actualizado").GetDateTimeOffset();
                    if (File.Exists(marca) && File.ReadAllText(marca) == fecha.ToString("o")) return;

                    using var datos = JsonDocument.Parse(await TeleEnviar(http, HttpMethod.Get, "/rest/v1/csv_compartido?select=contenido&id=eq.1"));
                    string contenido = datos.RootElement[0].GetProperty("contenido").GetString() ?? "";
                    if (contenido == "") return;
                    Directory.CreateDirectory(_carpetaApp);
                    File.WriteAllText(RutaRespaldoCsv, contenido, new UTF8Encoding(false));
                    CargarDesdeCsv(RutaRespaldoCsv, $"CSV del staff, {fecha.ToLocalTime():dd/MM HH:mm}");
                    AplicarFiltrosYVista();
                    conocido = contenido;
                    File.WriteAllText(marca, fecha.ToString("o"));
                }
                catch (Exception ex) { TxtEstadoBarra.Text = $"CSV online: {ex.Message}"; }
                finally { ocupado = false; }
            }

            var reloj = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            reloj.Tick += async (_, _) => await Sincronizar();
            reloj.Start();
            Dispatcher.BeginInvoke(new Action(async () => await Sincronizar()), DispatcherPriority.ApplicationIdle);
            Closed += (_, _) => { reloj.Stop(); http.Dispose(); };
        }
    }
}