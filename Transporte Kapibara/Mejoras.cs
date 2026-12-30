using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace Transporte_Kapibara
{
    // Permisos de empleados, tiempo en línea, minimizar y reportes
    public partial class MainWindow
    {
        private static bool PuedeEntrar(string rol) => rol is not ("BANEADO" or "EX-EMPLEADO");

        private static IEnumerable<Button> Botones(DependencyObject raiz)
        {
            foreach (var hijo in LogicalTreeHelper.GetChildren(raiz).OfType<DependencyObject>())
            {
                if (hijo is Button b) yield return b;
                foreach (var nieto in Botones(hijo)) yield return nieto;
            }
        }

        private void AgregarMejoras()
        {
            // Arriba, a la izquierda de TODOS / CARRERA
            var barra = (Panel)BtnFiltroTodos.Parent;
            var reportar = new Button { Content = "Reportar error", Style = BtnTabBaneados.Style, Margin = new Thickness(0, 0, 8, 0) };
            var minimizar = new Button { Content = "Minimizar", Style = BtnTabBaneados.Style, Margin = new Thickness(0, 0, 16, 0) };
            barra.Children.Insert(0, reportar);
            barra.Children.Insert(1, minimizar);
            minimizar.Click += (_, _) => WindowState = WindowState.Minimized;

            var cuerpo = new StackPanel { Width = 460, Margin = new Thickness(20) };
            var popup = new Popup
            {
                PlacementTarget = reportar,
                Placement = PlacementMode.Bottom,
                StaysOpen = false,
                AllowsTransparency = true,
                VerticalOffset = 10,
                Child = new Border
                {
                    Background = TeleColor("#111B30"),
                    BorderBrush = TeleColor("#2A3B5F"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(14),
                    Child = cuerpo
                }
            };
            TeleTexto(cuerpo, 20).Text = "🛠 Reportar un error";
            TeleTexto(cuerpo, 12, "#94A3B8").Text = "Contá qué pasó y en qué pantalla.";
            var texto = new TextBox
            {
                MaxLength = 500,
                Height = 80,
                TextWrapping = TextWrapping.Wrap,
                AcceptsReturn = true,
                Padding = new Thickness(8),
                Background = TeleColor("#0C1322"),
                Foreground = TeleColor("#FFFFFF"),
                CaretBrush = TeleColor("#FFFFFF")
            };
            var enviar = new Button { Content = "Enviar reporte", Style = BtnTabBaneados.Style, Margin = new Thickness(0, 8, 0, 0) };
            texto.Margin = new Thickness(0, 8, 0, 0);
            cuerpo.Children.Add(texto);
            var contador = TeleTexto(cuerpo, 11, "#64748B");
            contador.Text = "0 / 500";
            contador.HorizontalAlignment = HorizontalAlignment.Right;
            texto.TextChanged += (_, _) => contador.Text = $"{texto.Text.Length} / 500";
            cuerpo.Children.Add(enviar);
            var estado = TeleTexto(cuerpo, 12, "#94A3B8");
            var lista = new StackPanel();
            cuerpo.Children.Add(new ScrollViewer { Content = lista, MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

            var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            http.DefaultRequestHeaders.Add("apikey", TeleClave);

            async Task CargarReportes()
            {
                lista.Children.Clear();
                if (_teleSesion.Token == "") return; // solo staff online
                try
                {
                    using var json = JsonDocument.Parse(await TeleEnviar(http, HttpMethod.Get,
                        "/rest/v1/reportes?select=*&order=fecha.desc&limit=30", token: _teleSesion.Token));
                    lista.Children.Clear();
                    TeleTexto(lista, 14).Text = $"Pendientes ({json.RootElement.GetArrayLength()})";
                    foreach (var r in json.RootElement.EnumerateArray())
                        lista.Children.Add(TarjetaReporte(r.GetProperty("id").GetInt64(),
                            r.GetProperty("nombre").GetString() ?? "",
                            r.GetProperty("fecha").GetDateTimeOffset().ToLocalTime().ToString("dd/MM HH:mm"),
                            r.GetProperty("texto").GetString() ?? ""));
                }
                catch (Exception ex) { estado.Text = $"No se pudieron cargar: {ex.Message}"; }
            }

            Border TarjetaReporte(long id, string nombre, string fecha, string mensaje)
            {
                var caja = new StackPanel();
                var cabecera = new DockPanel();
                var borrar = new Button { Content = "Eliminar", Style = BtnTabBaneados.Style };
                DockPanel.SetDock(borrar, Dock.Right);
                cabecera.Children.Add(borrar);
                var quien = new StackPanel();
                cabecera.Children.Add(quien);
                TeleTexto(quien, 14, "#38BDF8").Text = nombre;
                TeleTexto(quien, 11, "#64748B").Text = fecha;
                caja.Children.Add(cabecera);
                TeleTexto(caja, 13).Text = mensaje;

                borrar.Click += async (_, _) =>
                {
                    // Primer clic pide confirmación, el segundo borra
                    if ((string)borrar.Content == "Eliminar") { borrar.Content = "¿Seguro?"; return; }
                    try
                    {
                        string hecho = await TeleEnviar(http, HttpMethod.Delete, $"/rest/v1/reportes?id=eq.{id}",
                            token: _teleSesion.Token, prefer: "return=representation");
                        if (hecho.Trim() == "[]") estado.Text = "No se pudo eliminar: sin permiso.";
                        else await CargarReportes();
                    }
                    catch (Exception ex) { estado.Text = $"No se pudo eliminar: {ex.Message}"; }
                };
                return new Border
                {
                    Child = caja,
                    Background = TeleColor("#0C1322"),
                    CornerRadius = new CornerRadius(10),
                    BorderBrush = TeleColor("#D97706"),
                    BorderThickness = new Thickness(3, 0, 0, 0),
                    Padding = new Thickness(14, 10, 14, 10),
                    Margin = new Thickness(0, 8, 0, 0)
                };
            }

            reportar.Click += async (_, _) => { estado.Text = ""; popup.IsOpen = true; await CargarReportes(); };
            enviar.Click += async (_, _) =>
            {
                if (texto.Text.Trim() == "") return;
                enviar.IsEnabled = false;
                try
                {
                    string nombre = _sesionActiva ? _usuarioSesion : "Sin sesión";
                    await TeleEnviar(http, HttpMethod.Post, "/rest/v1/reportes", new { nombre, texto = texto.Text.Trim() });
                    texto.Clear();
                    estado.Text = "Reporte enviado. ¡Gracias!";
                    await CargarReportes();
                }
                catch (Exception ex) { estado.Text = $"No se pudo enviar: {ex.Message}"; }
                finally { enviar.IsEnabled = true; }
            };

            DateTime desde = DateTime.Now;
            string usuario = "";
            var reloj = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            reloj.Tick += (_, _) =>
            {
                bool staff = TienePermisoGestion();
                foreach (var b in Botones(this))
                {
                    string c = b.Content as string ?? "";
                    if (c is "Importar CSV" or "Exportar CSV" or "Limpiar viajes") b.IsEnabled = staff;
                    if (c.Contains("cuenta", StringComparison.OrdinalIgnoreCase))
                        b.Visibility = staff || !_sesionActiva ? Visibility.Visible : Visibility.Collapsed;
                }
                BtnGuardarFicha.IsEnabled = BtnQuitarFicha.IsEnabled = BtnBanearFicha.IsEnabled = staff;
                BtnCambios.IsEnabled = staff;
                BtnRestablecerPin.Visibility = staff ? Visibility.Visible : Visibility.Collapsed;

                // Tiempo en línea desde que se abrió la app o cambió la cuenta
                if (_usuarioSesion != usuario) { usuario = _usuarioSesion; desde = DateTime.Now; }
                var t = DateTime.Now - desde;
                if (_sesionActiva)
                    TxtSesionExpira.Text = t.TotalHours >= 1 ? $"En línea · {(int)t.TotalHours} h {t.Minutes} min" : $"En línea · {t.Minutes} min";
            };
            reloj.Start();
            Closed += (_, _) => { reloj.Stop(); http.Dispose(); };
        }
    }
}