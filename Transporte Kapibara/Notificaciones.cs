using System;
using System.Collections.Generic;
using System.IO;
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
    // Avisos del staff y nuevas versiones de GitHub, sin sonido
    public partial class MainWindow
    {
        private sealed record Noticia(string Id, string Texto);

        private void AgregarNotificaciones()
        {
            AgregarMejoras();
            Dispatcher.BeginInvoke(new Action(AgregarPanelNuevo)); // después de crear el resto
            BadgeHeaderRol.Visibility = Visibility.Collapsed; // sin rol junto al nombre
            var boton = new Button { Content = "🔔 Notificaciones", Style = BtnTabBaneados.Style, Margin = new Thickness(10, 0, 0, 0) };
            ((Panel)BtnMiPerfil.Parent).Children.Add(boton);

            var cuerpo = new StackPanel { Width = 380, Margin = new Thickness(16) };
            var popup = new Popup
            {
                PlacementTarget = boton,
                Placement = PlacementMode.Bottom,
                StaysOpen = false,
                AllowsTransparency = true,
                VerticalOffset = 10,
                PopupAnimation = PopupAnimation.Fade,
                Child = new Border
                {
                    Background = TeleColor("#111B30"),
                    BorderBrush = TeleColor("#2A3B5F"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(14),
                    Child = cuerpo
                }
            };
            TeleTexto(cuerpo, 19).Text = "🔔 Notificaciones";
            var lista = new StackPanel();
            cuerpo.Children.Add(new ScrollViewer { Content = lista, MaxHeight = 280, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

            // Solo visible con sesión de staff online
            var publicar = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            TeleTexto(publicar, 12, "#94A3B8").Text = "Nuevo aviso para todos:";
            var mensaje = new TextBox
            {
                MaxLength = 300,
                TextWrapping = TextWrapping.Wrap,
                Height = 56,
                Padding = new Thickness(8),
                Background = TeleColor("#0C1322"),
                Foreground = TeleColor("#FFFFFF"),
                CaretBrush = TeleColor("#FFFFFF")
            };
            var enviar = new Button { Content = "Publicar", Style = BtnTabBaneados.Style, Margin = new Thickness(0, 8, 0, 0) };
            var error = TeleTexto(publicar, 12, "#F87171");
            error.Visibility = Visibility.Collapsed;
            publicar.Children.Add(mensaje);
            publicar.Children.Add(enviar);
            cuerpo.Children.Add(publicar);

            var web = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            web.DefaultRequestHeaders.UserAgent.ParseAdd("TransporteKapibara");
            var base_ = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            base_.DefaultRequestHeaders.Add("apikey", TeleClave);

            string archivo = Path.Combine(_carpetaApp, "notificaciones_vistas.txt");
            var vistas = new HashSet<string>(File.Exists(archivo) ? File.ReadAllLines(archivo) : []);
            var avisadas = new HashSet<string>();
            var avisos = new List<Noticia>();
            Noticia? version = null;

            List<Noticia> Todas() => (version != null ? new[] { version } : []).Concat(avisos)
                .Where(n => !vistas.Contains("x:" + n.Id)).ToList();

            void Pintar()
            {
                var todas = Todas();
                if (popup.IsOpen)
                {
                    foreach (var n in todas) vistas.Add(n.Id);
                    Directory.CreateDirectory(_carpetaApp);
                    File.WriteAllLines(archivo, vistas);
                }
                int nuevas = todas.Count(n => !vistas.Contains(n.Id));
                boton.Content = nuevas > 0 ? $"🔔 Notificaciones ({nuevas})" : "🔔 Notificaciones";
                lista.Children.Clear();
                if (todas.Count == 0) TeleTexto(lista, 13, "#94A3B8").Text = "No hay novedades.";
                foreach (var n in todas)
                {
                    var caja = new StackPanel();
                    bool esVersion = n.Id.StartsWith("v:");
                    TeleTexto(caja, 11, esVersion ? "#4ADE80" : "#38BDF8").Text = esVersion ? "ACTUALIZACIÓN" : "AVISO DEL STAFF";
                    TeleTexto(caja, 13).Text = n.Texto;
                    var acciones = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
                    var ocultar = new Button { Content = "Quitar", Style = BtnTabBaneados.Style };
                    ocultar.Click += (_, _) =>
                    {
                        vistas.Add("x:" + n.Id); // oculta solo en esta PC
                        Directory.CreateDirectory(_carpetaApp);
                        File.WriteAllLines(archivo, vistas);
                        Pintar();
                    };
                    acciones.Children.Add(ocultar);
                    if (!esVersion && _teleSesion.Token != "")
                    {
                        var borrar = new Button { Content = "Eliminar para todos", Style = BtnTabBaneados.Style, Margin = new Thickness(8, 0, 0, 0) };
                        borrar.Click += async (_, _) =>
                        {
                            try
                            {
                                string hecho = await TeleEnviar(base_, HttpMethod.Delete, $"/rest/v1/avisos?id=eq.{n.Id[2..]}",
                                    token: _teleSesion.Token, prefer: "return=representation");
                                if (hecho.Trim() != "[]") await BuscarAvisos();
                            }
                            catch (Exception ex)
                            {
                                error.Text = $"No se pudo eliminar: {ex.Message}";
                                error.Visibility = Visibility.Visible;
                            }
                        };
                        acciones.Children.Add(borrar);
                    }
                    caja.Children.Add(acciones);
                    lista.Children.Add(new Border
                    {
                        Child = caja,
                        Background = TeleColor("#0C1322"),
                        CornerRadius = new CornerRadius(8),
                        BorderBrush = TeleColor(esVersion ? "#166534" : "#1D4ED8"),
                        BorderThickness = new Thickness(3, 0, 0, 0),
                        Padding = new Thickness(12, 8, 12, 8),
                        Margin = new Thickness(0, 6, 0, 0)
                    });
                }
            }

            // Cada novedad muestra un aviso emergente una sola vez
            void Avisar()
            {
                var nuevas = Todas().Where(n => !vistas.Contains(n.Id) && avisadas.Add(n.Id)).ToList();
                if (nuevas.Count == 1) TeleAviso("Notificación", nuevas[0].Texto);
                else if (nuevas.Count > 1) TeleAviso("Notificaciones", $"Tenés {nuevas.Count} novedades.");
                Pintar();
            }

            async Task BuscarVersion()
            {
                try
                {
                    using var json = JsonDocument.Parse(await web.GetStringAsync(
                        "https://api.github.com/repos/transportekapibara-lab/transportekapibara/releases/latest"));
                    string tag = json.RootElement.GetProperty("tag_name").GetString() ?? "";
                    if (Version.TryParse(tag.TrimStart('v', 'V'), out var remota)
                        && remota > new Version(ObtenerVersionLocalApp().ToString(3)))
                        version = new Noticia("v:" + tag, $"Nueva versión {tag} disponible. Tocá Actualizar, abajo a la derecha.");
                    Avisar();
                }
                catch { } // sin conexión: se reintenta en la próxima vuelta
            }

            async Task BuscarAvisos()
            {
                try
                {
                    using var json = JsonDocument.Parse(await TeleEnviar(base_, HttpMethod.Get,
                        "/rest/v1/avisos?select=*&order=fecha.desc&limit=10"));
                    var leidos = json.RootElement.EnumerateArray().Select(e => new Noticia(
                        "a:" + e.GetProperty("id").GetInt64(),
                        $"{e.GetProperty("fecha").GetDateTimeOffset().ToLocalTime():dd/MM HH:mm} · {e.GetProperty("texto").GetString()}")).ToList();
                    avisos.Clear();
                    avisos.AddRange(leidos);
                    Avisar();
                }
                catch { }
            }

            boton.Click += (_, _) =>
            {
                publicar.Visibility = _teleSesion.Token != "" ? Visibility.Visible : Visibility.Collapsed;
                popup.IsOpen = true;
                Pintar();
            };
            enviar.Click += async (_, _) =>
            {
                if (mensaje.Text.Trim() == "" || _teleSesion.Token == "") return;
                enviar.IsEnabled = false;
                try
                {
                    await TeleEnviar(base_, HttpMethod.Post, "/rest/v1/avisos", new { texto = mensaje.Text.Trim() }, _teleSesion.Token);
                    mensaje.Clear();
                    error.Visibility = Visibility.Collapsed;
                    await BuscarAvisos();
                }
                catch (Exception ex)
                {
                    error.Text = $"No se pudo publicar: {ex.Message}";
                    error.Visibility = Visibility.Visible;
                }
                finally { enviar.IsEnabled = true; }
            };

            var cadaCinco = new DispatcherTimer { Interval = TimeSpan.FromMinutes(5) };
            cadaCinco.Tick += async (_, _) => await BuscarAvisos();
            var cadaTreinta = new DispatcherTimer { Interval = TimeSpan.FromMinutes(30) };
            cadaTreinta.Tick += async (_, _) => await BuscarVersion();
            cadaCinco.Start();
            cadaTreinta.Start();
            Loaded += async (_, _) => { await BuscarVersion(); await BuscarAvisos(); };
            Closed += (_, _) => { cadaCinco.Stop(); cadaTreinta.Stop(); web.Dispose(); base_.Dispose(); };
        }
    }
}