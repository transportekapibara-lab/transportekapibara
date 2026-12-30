using System;
using System.Collections.Generic;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Transporte_Kapibara
{
    // Juego: memoria compartida de scs-telemetry.dll. Online: Supabase.
    public partial class MainWindow
    {
        private const string TeleUrl = "https://cxdpsqxcspnhgsheeeqy.supabase.co/rest/v1/telemetria";
        private const string TeleClave = "sb_publishable_ii4K-iwOkilOStr4m2LHPA_W74ttxeN";
        private static readonly JsonSerializerOptions TeleJson = new(JsonSerializerDefaults.Web)
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        private sealed record TeleDatos(string Nombre, string Camion, string Origen, string Destino,
            string Carga, int Km, int Velocidad, int Maxima, DateTimeOffset? Actualizado = null);

        private static SolidColorBrush TeleColor(string hex) => new((Color)ColorConverter.ConvertFromString(hex));

        private static TextBlock TeleTexto(Panel destino, double tam = 15, string color = "#FFFFFF")
        {
            var t = new TextBlock { Foreground = TeleColor(color), FontSize = tam, Margin = new Thickness(0, 3, 0, 3), TextWrapping = TextWrapping.Wrap };
            destino.Children.Add(t);
            return t;
        }

        private sealed class TeleTarjeta
        {
            public readonly StackPanel Columna = new() { Margin = new Thickness(10), Width = 400 };
            public readonly ComboBox Combo = new() { Margin = new Thickness(0, 4, 0, 14), IsEditable = true };
            private readonly TextBlock _nombre, _id, _camion, _viaje, _km, _velocidad, _maxima, _aviso, _estadoTexto;
            private readonly Border _estado;
            private readonly StackPanel _detalle = new();
            private readonly Border _avatar = new()
            {
                Width = 42,
                Height = 42,
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(0, 4, 12, 0),
                Background = TeleColor("#1E2D4A"),
                VerticalAlignment = VerticalAlignment.Top
            };
            private string? _rutaAvatar;

            public TeleTarjeta(string titulo)
            {
                TeleTexto(Columna, 12, "#94A3B8").Text = titulo;
                Columna.Children.Add(Combo);
                var cuerpo = new StackPanel();
                Columna.Children.Add(new Border
                {
                    Background = TeleColor("#111B30"),
                    BorderBrush = TeleColor("#1E2D4A"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(20),
                    Child = cuerpo
                });

                var encabezado = new DockPanel();
                cuerpo.Children.Add(encabezado);
                _estadoTexto = new TextBlock { FontWeight = FontWeights.SemiBold };
                _estado = new Border
                {
                    Child = _estadoTexto,
                    CornerRadius = new CornerRadius(6),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(14, 6, 14, 6),
                    VerticalAlignment = VerticalAlignment.Top
                };
                DockPanel.SetDock(_estado, Dock.Right);
                encabezado.Children.Add(_estado);
                DockPanel.SetDock(_avatar, Dock.Left);
                encabezado.Children.Add(_avatar);
                var titulos = new StackPanel();
                encabezado.Children.Add(titulos);
                _nombre = TeleTexto(titulos, 20);
                _id = TeleTexto(titulos, 13, "#38BDF8");

                cuerpo.Children.Add(new Border { Height = 1, Background = TeleColor("#1E2D4A"), Margin = new Thickness(0, 12, 0, 8) });
                cuerpo.Children.Add(_detalle);
                _camion = TeleTexto(_detalle);
                _viaje = TeleTexto(_detalle);
                _km = TeleTexto(_detalle);
                _velocidad = TeleTexto(_detalle, 44);
                _maxima = TeleTexto(_detalle, 13, "#94A3B8");
                _aviso = TeleTexto(cuerpo, 13, "#94A3B8");
                _aviso.Text = "Esperando el juego (ETS2/ATS con scs-telemetry.dll)...";
            }

            public void Foto(string ruta)
            {
                if (ruta == _rutaAvatar) return; // evita releer la imagen en cada refresco
                _rutaAvatar = ruta;
                var imagen = CargarImagenSinBloqueo(ruta);
                _avatar.Background = imagen != null
                    ? new ImageBrush(imagen) { Stretch = Stretch.UniformToFill }
                    : TeleColor("#1E2D4A");
            }

            public void Mostrar(string nombre, string id, TeleDatos? d)
            {
                bool conectado = d != null;
                _nombre.Text = nombre;
                _id.Text = $"TrucksBook ID {id}";
                _estadoTexto.Text = conectado ? "Conectado" : "Desconectado";
                _estadoTexto.Foreground = TeleColor(conectado ? "#4ADE80" : "#F87171");
                _estado.Background = TeleColor(conectado ? "#0F3320" : "#3A1218");
                _estado.BorderBrush = TeleColor(conectado ? "#166534" : "#7F1D1D");
                _detalle.Visibility = conectado ? Visibility.Visible : Visibility.Collapsed;
                _aviso.Visibility = conectado ? Visibility.Collapsed : Visibility.Visible;
                if (d == null) return;

                _camion.Text = $"Camión: {d.Camion}";
                _viaje.Text = d.Origen == "" ? "Sin viaje activo" : $"Viaje: {d.Origen} → {d.Destino} ({d.Carga})";
                _km.Text = $"Faltan (según GPS): {d.Km:N0} km";
                _velocidad.Text = $"{d.Velocidad:N0} km/h";
                _velocidad.Foreground = d.Velocidad > 100 ? Brushes.Red : Brushes.LimeGreen;
                _maxima.Text = d.Maxima > 100 ? $"⚠ CARRERA: máxima {d.Maxima} km/h" : $"Máxima registrada: {d.Maxima} km/h";
            }
        }

        private void AgregarBotonTelemetria()
        {
            var boton = new Button { Content = "Telemetría", Style = BtnTabBaneados.Style, Margin = BtnTabBaneados.Margin };
            ((Panel)BtnTabBaneados.Parent).Children.Add(boton);

            var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            http.DefaultRequestHeaders.Add("apikey", TeleClave);

            TeleTarjeta[] tarjetas = [new("Elegí tu nombre (queda guardado):"), new("Buscar conductor:"), new("Buscar conductor:")];
            string[] archivos = [
                Path.Combine(_carpetaApp, "telemetria_usuario.txt"),
                Path.Combine(_carpetaApp, "telemetria_buscar2.txt"),
                Path.Combine(_carpetaApp, "telemetria_buscar3.txt")];
            string[] elegidos = archivos.Select(a => File.Exists(a) ? File.ReadAllText(a) : "").ToArray();
            var online = new Dictionary<string, TeleDatos>(StringComparer.OrdinalIgnoreCase);
            TeleDatos? propio = null;
            double maxima = 0;
            string viajeActual = "";

            TeleDatos? LeerJuego()
            {
                try
                {
                    using var mapa = MemoryMappedFile.OpenExisting(@"Local\SCSTelemetry", MemoryMappedFileRights.Read);
                    using var v = mapa.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
                    if (!v.ReadBoolean(0) || v.ReadUInt32(40) < 10) return null;

                    string Leer(int posicion)
                    {
                        var b = new byte[64];
                        v.ReadArray(posicion, b, 0, b.Length);
                        return Encoding.UTF8.GetString(b).Split('\0')[0];
                    }

                    bool enViaje = v.ReadBoolean(4300);
                    string origen = enViaje ? Leer(3004) : "";
                    string destino = enViaje ? Leer(2748) : "";
                    if (origen + destino != viajeActual) { viajeActual = origen + destino; maxima = 0; }
                    double kmh = Math.Round(Math.Abs(v.ReadSingle(948)) * 3.6);
                    maxima = Math.Max(maxima, kmh);

                    return new TeleDatos(elegidos[0], $"{Leer(2364)} {Leer(2492)}", origen, destino,
                        enViaje ? Leer(2620) : "", (int)(v.ReadSingle(1060) / 1000), (int)kmh, (int)maxima);
                }
                catch (FileNotFoundException) { return null; }
            }

            void Pintar()
            {
                for (int i = 0; i < tarjetas.Length; i++)
                {
                    string n = elegidos[i];
                    // Foto guardada en esta PC; si no hay, el carpinchito
                    tarjetas[i].Foto(_avataresGuardados.TryGetValue(n, out var foto) && File.Exists(foto)
                        ? foto
                        : Path.Combine(AppContext.BaseDirectory, "carpinchito.png"));
                    if (n == "") tarjetas[i].Mostrar("Sin elegir", "-", null);
                    else tarjetas[i].Mostrar(n, ObtenerPerfil(n), i == 0 ? propio : online.GetValueOrDefault(n));
                }
            }

            var fila = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
            for (int i = 0; i < tarjetas.Length; i++)
            {
                int indice = i;
                var combo = tarjetas[i].Combo;
                combo.SelectionChanged += (_, _) =>
                {
                    if (combo.SelectedItem is not string n) return;
                    elegidos[indice] = n;
                    Directory.CreateDirectory(_carpetaApp);
                    File.WriteAllText(archivos[indice], n);
                    Pintar();
                };
                fila.Children.Add(tarjetas[i].Columna);
            }

            var barra = new DockPanel { Margin = new Thickness(10) };
            var actualizar = new Button { Content = "⟳ Actualizar", Style = BtnTabBaneados.Style };
            DockPanel.SetDock(actualizar, Dock.Right);
            barra.Children.Add(actualizar);
            var estadoOnline = new TextBlock { Foreground = TeleColor("#94A3B8"), VerticalAlignment = VerticalAlignment.Center };
            barra.Children.Add(estadoOnline);

            bool ocupado = false;
            async void Sincronizar()
            {
                if (ocupado) return;
                ocupado = true;
                try
                {
                    // Solo se envía mientras el juego está conectado
                    if (propio != null && propio.Nombre != "")
                    {
                        using var envio = new HttpRequestMessage(HttpMethod.Post, TeleUrl + "?on_conflict=nombre")
                        {
                            Content = new StringContent(JsonSerializer.Serialize(propio, TeleJson), Encoding.UTF8, "application/json")
                        };
                        envio.Headers.Add("Prefer", "resolution=merge-duplicates");
                        using var enviado = await http.SendAsync(envio);
                        enviado.EnsureSuccessStatusCode();
                    }

                    using var respuesta = await http.GetAsync(TeleUrl + "?select=*");
                    respuesta.EnsureSuccessStatusCode();
                    var filas = JsonSerializer.Deserialize<List<TeleDatos>>(await respuesta.Content.ReadAsStringAsync(), TeleJson) ?? [];
                    // Se usa la hora del servidor: el reloj de cada PC puede estar mal
                    var ahora = respuesta.Headers.Date ?? DateTimeOffset.UtcNow;
                    online.Clear();
                    foreach (var d in filas)
                        if (d.Actualizado is { } hora && ahora - hora < TimeSpan.FromSeconds(20))
                            online[d.Nombre] = d;
                    estadoOnline.Text = $"Online OK · {online.Count} conectado(s)";
                }
                catch (Exception ex)
                {
                    online.Clear();
                    estadoOnline.Text = $"Sin conexión online: {ex.Message}";
                }
                finally { ocupado = false; }
                Pintar();
            }

            void CargarNombres()
            {
                var nombres = _todosConductores.Select(c => c.Conductor).OrderBy(n => n).ToList();
                for (int i = 0; i < tarjetas.Length; i++)
                {
                    string guardado = elegidos[i];
                    tarjetas[i].Combo.ItemsSource = nombres;
                    tarjetas[i].Combo.SelectedItem = guardado;
                }
                Pintar();
                Sincronizar();
            }
            actualizar.Click += (_, _) => CargarNombres();

            var contenido = new StackPanel();
            contenido.Children.Add(barra);
            contenido.Children.Add(fila);
            var extras = AgregarExtras(contenido, http, online);
            var vista = new Border
            {
                Style = BorderBaneados.Style,
                Background = TeleColor("#0C1322"),
                Child = new ScrollViewer { Content = contenido, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
                Visibility = Visibility.Collapsed
            };
            Panel.SetZIndex(vista, 1);
            ((Grid)BorderBaneados.Parent).Children.Add(vista);

            boton.Click += (_, _) =>
            {
                CargarNombres();
                _tabActual = "Telemetría";
                ActualizarEstadoBotones();
                AplicarFiltrosYVista();
                boton.Background = TeleColor("#2563EB");
                vista.Visibility = Visibility.Visible;
            };

            var rapido = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            rapido.Tick += (_, _) =>
            {
                if (_tabActual != "Telemetría")
                {
                    vista.Visibility = Visibility.Collapsed;
                    boton.ClearValue(Control.BackgroundProperty);
                }
                propio = LeerJuego();
                extras(propio);
                Pintar();
            };
            var lento = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            lento.Tick += (_, _) => Sincronizar();
            rapido.Start();
            lento.Start();
            Closed += (_, _) => { rapido.Stop(); lento.Stop(); http.Dispose(); };
        }
    }
}