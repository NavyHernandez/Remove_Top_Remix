using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Remove_Top.Features.Account;
using Remove_Top.Features.BatchRename;
using Remove_Top.Features.FormatConverter;
using Remove_Top.Features.DuplicateRemoval;
using Remove_Top.Features.Downloader;
using Remove_Top.Features.Normalization;
using Remove_Top.Features.Organizer;
using Remove_Top.Features.QuickRename;
using Remove_Top.Features.TagRemoval;
using Remove_Top.Features.VocalRemoval;
using Remove_Top.Helpers;
using System;
using System.Collections.Generic;

namespace Remove_Top
{
    /// <summary>
    /// Ventana principal con NavigationView.
    /// Mantiene una caché de páginas (Dictionary&lt;Type, Page&gt;) para que cada
    /// página conserve su estado al navegar. Los errores de navegación y de
    /// carga se registran en %LOCALAPPDATA%\Remove_Top\crash.log.
    /// </summary>
    public sealed partial class MainWindow : Window
    {
        /// <summary>Instancia única de la ventana principal (para acceso desde páginas).</summary>
        public new static MainWindow? Current { get; private set; }

        private readonly Dictionary<Type, Page> _pages = [];

        /// <summary>Crea la ventana. Si InitializeComponent falla, registra el error y relanza.</summary>
        public MainWindow()
        {
            try
            {
                InitializeComponent();

                Current = this;

                // Icono de ventana (WinUI 3 unpackaged).
                Win32Helper.SetWindowIcon(this);

                // Identidad de la app centralizada en AppLimits (módulo de límites).
                Title = AppLimits.AppName;
                BrandNameText.Text = AppLimits.AppName;
                BrandSubtitleText.Text = AppLimits.AppSubtitle;

                // Fondo glass (Acrílico) para el menú lateral. El panel queda
                // translúcido gracias a NavigationViewPaneBackground transparente.
                SystemBackdrop = new DesktopAcrylicBackdrop();

                // Al cerrar la app se detiene el servidor local de PO tokens
                // (deno) que usa Descargas; no debe quedar colgado.
                Closed += MainWindow_Closed;
            }
            catch (Exception ex)
            {
                WriteLog($"MainWindow.InitializeComponent: {ex.Message}");
                throw;
            }
        }

        /// <summary>Al cerrar la ventana, detiene el servidor PO de Descargas.</summary>
        private void MainWindow_Closed(object sender, WindowEventArgs args)
        {
            try { ToolManager.StopBgUtilServer(); } catch { }
        }

        /// <summary>Escribe un mensaje en el log de errores. Nunca lanza excepciones.</summary>
        private static void WriteLog(string message)
        {
            try
            {
                var dir = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    AppLimits.AppDataFolderName);
                System.IO.Directory.CreateDirectory(dir);
                System.IO.File.AppendAllText(
                    System.IO.Path.Combine(dir, "crash.log"),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
            }
            catch { }
        }

        /// <summary>Devuelve la página correspondiente al tipo, creándola si no está en caché.</summary>
        private Page GetOrCreatePage(Type pageType)
        {
            if (!_pages.TryGetValue(pageType, out var page))
            {
                page = (Page)Activator.CreateInstance(pageType)!;
                _pages[pageType] = page;
            }
            return page;
        }

        /// <summary>Al cargar el NavigationView, selecciona la página de Normalización por defecto.</summary>
        private void NavView_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                NavView.SelectedItem = NavGain;
                ContentFrame.Content = GetOrCreatePage(typeof(NormalizationPage));

                // Auto-check de actualizaciones en background al iniciar.
                _ = CheckForUpdatesOnStartup();
            }
            catch (Exception ex)
            {
                WriteLog($"NavView_Loaded: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
            }
        }

        /// <summary>
        /// Comprueba actualizaciones en background al iniciar la app.
        /// Si hay una versión nueva, muestra el dot en "Cuenta".
        /// </summary>
        private async System.Threading.Tasks.Task CheckForUpdatesOnStartup()
        {
            try
            {
                var result = await UpdateChecker.Instance.CheckForUpdatesAsync();
                if (result.IsUpdateAvailable)
                {
                    DispatcherQueue.TryEnqueue(() => ShowUpdateDot());
                }
            }
            catch { }
        }

        /// <summary>Muestra el dot de notificación en el ítem "Cuenta".</summary>
        public void ShowUpdateDot()
        {
            AccountInfoBadge.Visibility = Visibility.Visible;
        }

        /// <summary>Oculta el dot de notificación en el ítem "Cuenta".</summary>
        public void HideUpdateDot()
        {
            AccountInfoBadge.Visibility = Visibility.Collapsed;
        }

        /// <summary>
        /// Resuelve el Tag del item seleccionado a su tipo de página y la muestra
        /// en el ContentFrame (reutilizando la instancia en caché).
        /// </summary>
        private void NavView_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
        {
            try
            {
                if (args.InvokedItemContainer is NavigationViewItem item && item.Tag is string tag)
                {
                    Type pageType = tag switch
                    {
                        "gain" => typeof(NormalizationPage),
                        "rename" => typeof(BatchRenamePage),
                        "edit" => typeof(QuickRenamePage),
                        "stems" => typeof(VocalRemovalPage),
                        "duplicates" => typeof(DuplicateRemovalPage),
                        "tags" => typeof(TagRemovalPage),
                        "download" => typeof(DownloaderPage),
                        "converter" => typeof(FormatConverterPage),
                        "organize" => typeof(OrganizerPage),
                        "account" => typeof(AccountPage),
                        _ => throw new InvalidOperationException($"Unknown tag: {tag}")
                    };
                    ContentFrame.Content = GetOrCreatePage(pageType);
                }
            }
            catch (Exception ex)
            {
                var inner = ex is System.Reflection.TargetInvocationException tie && tie.InnerException != null
                    ? tie.InnerException : ex;
                WriteLog($"NavView_ItemInvoked: {inner.GetType().Name}: {inner.Message}{Environment.NewLine}{inner.StackTrace}");
            }
        }
    }
}
