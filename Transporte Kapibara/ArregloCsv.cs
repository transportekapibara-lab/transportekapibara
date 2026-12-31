using System;
using System.Collections.Generic;
using System.Windows;

namespace Transporte_Kapibara
{
    public partial class MainWindow
    {
        // Busca la columna por su nombre exacto y, si no está, por una palabra
        private static int BuscarColumna(List<string> headers, string exacto, string palabra)
        {
            int i = headers.FindIndex(h => h.Trim().Equals(exacto, StringComparison.OrdinalIgnoreCase));
            if (i < 0) i = headers.FindIndex(h => h.Contains(palabra, StringComparison.OrdinalIgnoreCase));
            if (i < 0)
                MessageBox.Show($"El CSV no tiene la columna \"{exacto}\".\n\nColumnas encontradas:\n{string.Join(" | ", headers)}",
                    "Revisar CSV", MessageBoxButton.OK, MessageBoxImage.Warning);
            return i;
        }
    }
}