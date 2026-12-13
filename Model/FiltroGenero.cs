using System.ComponentModel;

namespace GrafhoGameHub.Model {
    public class FiltroGenero : INotifyPropertyChanged {
        public string NomeGenero { get; set; } = string.Empty;

        public int QuantidadeJogos { get; set; }

        // Marcado na tela (sobrevive quando a lista é refeita depois de sincronizar).
        private bool _selecionado;
        public bool Selecionado {
            get => _selecionado;
            set {
                if (_selecionado == value) return;
                _selecionado = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Selecionado)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
