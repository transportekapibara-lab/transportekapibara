using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace Transporte_Kapibara
{
    // Cabecera nueva, menú Gestión, "manejando", meta del mes y podio
    public partial class MainWindow
    {
        private const double MetaKmMensual = 600000; // cambiá acá la meta del mes
        private readonly Dictionary<string, TeleDatos> _teleOnline = new(StringComparer.OrdinalIgnoreCase);

        private Button PanelBoton(string texto, string? fondo = null)
        {
            var b = new Button { Content = texto, Style = BtnTabBaneados.Style, Margin = new Thickness(8, 0, 0, 0) };
            if (fondo != null) b.Background = TeleColor(fondo);
            return b;
        }

        private static (Popup, StackPanel) PanelMenu(UIElement destino, double ancho)
        {
            var cuerpo = new StackPanel { Width = ancho, Margin = new Thickness(16) };
            var popup = new Popup
            {
                PlacementTarget = destino,
                Placement = PlacementMode.Bottom,
                StaysOpen = false,
                AllowsTransparency = true,
                VerticalOffset = 8,
                Child = new Border
                {
                    Background = TeleColor("#111B30"),
                    BorderBrush = TeleColor("#2A3B5F"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(14),
                    Child = cuerpo
                }
            };
            return (popup, cuerpo);
        }

        private static void Pulsar(Button b) => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

        private void AgregarPanelNuevo()
        {
            AgregarCsvOnline();
            // Los botones originales se ocultan y el menú usa sus mismas acciones
            var originales = Botones(this).ToList();
            Button? Buscar(string texto) => originales.FirstOrDefault(b => b.Content as string == texto);
            var importar = Buscar("Importar CSV");
            var exportar = Buscar("Exportar CSV");
            var limpiar = Buscar("Limpiar viajes");
            var cerrarViejo = Buscar("CERRAR KAPIBARA");
            foreach (var b in new[] { importar, exportar, limpiar, cerrarViejo, BtnCambios })
                if (b != null) b.Visibility = Visibility.Collapsed;
            ChkLimpiarAlImportar.Visibility = Visibility.Collapsed;

            var manejando = PanelBoton("● 0 manejando", "#0F3320");
            var gestion = PanelBoton("⚙ Gestión", "#2563EB");
            var minimizar = PanelBoton("Minimizar");
            var cerrar = PanelBoton("Cerrar", "#3A1218");
            // Grupo a la derecha de la cabecera, donde estaban los botones viejos
            var derecha = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var reportar = Buscar("Reportar error");
            if (reportar != null)
            {
                ((Panel)reportar.Parent).Children.Remove(reportar);
                derecha.Children.Add(reportar);
            }
            foreach (var b in new[] { manejando, gestion, minimizar, cerrar }) derecha.Children.Add(b);
            var zonaDerecha = (Panel)ChkLimpiarAlImportar.Parent;
            zonaDerecha.Width = double.NaN; // que entren los botones en una sola fila
            zonaDerecha.Children.Add(derecha);

            minimizar.Click += (_, _) => WindowState = WindowState.Minimized;
            cerrar.Click += (_, _) =>
            {
                if (MessageBox.Show("¿Cerrar Transporte Kapibara?", "Cerrar", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                if (cerrarViejo != null) Pulsar(cerrarViejo); else Close();
            };

            var (menu, opciones) = PanelMenu(gestion, 260);
            TeleTexto(opciones, 18).Text = "Gestión";
            void Opcion(string texto, Button? original, string fondo)
            {
                var b = PanelBoton(texto, fondo);
                b.Margin = new Thickness(0, 8, 0, 0);
                b.Click += (_, _) => { menu.IsOpen = false; if (original != null) Pulsar(original); };
                opciones.Children.Add(b);
            }
            Opcion("Importar CSV", importar, "#166534");
            var limpiarAntes = new CheckBox { Content = "Limpiar antes de importar", Foreground = Brushes.White, Margin = new Thickness(0, 8, 0, 0) };
            limpiarAntes.Click += (_, _) => ChkLimpiarAlImportar.IsChecked = limpiarAntes.IsChecked;
            opciones.Children.Add(limpiarAntes);
            Opcion("Exportar CSV", exportar, "#1D4ED8");
            Opcion("Historial de cambios", BtnCambios, "#92400E");
            Opcion("Limpiar viajes", limpiar, "#3A1218");
            gestion.Click += (_, _) => { limpiarAntes.IsChecked = ChkLimpiarAlImportar.IsChecked; menu.IsOpen = true; };

            var (quienes, lista) = PanelMenu(manejando, 420);
            void PintarManejando()
            {
                manejando.Content = $"● {_teleOnline.Count} manejando";
                lista.Children.Clear();
                TeleTexto(lista, 18).Text = "Manejando ahora";
                if (_teleOnline.Count == 0) TeleTexto(lista, 13, "#94A3B8").Text = "Nadie conectado.";
                var filas = new StackPanel();
                foreach (var d in _teleOnline.Values.OrderBy(d => d.Nombre))
                {
                    var fila = new StackPanel();
                    TeleTexto(fila, 14).Text = d.Nombre;
                    TeleTexto(fila, 12, "#94A3B8").Text = d.Camion;
                    TeleTexto(fila, 13).Text = d.Origen == "" ? "Sin viaje" : $"{d.Origen} → {d.Destino} · faltan {d.Km} km";
                    TeleTexto(fila, 20, d.Velocidad > 100 ? "#F87171" : "#4ADE80").Text = $"{d.Velocidad} km/h";
                    filas.Children.Add(new Border
                    {
                        Child = fila,
                        Background = TeleColor("#0C1322"),
                        CornerRadius = new CornerRadius(10),
                        Padding = new Thickness(12),
                        Margin = new Thickness(0, 8, 0, 0)
                    });
                }
                lista.Children.Add(new ScrollViewer { Content = filas, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
                var ver = PanelBoton("Ver Telemetría completa", "#2563EB");
                ver.Margin = new Thickness(0, 12, 0, 0);
                ver.Click += (_, _) =>
                {
                    quienes.IsOpen = false;
                    var pestaña = Botones(this).FirstOrDefault(b => b.Content as string == "Telemetría");
                    if (pestaña != null) Pulsar(pestaña);
                };
                lista.Children.Add(ver);
            }
            manejando.Click += (_, _) => { PintarManejando(); quienes.IsOpen = true; };

            // Dos tarjetas: meta del mes y podio
            Border Tarjeta(UIElement contenido, string borde) => new()
            {
                Child = contenido,
                Background = TeleColor("#0F1728"),
                BorderBrush = TeleColor(borde),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(16, 8, 16, 8)
            };
            var tarjeta = new Grid();
            tarjeta.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tarjeta.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            tarjeta.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });

            var meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            TeleTexto(meta, 12, "#94A3B8").Text = "🎯 META DEL MES";
            var lineaMeta = new WrapPanel();
            meta.Children.Add(lineaMeta);
            var metaTexto = TeleTexto(lineaMeta, 13);
            var pista = new Grid { Height = 14, Margin = new Thickness(0, 6, 0, 4) };
            var lleno = new ColumnDefinition();
            var vacio = new ColumnDefinition();
            pista.ColumnDefinitions.Add(lleno);
            pista.ColumnDefinitions.Add(vacio);
            var fondo = new Border { Background = TeleColor("#1E2D4A"), CornerRadius = new CornerRadius(7) };
            Grid.SetColumnSpan(fondo, 2);
            pista.Children.Add(fondo);
            pista.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(7),
                Background = new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#2563EB"), (Color)ColorConverter.ConvertFromString("#22D3EE"), 0)
            });
            meta.Children.Add(pista);
            var falta = TeleTexto(lineaMeta, 13, "#94A3B8");
            falta.Margin = new Thickness(12, 3, 0, 3);

            var porcentaje = new TextBlock
            {
                FontSize = 36,
                FontWeight = FontWeights.Bold,
                Foreground = TeleColor("#38BDF8"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 20, 0)
            };
            var filaMeta = new DockPanel();
            DockPanel.SetDock(porcentaje, Dock.Left);
            filaMeta.Children.Add(porcentaje);
            filaMeta.Children.Add(meta);

            var podio = new StackPanel();
            TeleTexto(podio, 12, "#94A3B8").Text = "🏆 PODIO · ÚLTIMOS 7 DÍAS (SIN CARRERAS)";
            var puestos = new UniformGrid { Rows = 1, Columns = 3, Margin = new Thickness(0, 4, 0, 0) };
            podio.Children.Add(puestos);

            var cajaMeta = Tarjeta(filaMeta, "#1E3A5F");
            var cajaPodio = Tarjeta(podio, "#4A3A12");
            cajaPodio.Margin = new Thickness(0, 8, 0, 0);
            var derechaResumen = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
            derechaResumen.Children.Add(cajaMeta);
            derechaResumen.Children.Add(cajaPodio);
            Grid.SetColumn(derechaResumen, 2);
            tarjeta.Children.Add(derechaResumen);
            string podioPintado = "?";

            Border Puesto(int i, string nombre, double km)
            {
                string color = new[] { "#FBBF24", "#CBD5E1", "#D9935B" }[i];
                var fila = new StackPanel { Orientation = Orientation.Horizontal };
                fila.Children.Add(new Border
                {
                    Width = 28,
                    Height = 28,
                    CornerRadius = new CornerRadius(14),
                    Background = TeleColor(color),
                    Margin = new Thickness(0, 0, 10, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = $"{i + 1}", FontWeight = FontWeights.Bold, Foreground = TeleColor("#0C1322"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                });
                string ruta = _avataresGuardados.TryGetValue(nombre, out var foto) && File.Exists(foto) ? foto : Path.Combine(AppContext.BaseDirectory, "carpinchito.png");
                var imagen = CargarImagenSinBloqueo(ruta);
                var marco = new Border
                {
                    Width = 34,
                    Height = 34,
                    CornerRadius = new CornerRadius(17),
                    BorderThickness = new Thickness(2),
                    BorderBrush = TeleColor(color),
                    Margin = new Thickness(0, 0, 10, 0)
                };
                marco.Background = imagen != null ? new ImageBrush(imagen) { Stretch = Stretch.UniformToFill } : TeleColor("#1E2D4A");
                fila.Children.Add(marco);
                var datos = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                TeleTexto(datos, 14).Text = nombre;
                TeleTexto(datos, 13, color).Text = $"{km:N0} km";
                fila.Children.Add(datos);
                return new Border
                {
                    Child = fila,
                    Background = TeleColor(new[] { "#2A210B", "#1F2A3D", "#2E1D10" }[i]),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(10, 4, 10, 4),
                    Margin = new Thickness(0, 0, 8, 0)
                };
            }

            void PintarResumen()
            {
                var hoy = DateTime.Now;
                var viajes = _todosViajes
                    .Select(v => (Viaje: v, Ok: TryParseFechaViaje(v.Fecha, v.Hora, out var f), Fecha: f))
                    .Where(x => x.Ok).ToList();
                double km = viajes.Where(x => x.Fecha.Year == hoy.Year && x.Fecha.Month == hoy.Month).Sum(x => x.Viaje.Km);
                double parte = Math.Min(km / MetaKmMensual, 1);
                lleno.Width = new GridLength(parte, GridUnitType.Star);
                vacio.Width = new GridLength(1 - parte, GridUnitType.Star);
                ((Border)pista.Children[1]).Visibility = parte > 0 ? Visibility.Visible : Visibility.Collapsed;
                porcentaje.Text = $"{km / MetaKmMensual:P0}";
                metaTexto.Text = $"{km:N0} de {MetaKmMensual:N0} km";
                int dias = DateTime.DaysInMonth(hoy.Year, hoy.Month) - hoy.Day;
                falta.Text = km >= MetaKmMensual ? "¡Meta cumplida! 🎉"
                    : $"Faltan {MetaKmMensual - km:N0} km · " + (dias == 0 ? "último día del mes" : dias == 1 ? "queda 1 día" : $"quedan {dias} días");

                var mejores = viajes.Where(x => x.Fecha >= hoy.AddDays(-7) && !x.Viaje.EsCarrera)
                    .GroupBy(x => x.Viaje.Nombre)
                    .Select(g => (Nombre: g.Key, Km: g.Sum(x => x.Viaje.Km)))
                    .OrderByDescending(x => x.Km).Take(3).ToList();
                string firma = string.Join("|", mejores.Select(m => $"{m.Nombre}{m.Km}{_avataresGuardados.GetValueOrDefault(m.Nombre)}"));
                if (firma == podioPintado) return;
                podioPintado = firma;
                puestos.Children.Clear();
                for (int i = 0; i < mejores.Count; i++)
                    puestos.Children.Add(Puesto(i, mejores[i].Nombre, mejores[i].Km));
                if (mejores.Count == 0) puestos.Children.Add(new TextBlock { Text = "Sin viajes esta semana.", Foreground = Brushes.Gray });
            }

            // Mueve las 4 estadísticas originales a la izquierda (conservan sus clics)
            void Insertar()
            {
                if (((FrameworkElement)TxtViajes.Parent).Parent is not Border { Parent: UniformGrid estadisticas }) return;
                if (estadisticas.Parent is not Grid raiz) return;
                Grid.SetRow(tarjeta, Grid.GetRow(estadisticas));
                Grid.SetColumnSpan(tarjeta, Math.Max(1, Grid.GetColumnSpan(estadisticas)));
                tarjeta.Margin = estadisticas.Margin;
                int lugar = raiz.Children.IndexOf(estadisticas);
                raiz.Children.RemoveAt(lugar);
                raiz.Children.Insert(lugar, tarjeta);

                estadisticas.Columns = 2;
                estadisticas.Rows = 2;
                estadisticas.Margin = new Thickness(0);
                var cajas = estadisticas.Children.OfType<Border>().ToList();
                for (int i = 0; i < cajas.Count; i++)
                {
                    // Sin margen en los bordes de afuera, así alinea con la derecha
                    cajas[i].Margin = new Thickness(0, 0, i % 2 == 0 ? 8 : 0, i < 2 ? 8 : 0);
                    cajas[i].Padding = new Thickness(8, 4, 8, 4);
                    if (cajas[i].Child is FrameworkElement texto) texto.VerticalAlignment = VerticalAlignment.Center;
                }
                tarjeta.Children.Add(estadisticas);
            }

            var reloj = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            reloj.Tick += (_, _) =>
            {
                gestion.Visibility = TienePermisoGestion() ? Visibility.Visible : Visibility.Collapsed;
                manejando.Content = $"● {_teleOnline.Count} manejando";
                PintarResumen();
            };
            Loaded += (_, _) =>
            {
                Insertar();
                gestion.Visibility = TienePermisoGestion() ? Visibility.Visible : Visibility.Collapsed;
                PintarResumen();
                reloj.Start();
            };
            Closed += (_, _) => reloj.Stop();
        }
    }
}