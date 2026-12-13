using System.IO;
using System.Windows;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace GrafhoGameHub.View {
    /// <summary>
    /// Jogo de navegador (.html) em tela cheia, dentro do próprio hub:
    /// sem barra de endereço, sem abas, sem menu. Sai com ESC ESC ESC
    /// (o mesmo atalho dos jogos .exe).
    /// </summary>
    public class JogoNavegadorWindow : Window {
        private readonly WebView2 _web = new WebView2 { DefaultBackgroundColor = System.Drawing.Color.Black };
        private readonly string _arquivo;

        public JogoNavegadorWindow(string arquivo, CoreWebView2CreationProperties propriedades) {
            _arquivo = arquivo;

            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
            ShowInTaskbar = false;
            Topmost = true;
            Background = Brushes.Black;
            Title = Path.GetFileNameWithoutExtension(arquivo);

            _web.CreationProperties = propriedades;
            Content = _web;

            Loaded += async (_, _) => {
                try {
                    await _web.EnsureCoreWebView2Async();
                    CoreWebView2 web = _web.CoreWebView2;
                    web.Settings.AreDefaultContextMenusEnabled = false;
                    web.Settings.AreDevToolsEnabled = false;
                    web.Settings.IsStatusBarEnabled = false;
                    web.Settings.IsZoomControlEnabled = false;
                    web.Settings.AreBrowserAcceleratorKeysEnabled = false; // sem F5, Ctrl+P, Ctrl+W...
                    web.DownloadStarting += (_, a) => { a.Cancel = true; a.Handled = true; };
                    web.NewWindowRequested += (_, a) => a.Handled = true; // nada de abrir outras janelas
                    web.Navigate(new Uri(_arquivo).AbsoluteUri);
                    _web.Focus();
                } catch {
                    Close();
                }
            };

            Activated += (_, _) => _web.Focus();
        }

        protected override void OnClosed(EventArgs e) {
            try { _web.Dispose(); } catch { }
            base.OnClosed(e);
        }
    }
}
