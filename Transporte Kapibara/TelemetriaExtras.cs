using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Transporte_Kapibara
{
    // Conectados, alertas sin sonido, registro de excesos y roles online
    public partial class MainWindow
    {
        private const string TeleBase = "https://cxdpsqxcspnhgsheeeqy.supabase.co";

        private sealed class TeleSesion
        {
            public string Token = "", Refresco = "", Correo = "";
            public DateTime Vence;
        }

        private readonly TeleSesion _teleSesion = new();

        private static async Task<string> TeleEnviar(HttpClient http, HttpMethod metodo, string ruta,
            object? cuerpo = null, string token = "", string prefer = "")
        {
            using var pedido = new HttpRequestMessage(metodo, TeleBase + ruta);
            if (token != "") pedido.Headers.Add("Authorization", "Bearer " + token);
            if (prefer != "") pedido.Headers.Add("Prefer", prefer);
            if (cuerpo != null)
                pedido.Content = new StringContent(JsonSerializer.Serialize(cuerpo), Encoding.UTF8, "application/json");
            using var respuesta = await http.SendAsync(pedido);
            respuesta.EnsureSuccessStatusCode();
            return await respuesta.Content.ReadAsStringAsync();
        }

        private static async Task TeleEntrar(HttpClient http, TeleSesion sesion, string tipo, object datos)
        {
            using var json = JsonDocument.Parse(await TeleEnviar(http, HttpMethod.Post, "/auth/v1/token?grant_type=" + tipo, datos));
            sesion.Token = json.RootElement.GetProperty("access_token").GetString() ?? "";
            sesion.Refresco = json.RootElement.GetProperty("refresh_token").GetString() ?? "";
            sesion.Correo = json.RootElement.GetProperty("user").GetProperty("email").GetString() ?? "";
            sesion.Vence = DateTime.UtcNow.AddMinutes(45);
        }

        private static void TeleAviso(string titulo, string mensaje)
        {
            var texto = new StackPanel { Margin = new Thickness(16) };
            TeleTexto(texto, 15, "#F87171").Text = titulo;
            TeleTexto(texto, 13).Text = mensaje;
            var aviso = new Window
            {
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                ShowActivated = false,
                Topmost = true,
                Width = 330,
                SizeToContent = SizeToContent.Height,
                Background = TeleColor("#2A1016"),
                Content = texto
            };
            aviso.Loaded += (_, _) =>
            {
                aviso.Left = SystemParameters.WorkArea.Right - aviso.ActualWidth - 16;
                aviso.Top = SystemParameters.WorkArea.Bottom - aviso.ActualHeight - 16;
            };
            var cierre = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
            cierre.Tick += (_, _) => { cierre.Stop(); aviso.Close(); };
            aviso.Show();
            cierre.Start();
        }

        private Action<TeleDatos?> AgregarExtras(StackPanel contenido, HttpClient http, Dictionary<string, TeleDatos> online)
        {
            var sesion = _teleSesion;
            var zona = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 48, 0, 20) };
            contenido.Children.Add(zona);

            StackPanel Recuadro(string titulo)
            {
                var cuerpo = new StackPanel();
                TeleTexto(cuerpo, 18).Text = titulo;
                zona.Children.Add(new Border
                {
                    Child = cuerpo,
                    Width = 610,
                    Margin = new Thickness(10),
                    Padding = new Thickness(20),
                    Background = TeleColor("#111B30"),
                    BorderBrush = TeleColor("#1E2D4A"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12),
                    VerticalAlignment = VerticalAlignment.Top
                });
                return cuerpo;
            }

            var conectados = TeleTexto(Recuadro("Conectados ahora"));
            var panel = Recuadro("Staff online");
            var formulario = new StackPanel();
            var correo = new TextBox();
            var clave = new PasswordBox();

            // Campo oscuro con texto de ayuda que desaparece al escribir
            TextBlock Campo(Control caja)
            {
                caja.Height = 40;
                caja.Padding = new Thickness(10, 0, 10, 0);
                caja.VerticalContentAlignment = VerticalAlignment.Center;
                caja.Background = TeleColor("#0C1322");
                caja.Foreground = TeleColor("#FFFFFF");
                caja.BorderBrush = TeleColor("#2A3B5F");
                var ayuda = new TextBlock
                {
                    Foreground = TeleColor("#64748B"),
                    IsHitTestVisible = false,
                    Margin = new Thickness(14, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                var celda = new Grid { Margin = new Thickness(0, 8, 0, 0) };
                celda.Children.Add(caja);
                celda.Children.Add(ayuda);
                formulario.Children.Add(celda);
                return ayuda;
            }

            var ayudaCorreo = Campo(correo);
            var ayudaClave = Campo(clave);
            ayudaCorreo.Text = "Correo electrónico";
            ayudaClave.Text = "Contraseña";
            correo.CaretBrush = clave.CaretBrush = TeleColor("#FFFFFF");
            correo.TextChanged += (_, _) => ayudaCorreo.Visibility = correo.Text == "" ? Visibility.Visible : Visibility.Collapsed;
            clave.PasswordChanged += (_, _) => ayudaClave.Visibility = clave.Password == "" ? Visibility.Visible : Visibility.Collapsed;

            var recordar = new CheckBox { Content = "Recordar sesión en esta PC", IsChecked = true, Foreground = TeleColor("#FFFFFF"), Margin = new Thickness(0, 12, 0, 12) };
            var entrar = new Button { Content = "Iniciar sesión", Style = BtnTabBaneados.Style };
            formulario.Children.Add(recordar);
            formulario.Children.Add(entrar);
            panel.Children.Add(formulario);

            var cuenta = new StackPanel { Visibility = Visibility.Collapsed };
            var usuario = TeleTexto(cuenta, 15, "#4ADE80");
            var salir = new Button { Content = "Cerrar sesión", Style = BtnTabBaneados.Style, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 8) };
            cuenta.Children.Add(salir);
            panel.Children.Add(cuenta);
            var estado = TeleTexto(panel, 13, "#94A3B8");
            estado.Text = "Para publicar roles y ver excesos.";
            var excesos = TeleTexto(panel, 13);

            string? ultimoLocal = null, ultimoRemoto = null;
            string Local() => JsonSerializer.Serialize(new EstadoExtraDto(_rolesGuardados, [.. _baneados.OrderBy(x => x)], _motivosBaneo));

            async Task SincronizarRoles()
            {
                using var json = JsonDocument.Parse(await TeleEnviar(http, HttpMethod.Get, "/rest/v1/estado_staff?select=datos&id=eq.1"));
                string? remoto = json.RootElement.GetArrayLength() > 0 ? json.RootElement[0].GetProperty("datos").GetString() : null;
                string local = Local();
                bool esStaff = sesion.Token != "";

                // El staff publica sus cambios; el resto solo descarga
                if (esStaff && (remoto == null || (ultimoLocal != null && local != ultimoLocal)))
                {
                    await TeleEnviar(http, HttpMethod.Post, "/rest/v1/estado_staff?on_conflict=id",
                        new { id = 1, datos = local }, sesion.Token, "resolution=merge-duplicates");
                    ultimoLocal = ultimoRemoto = local;
                    return;
                }
                if (remoto == null || (remoto == ultimoRemoto && local == ultimoLocal)) return;

                var dto = JsonSerializer.Deserialize<EstadoExtraDto>(remoto);
                if (dto?.Roles == null || dto.Baneados == null || dto.MotivosBaneo == null) return;
                _rolesGuardados = new Dictionary<string, string>(dto.Roles, StringComparer.OrdinalIgnoreCase);
                _baneados = new HashSet<string>(dto.Baneados, StringComparer.OrdinalIgnoreCase);
                _motivosBaneo = new Dictionary<string, string>(dto.MotivosBaneo, StringComparer.OrdinalIgnoreCase);
                GuardarRolesYBaneados();
                ultimoRemoto = remoto;
                ultimoLocal = Local();
                ActualizarEstadoBotones();
                AplicarFiltrosYVista();
            }

            async Task CargarExcesos()
            {
                if (sesion.Token == "") return;
                using var json = JsonDocument.Parse(await TeleEnviar(http, HttpMethod.Get,
                    "/rest/v1/excesos?select=*&order=fecha.desc&limit=30", token: sesion.Token));
                var lineas = json.RootElement.EnumerateArray().Select(e =>
                    $"{e.GetProperty("fecha").GetDateTimeOffset().ToLocalTime():dd/MM HH:mm} · {e.GetProperty("nombre").GetString()} · " +
                    $"{e.GetProperty("velocidad").GetInt32()} km/h · {e.GetProperty("viaje").GetString()}").ToList();
                excesos.Text = "Últimos excesos:\n" + (lineas.Count > 0 ? string.Join("\n", lineas) : "Ninguno");
            }

            // Se guarda el token de sesión cifrado para este usuario de Windows, nunca la contraseña
            string archivo = Path.Combine(_carpetaApp, "telemetria_sesion.bin");
            void Guardar()
            {
                if (recordar.IsChecked != true || sesion.Refresco == "") return;
                Directory.CreateDirectory(_carpetaApp);
                File.WriteAllBytes(archivo, ProtectedData.Protect(
                    Encoding.UTF8.GetBytes(sesion.Refresco), null, DataProtectionScope.CurrentUser));
            }

            bool ocupado = false;
            var reloj = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            reloj.Tick += async (_, _) =>
            {
                if (ocupado) return;
                ocupado = true;
                try
                {
                    if (sesion.Token != "" && DateTime.UtcNow > sesion.Vence)
                    {
                        await TeleEntrar(http, sesion, "refresh_token", new { refresh_token = sesion.Refresco });
                        Guardar();
                    }
                    await SincronizarRoles();
                    await CargarExcesos();
                }
                catch (Exception ex) { estado.Text = $"Error online: {ex.Message}"; }
                finally { ocupado = false; }
            };
            reloj.Start();
            Closed += (_, _) => reloj.Stop();

            async Task Iniciar(string tipo, object datos)
            {
                try
                {
                    await TeleEntrar(http, sesion, tipo, datos);
                    // Solo cuentas cargadas en la tabla staff
                    var propia = await TeleEnviar(http, HttpMethod.Get, "/rest/v1/staff?select=user_id", token: sesion.Token);
                    if (propia.Trim() == "[]")
                    {
                        sesion.Token = "";
                        estado.Text = "Esa cuenta no está autorizada como staff.";
                        return;
                    }
                    clave.Clear();
                    Guardar();
                    ultimoLocal = ultimoRemoto = null; // primero se descarga lo publicado
                    usuario.Text = $"● Sesión iniciada: {sesion.Correo}";
                    formulario.Visibility = Visibility.Collapsed;
                    cuenta.Visibility = Visibility.Visible;
                    estado.Text = "Los cambios de roles y baneos se publican solos.";
                }
                catch (Exception ex) { estado.Text = $"No se pudo entrar: {ex.Message}"; }
            }

            entrar.Click += async (_, _) =>
                await Iniciar("password", new { email = correo.Text.Trim(), password = clave.Password });
            recordar.Checked += (_, _) => Guardar();
            recordar.Unchecked += (_, _) => { if (File.Exists(archivo)) File.Delete(archivo); };
            salir.Click += (_, _) =>
            {
                sesion.Token = sesion.Refresco = "";
                recordar.IsChecked = false;
                excesos.Text = "";
                correo.Clear();
                formulario.Visibility = Visibility.Visible;
                cuenta.Visibility = Visibility.Collapsed;
                estado.Text = "Sesión online cerrada.";
            };

            async void Restaurar()
            {
                if (!File.Exists(archivo)) return;
                try
                {
                    string refresco = Encoding.UTF8.GetString(ProtectedData.Unprotect(
                        File.ReadAllBytes(archivo), null, DataProtectionScope.CurrentUser));
                    sesion.Refresco = refresco;
                    recordar.IsChecked = true;
                    await Iniciar("refresh_token", new { refresh_token = refresco });
                }
                catch (Exception ex) { estado.Text = $"No se pudo recuperar la sesión: {ex.Message}"; }
            }
            Restaurar();

            double pico = 0;
            string quien = "", viaje = "";
            return propio =>
            {
                var lista = online.Values.OrderBy(d => d.Nombre).Select(d =>
                    $"● {d.Nombre} · {d.Velocidad} km/h · {(d.Origen == "" ? "sin viaje" : $"{d.Origen} → {d.Destino} ({d.Km} km)")}").ToList();
                conectados.Text = lista.Count > 0 ? string.Join("\n", lista) : "Nadie conectado.";

                if (propio != null && propio.Velocidad > 100)
                {
                    if (pico == 0) TeleAviso("⚠ Bajá la velocidad", $"Vas a {propio.Velocidad} km/h. Más de 100 cuenta como carrera.");
                    pico = Math.Max(pico, propio.Velocidad);
                    quien = propio.Nombre;
                    viaje = propio.Origen == "" ? "Sin viaje" : $"{propio.Origen} → {propio.Destino}";
                }
                // Se registra al bajar de 98 (evita repetir avisos en el límite) o al desconectarse
                else if (pico > 0 && (propio == null || propio.Velocidad < 98))
                {
                    var registro = new { nombre = quien, velocidad = (int)pico, viaje };
                    pico = 0;
                    if (registro.nombre != "") Registrar(registro);
                }
            };

            async void Registrar(object registro)
            {
                try { await TeleEnviar(http, HttpMethod.Post, "/rest/v1/excesos", registro); }
                catch (Exception ex) { estado.Text = $"No se pudo registrar el exceso: {ex.Message}"; }
            }
        }
    }
}